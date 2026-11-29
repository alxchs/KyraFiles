# tools/perf/measure_f086_instances.ps1
# Validacao automatizada nao-intrusiva da F086 (Instancia unica: AC-1 a AC-6)
# Regras: sem entrada global crua, temporarios em %TEMP%\agy\<GUID>\..., UIA via Default desktop.

[CmdletBinding()]
param(
    [string]$OutCsv = "docs/agents/evidence/F086/resultado.csv",
    [switch]$NoExitOnFailure
)

$ErrorActionPreference = 'Stop'

$runningBefore = @(Get-Process -Name "KyraFiles" -ErrorAction SilentlyContinue)
if ($runningBefore.Count -gt 0) {
    Write-Error "Abortado: ja existe instancia do KyraFiles aberta (PID: $($runningBefore.Id -join ', ')). Feche-a antes de rodar este teste."
    exit 1
}

$aliasExe = Join-Path $env:LOCALAPPDATA "Microsoft\WindowsApps\kyrafiles.exe"
if (-not (Test-Path -LiteralPath $aliasExe)) {
    throw "Executavel de pacote nao encontrado em: $aliasExe"
}

$pkgSettings = Get-ChildItem "$env:LOCALAPPDATA\Packages\KyraFiles*\LocalState\settings\user_settings.json" -ErrorAction SilentlyContinue | Select-Object -First 1
$guid = [guid]::NewGuid().ToString('N')
$tempDir = Join-Path $env:TEMP "agy\$guid\desenv\utils\KyraFiles\Files\F086"
New-Item -ItemType Directory -Force -Path $tempDir | Out-Null

$settingsBackup = $null
if ($pkgSettings) {
    $settingsBackup = Join-Path $tempDir "user_settings.backup.json"
    Copy-Item -LiteralPath $pkgSettings.FullName -Destination $settingsBackup -Force
}

Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
Add-Type -TypeDefinition @"
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

public static class F086Helper {
    public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern IntPtr OpenDesktop(string lpszDesktop, uint dwFlags, bool fInherit, uint dwDesiredAccess);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool SetThreadDesktop(IntPtr hDesktop);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool CloseDesktop(IntPtr hDesktop);

    [DllImport("user32.dll")]
    public static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    public static extern int GetClassName(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

    [DllImport("user32.dll")]
    public static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("ntdll.dll")]
    public static extern int NtSuspendProcess(IntPtr processHandle);

    [DllImport("ntdll.dll")]
    public static extern int NtResumeProcess(IntPtr processHandle);

    public static IntPtr FindMainWindow(int targetPid) {
        IntPtr found = IntPtr.Zero;
        EnumWindows((hWnd, lp) => {
            uint pid;
            GetWindowThreadProcessId(hWnd, out pid);
            if (pid == (uint)targetPid && IsWindowVisible(hWnd)) {
                var sb = new StringBuilder(256);
                GetClassName(hWnd, sb, 256);
                if (sb.ToString() == "WinUIDesktopWin32WindowClass") {
                    found = hWnd;
                    return false;
                }
            }
            return true;
        }, IntPtr.Zero);
        if (found != IntPtr.Zero) return found;

        var t = new Thread(() => {
            IntPtr hDesk = OpenDesktop("Default", 0, false, 0x01FF);
            if (hDesk != IntPtr.Zero) {
                if (SetThreadDesktop(hDesk)) {
                    EnumWindows((hWnd, lp) => {
                        uint pid;
                        GetWindowThreadProcessId(hWnd, out pid);
                        if (pid == (uint)targetPid && IsWindowVisible(hWnd)) {
                            var sb = new StringBuilder(256);
                            GetClassName(hWnd, sb, 256);
                            if (sb.ToString() == "WinUIDesktopWin32WindowClass") {
                                found = hWnd;
                                return false;
                            }
                        }
                        return true;
                    }, IntPtr.Zero);
                }
                CloseDesktop(hDesk);
            }
        });
        t.Start();
        t.Join();
        return found;
    }

    public static void LaunchParallel(string exe, string[] argsList) {
        Parallel.For(0, argsList.Length, i => {
            Process.Start(exe, argsList[i]);
        });
    }
}
"@

function Set-OpenTabSetting([bool]$enabled) {
    if (-not $pkgSettings) { return }
    $raw = Get-Content -LiteralPath $pkgSettings.FullName -Raw -Encoding UTF8
    $json = $raw | ConvertFrom-Json
    if ($null -eq $json.PSObject.Properties["ContinueLastSessionOnStartUp"]) {
        $json | Add-Member -NotePropertyName "ContinueLastSessionOnStartUp" -NotePropertyValue $false
    } else {
        $json.ContinueLastSessionOnStartUp = $false
    }
    if ($null -eq $json.PSObject.Properties["LastSessionTabList"]) {
        $json | Add-Member -NotePropertyName "LastSessionTabList" -NotePropertyValue @()
    } else {
        $json.LastSessionTabList = @()
    }
    if ($null -eq $json.PSObject.Properties["OpenTabInExistingInstance"]) {
        $json | Add-Member -NotePropertyName "OpenTabInExistingInstance" -NotePropertyValue $enabled
    } else {
        $json.OpenTabInExistingInstance = $enabled
    }
    [System.IO.File]::WriteAllText($pkgSettings.FullName, ($json | ConvertTo-Json -Depth 20), [System.Text.UTF8Encoding]::new($false))
}

function Stop-AllKyraFiles([int[]]$suspendedIds) {
    foreach ($spid in $suspendedIds) {
        try {
            $sp = Get-Process -Id $spid -ErrorAction SilentlyContinue
            if ($sp) { [void][F086Helper]::NtResumeProcess($sp.Handle) }
        } catch {}
    }
    Get-Process -Name "KyraFiles", "KyraFiles.App.IndexService" -ErrorAction SilentlyContinue |
        Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 600
}

function Wait-MainWindow([int]$timeoutSec = 20) {
    $sw = [Diagnostics.Stopwatch]::StartNew()
    while ($sw.Elapsed.TotalSeconds -lt $timeoutSec) {
        foreach ($p in @(Get-Process -Name "KyraFiles" -ErrorAction SilentlyContinue)) {
            $h = if ($p.MainWindowHandle -ne 0) { $p.MainWindowHandle } else { [F086Helper]::FindMainWindow($p.Id) }
            if ($h -ne [IntPtr]::Zero) {
                return [pscustomobject]@{ Proc = $p; Hwnd = $h }
            }
        }
        Start-Sleep -Milliseconds 250
    }
    return $null
}

function Get-TabNames([IntPtr]$hwnd) {
    $names = @()
    if ($hwnd -eq [IntPtr]::Zero) { return $names }
    try {
        $win = [System.Windows.Automation.AutomationElement]::FromHandle($hwnd)
        if ($win) {
            $cond = New-Object System.Windows.Automation.PropertyCondition(
                [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
                [System.Windows.Automation.ControlType]::TabItem)
            foreach ($el in $win.FindAll([System.Windows.Automation.TreeScope]::Descendants, $cond)) {
                if ($el.Current.Name) { $names += $el.Current.Name }
            }
        }
    } catch {}
    return $names
}

$rows = [System.Collections.Generic.List[PSCustomObject]]::new()
$suspendedPids = [System.Collections.Generic.List[int]]::new()

try {
    Set-OpenTabSetting $true

    # AC-1: app aberto + execucao sem argumentos -> 1 processo, mesmo PID
    Start-Process $aliasExe -ArgumentList "C:\Windows"
    $w1 = Wait-MainWindow 20
    if (-not $w1) { throw "AC-1 setup falhou: janela principal nao abriu." }
    $pid1 = $w1.Proc.Id
    Start-Sleep -Seconds 2

    Start-Process $aliasExe
    Start-Sleep -Seconds 3
    $procs1 = @(Get-Process -Name "KyraFiles" -ErrorAction SilentlyContinue)
    $ac1Pass = ($procs1.Count -eq 1 -and $procs1[0].Id -eq $pid1)
    $rows.Add([PSCustomObject]@{
        Cenario = "AC-1"
        Esperado = "1 processo KyraFiles mantendo mesmo PID apos disparo sem args"
        Observado = "Processos=$($procs1.Count), PIDInicial=$pid1, PIDFinal=$($procs1.Id -join ',')"
        Resultado = if ($ac1Pass) { "PASS" } else { "FAIL" }
        Comando = "kyrafiles.exe (sem args) com app aberto"
    })

    # AC-2: app aberto + disparo com caminho -> 1 processo, aba System32 aberta
    Start-Process $aliasExe -ArgumentList "C:\Windows\System32"
    $tabs2 = @()
    $sw2 = [Diagnostics.Stopwatch]::StartNew()
    while ($sw2.Elapsed.TotalSeconds -lt 10) {
        Start-Sleep -Milliseconds 400
        $tabs2 = Get-TabNames $w1.Hwnd
        if ($tabs2 -contains "System32") { break }
    }
    $procs2 = @(Get-Process -Name "KyraFiles" -ErrorAction SilentlyContinue)
    $ac2Pass = ($procs2.Count -eq 1 -and ($tabs2 -contains "System32"))
    $rows.Add([PSCustomObject]@{
        Cenario = "AC-2"
        Esperado = "1 processo e nova aba System32 na janela existente"
        Observado = "Processos=$($procs2.Count), Abas=($($tabs2 -join ', '))"
        Resultado = if ($ac2Pass) { "PASS" } else { "FAIL" }
        Comando = "kyrafiles.exe C:\Windows\System32"
    })

    # AC-6: dialogo -outputpath permanece em processo isolado enquanto principal esta aberto
    $outTxt = Join-Path $tempDir "dialog_out.txt"
    $beforeIds = @(Get-Process -Name "KyraFiles" -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Id)
    Start-Process $aliasExe -ArgumentList "-outputpath `"$outTxt`""
    $dlgProc = $null
    $dlgHwnd = [IntPtr]::Zero
    $sw6 = [Diagnostics.Stopwatch]::StartNew()
    while ($sw6.Elapsed.TotalSeconds -lt 15) {
        Start-Sleep -Milliseconds 300
        foreach ($cand in @(Get-Process -Name "KyraFiles" -ErrorAction SilentlyContinue | Where-Object { $beforeIds -notcontains $_.Id -and $_.Id -ne $pid1 })) {
            $h = if ($cand.MainWindowHandle -ne 0) { $cand.MainWindowHandle } else { [F086Helper]::FindMainWindow($cand.Id) }
            if ($h -ne [IntPtr]::Zero) {
                $dlgProc = $cand
                $dlgHwnd = $h
                break
            }
        }
        if ($dlgProc) { break }
    }
    Start-Sleep -Seconds 2
    $ac6Pass = ($null -ne $dlgProc -and -not $dlgProc.HasExited -and $dlgProc.Id -ne $pid1 -and $dlgHwnd -ne [IntPtr]::Zero)
    if ($dlgProc -and -not $dlgProc.HasExited) { Stop-Process -Id $dlgProc.Id -Force -ErrorAction SilentlyContinue }
    $rows.Add([PSCustomObject]@{
        Cenario = "AC-6"
        Esperado = "Dialogo -outputpath abre processo proprio isolado sem redirecionar"
        Observado = "DialogPID=$(if($dlgProc){$dlgProc.Id}else{'none'}), Ativo=$(if($dlgProc){-not $dlgProc.HasExited}else{$false}), Hwnd=0x$($dlgHwnd.ToString('X'))"
        Resultado = if ($ac6Pass) { "PASS" } else { "FAIL" }
        Comando = "kyrafiles.exe -outputpath <arquivo>"
    })

    # AC-4: OpenTabInExistingInstance = false nao cria segundo processo ao abrir caminho
    Set-OpenTabSetting $false
    Start-Process $aliasExe -ArgumentList "C:\Windows\Fonts"
    Start-Sleep -Seconds 4
    $procs4 = @(Get-Process -Name "KyraFiles" -ErrorAction SilentlyContinue)
    $ac4Pass = ($procs4.Count -eq 1 -and $procs4[0].Id -eq $pid1)
    $rows.Add([PSCustomObject]@{
        Cenario = "AC-4"
        Esperado = "Com OpenTabInExistingInstance=false, continua apenas 1 processo principal"
        Observado = "Processos=$($procs4.Count), PID=$($procs4.Id -join ',')"
        Resultado = if ($ac4Pass) { "PASS" } else { "FAIL" }
        Comando = "kyrafiles.exe C:\Windows\Fonts (OpenTabInExistingInstance=false)"
    })
    Set-OpenTabSetting $true

    # AC-3: app fechado + 2 aberturas simultaneas -> 1 processo principal com ambas abas
    Stop-AllKyraFiles $suspendedPids
    [F086Helper]::LaunchParallel($aliasExe, @("C:\Windows", "C:\Windows\System32"))
    $w3 = Wait-MainWindow 20
    $tabs3 = @()
    if ($w3) {
        $sw3 = [Diagnostics.Stopwatch]::StartNew()
        while ($sw3.Elapsed.TotalSeconds -lt 25) {
            Start-Sleep -Milliseconds 500
            $tabs3 = Get-TabNames $w3.Hwnd
            if (($tabs3 -contains "Windows") -and ($tabs3 -contains "System32")) { break }
        }
    }
    $procs3 = @(Get-Process -Name "KyraFiles" -ErrorAction SilentlyContinue)
    $ac3Pass = ($procs3.Count -eq 1 -and ($tabs3 -contains "Windows") -and ($tabs3 -contains "System32"))
    $rows.Add([PSCustomObject]@{
        Cenario = "AC-3"
        Esperado = "App fechado + 2 aberturas simultaneas -> 1 processo com Windows e System32"
        Observado = "Processos=$($procs3.Count), Abas=($($tabs3 -join ', '))"
        Resultado = if ($ac3Pass) { "PASS" } else { "FAIL" }
        Comando = "LaunchParallel(C:\Windows, C:\Windows\System32)"
    })

    # AC-5: processo principal travado (NtSuspendProcess) -> nova abertura assume apos timeout
    if ($w3) {
        $hungPid = $w3.Proc.Id
        $suspendedPids.Add($hungPid)
        [void][F086Helper]::NtSuspendProcess($w3.Proc.Handle)
        Start-Sleep -Milliseconds 300
        Start-Process $aliasExe -ArgumentList "C:\Windows\Help"
        $newProc = $null
        $newHwnd = [IntPtr]::Zero
        $sw5 = [Diagnostics.Stopwatch]::StartNew()
        while ($sw5.Elapsed.TotalSeconds -lt 18) {
            Start-Sleep -Milliseconds 500
            foreach ($cand in @(Get-Process -Name "KyraFiles" -ErrorAction SilentlyContinue | Where-Object { $_.Id -ne $hungPid })) {
                $h = if ($cand.MainWindowHandle -ne 0) { $cand.MainWindowHandle } else { [F086Helper]::FindMainWindow($cand.Id) }
                if ($h -ne [IntPtr]::Zero) {
                    $newProc = $cand
                    $newHwnd = $h
                    break
                }
            }
            if ($newHwnd -ne [IntPtr]::Zero) { break }
        }
        $ac5Pass = ($null -ne $newProc -and $newHwnd -ne [IntPtr]::Zero)
        $rows.Add([PSCustomObject]@{
            Cenario = "AC-5"
            Esperado = "Principal travado -> novo processo assume em <= 18s e abre janela"
            Observado = "HungPID=$hungPid, AssumedPID=$(if($newProc){$newProc.Id}else{'none'}), Tempo=$([int]$sw5.ElapsedMilliseconds)ms"
            Resultado = if ($ac5Pass) { "PASS" } else { "FAIL" }
            Comando = "NtSuspendProcess($hungPid) + kyrafiles.exe C:\Windows\Help"
        })
    }
}
finally {
    Stop-AllKyraFiles $suspendedPids
    if ($pkgSettings -and $settingsBackup -and (Test-Path -LiteralPath $settingsBackup)) {
        Copy-Item -LiteralPath $settingsBackup -Destination $pkgSettings.FullName -Force
    }
    Remove-Item -LiteralPath $tempDir -Recurse -Force -ErrorAction SilentlyContinue
}

$csvDir = Split-Path -Path $OutCsv -Parent
if ($csvDir -and -not (Test-Path $csvDir)) { New-Item -ItemType Directory -Path $csvDir -Force | Out-Null }
$rows | Export-Csv -Path $OutCsv -NoTypeInformation -Encoding UTF8
$rows | Format-Table -AutoSize
Write-Host "Evidencias F086 gravadas em: $OutCsv" -ForegroundColor Green

$failures = @($rows | Where-Object { $_.Resultado -ne "PASS" })
if ($failures.Count -gt 0 -and -not $NoExitOnFailure) { exit 1 }
exit 0
