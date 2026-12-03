# F098: Relatório de Conclusão — Correção do Gerenciador Padrão e Diálogos de Arquivo

Data: 2026-12-03
Branch: `feature/f098-default-manager-dialogs`

## 1. Resumo das alterações (incluindo ajustes A1 e A2 da auditoria)

1. **[SetKyraFilesAsDefault.reg](file:///c:/desenv/utils/KyraFiles/src/KyraFiles.App/Assets/KyraFilesOpenDialog/SetKyraFilesAsDefault.reg):**
   - Registra exclusivamente `HKCU\SOFTWARE\Classes\Folder\shell\open\command` com `"%LOCALAPPDATA%\Microsoft\WindowsApps\kyrafiles.exe" "%1"` (`REG_EXPAND_SZ`, `DelegateExecute=""`), alinhado com `installer/KyraFilesSetup.iss:73-74`.
   - Ajuste **A1:** removidos os `[-HKEY_...]` de `Folder\shell\explore\command` e `CLSID\{52205fd8-5dfb-447d-801a-d0b52f2e83e1}` do `.reg`, mantendo apenas comentário apontando para a limpeza condicional em código (`ExplorerWindowRedirector.CleanupBrokenDefaultRegistrations()`).
2. **[UnsetKyraFilesAsDefault.reg](file:///c:/desenv/utils/KyraFiles/src/KyraFiles.App/Assets/KyraFilesOpenDialog/UnsetKyraFilesAsDefault.reg):**
   - Ajuste **A1:** removidas as exclusões incondicionais de `Folder\shell\explore\command`, `CLSID\{52205fd8-5dfb-447d-801a-d0b52f2e83e1}`, `Directory\shell` `@=-` e `Directory\shell\openinfiles`, mantendo apenas `[-HKEY_CURRENT_USER\SOFTWARE\Classes\Folder\shell\open\command]`. A remoção das demais chaves ao desativar foi movida para verificação condicional de posse em código (`RemoveOwnedDefaultRegistrations()`).
3. **[ExplorerWindowRedirector.cs](file:///c:/desenv/utils/KyraFiles/src/KyraFiles.App/Utils/Shell/ExplorerWindowRedirector.cs):**
   - `IsDefaultFileManager()` verifica também a existência física do executável referenciado no comando.
   - Ajuste **A1:** adicionados `RemoveOwnedDefaultRegistrations()` e helper compartilhado `CleanupCommandSubkey(..., onlyWhenTargetMissing)` para nunca apagar `Folder\shell\explore\command` nem `CLSID\{52205fd8-...}` pertencentes a terceiros.
   - Ajuste **A2:** `Directory\shell\openinfiles` e `(default) = "openinfiles"` em `Directory\shell` só são removidos quando o comando pertence ao KyraFiles (`KyraFiles.App.Launcher.exe` / `\WindowsApps\kyrafiles.exe`) ou ao legado (`\WindowsApps\files.exe`) **e** o executável alvo não existe no disco (`!File.Exists(executablePath)`).
   - Ajuste **A2 (encoding):** restaurado BOM UTF-8 (`EF BB BF`) presente no arquivo original em `c92dd180d`.
4. **[AdvancedViewModel.cs](file:///c:/desenv/utils/KyraFiles/src/KyraFiles.App/ViewModels/Settings/AdvancedViewModel.cs):**
   - `SetAsDefaultExplorerAsync()` executa `CleanupBrokenDefaultRegistrations()` antes do `reg.exe import`, valida existência de `%LOCALAPPDATA%\Microsoft\WindowsApps\kyrafiles.exe` ao ativar e, ao desativar, remove apenas artefatos de launcher/dialog/reg em `%LOCALAPPDATA%\KyraFiles` (preservando `settings\` e `crash_guard.log`) e chama `RemoveOwnedDefaultRegistrations()`.
   - `SetAsOpenFileDialogAsync()` impede ativação sem DLLs no pacote e limpa CLSIDs órfãos (`{DC1C5A9C-...}` / `{C0B4E2F3-...}`) ao desativar mesmo sem DLL no disco.
5. **[AppUpdateSideloadService.cs](file:///c:/desenv/utils/KyraFiles/src/KyraFiles.App/Services/App/AppUpdateSideloadService.cs):**
   - `CheckAndUpdateFilesLauncherAsync()` chama `ExplorerWindowRedirector.CleanupBrokenDefaultRegistrations()` na inicialização e verifica existência do asset antes de copiar.
6. **[KyraFilesSetup.iss](file:///c:/desenv/utils/KyraFiles/installer/KyraFilesSetup.iss):**
   - Ajuste **A2:** `CurStepChanged(ssPostInstall)` verifica dono (`KyraFiles.App.Launcher.exe` / `\WindowsApps\kyrafiles.exe` / `\WindowsApps\files.exe`) e ausência no disco antes de limpar `Directory\shell\openinfiles`, usando `[Microsoft.Win32.Registry]::CurrentUser.OpenSubKey(...).DeleteValue('', $false)` para limpar corretamente o valor `(default)` quando `"openinfiles"`.
   - Ajuste **A2:** `CurUninstallStepChanged(usUninstall)` executa `RemoveBrokenOwnedOpenInFilesVerb()` após `Remove-AppxPackage`, condicionada ao dono e `!FileExists(ExeExpanded)`.

## 2. Achado histórico sobre `openinfiles` no código e no git

Consulta realizada com `git grep -n -i "openinfiles"` e `git log -S "openinfiles"`:
- **`75f135ae1` (01/10/2021 — upstream #6107):** introduziu a opção de gerenciador padrão gravando `HKCU\SOFTWARE\Classes\Directory\shell` `@="openinfiles"`, `Directory\shell\openinfiles` `@="Open In Files"` e `Directory\shell\openinfiles\command` = `"%LOCALAPPDATA%\Microsoft\WindowsApps\files.exe" "%1"`, revertidos em `UnsetFilesAsDefault.reg`.
- **`11346717f` (02/01/2022 — upstream #7408):** comentou o bloco `Directory\shell\openinfiles` em `SetFilesAsDefault.reg` e migrou para `Folder\shell\open\command`, `Folder\shell\explore\command` e `CLSID\{52205fd8-5dfb-447d-801a-d0b52f2e83e1}`.
- **`bac263f56` / `3b3fc9bf2` / `fa56e84c8` e atual [ShellContextFlyoutHelper.cs](file:///c:/desenv/utils/KyraFiles/src/KyraFiles.App/Data/Factories/ShellContextFlyoutHelper.cs#L90):** o código atual do KyraFiles não escreve `openinfiles` no registro; a string aparece no filtro `knownItems` para ocultar o item legado do menu de contexto e nos pontos de limpeza da F098.

## 3. Evidências de reprodução e validação (pós-ajustes A1 e A2)

### Reprodução pré-correção (desktop isolado `CreateDesktop`)
- `C_v4.3.35_SetDefault_NoLauncher`: `WinR/open C:\desenv` e `Explore C:\desenv` -> `ok=False err=0x800401F5 hInstApp=5` (`CO_E_APPNOTFOUND`).
- `D_OrphanOpenDialogCLSID`: `OpenFileDialog` -> falha COM `0x8007007E` (`FileNotFoundException`).

### Validação pós-A1 e A2
- **Build Release x64** (`dotnet build src/KyraFiles.App/KyraFiles.App.csproj -c Release -p:Platform=x64 -m:1 --no-restore --disable-build-servers -p:UseSharedCompilation=false -v:minimal -clp:ErrorsOnly`): **Compilação com êxito**, `0 Erro(s)`, `84 Aviso(s)` (pré-existentes na árvore de dependências), seguido de `tools/Deploy-Release.ps1`.
- **Compilação Inno Setup (`ISCC.exe`):** `ISCC_EXIT=0` (artefato temporário descartado; `artifacts/Setup/KyraFilesSetup-4.3.35.exe` preservado).
- **Encoding / BOM:** `ExplorerWindowRedirector.cs` com `BOM=True` (`EF BB BF`) e `bareLF=0`; `SetKyraFilesAsDefault.reg`, `AdvancedViewModel.cs` e `KyraFilesSetup.iss` com `bareLF=0`.
- **`tools/check-legacy-names.ps1`:** `APROVADO` (`0` violações ativas).
- **Teste A1 (`.reg` + chaves de terceiros `"C:\Windows\notepad.exe"`):**
  - Após `SetKyraFilesAsDefault.reg`: `open='"C:\Users\heloi\AppData\Local\Microsoft\WindowsApps\kyrafiles.exe" "%1"'`, `explore` e `CLSID\{52205fd8-...}` preservados com `notepad.exe`.
  - Após `UnsetKyraFilesAsDefault.reg`: `openExists=False`, `explore` e `CLSID\{52205fd8-...}` preservados com `notepad.exe`.
- **Teste A2 (`openinfiles` em `Directory\shell`):**
  - Terceiro com alvo ausente (`C:\MissingThirdParty\app.exe`) -> mantido (`kept=True`, `def='openinfiles'`).
  - Dono `\WindowsApps\files.exe` com executável presente no disco -> mantido (`kept=True`, `def='openinfiles'`).
  - Dono `\WindowsApps\files.exe` com executável ausente -> `verbExists=False`, `defAfter=''` (limpeza do `(default)` via `OpenSubKey(...).DeleteValue('', $false)` validada após correção do bug encontrado na 1ª tentativa com `Remove-ItemProperty -Name '(default)'`).
- **Prova UIA A3 (Configurações > Avançado em desktop isolado `AgyUiaDesk5` sem roubo de foco):**
  - `Spawned=True pid=21204`, `MainWindow on AgyUiaDesk5 hwnd=0x3C06EE`.
  - `SettingsButton invoked` -> `Advanced ListItem invoked` (`InvokePattern`).
  - `Initial`: `ToggleState=Off`, `OpenCmd=<ABSENT>`, `ExploreCmd="C:\Windows\notepad.exe" "%1"`, `CLSID5220="C:\Windows\notepad.exe"`.
  - `After Toggle ON`: `ToggleState=On`, `OpenCmd="C:\Users\heloi\AppData\Local\Microsoft\WindowsApps\kyrafiles.exe" "%1"`, `ExploreCmd` e `CLSID5220` de terceiro intactos.
  - `After Toggle OFF`: `ToggleState=Off`, `OpenCmd=<ABSENT>`, `ExploreCmd` e `CLSID5220` de terceiro intactos.
- **Gate F021 (`tools/perf/verify_no_index_service.ps1` sobre o build implantado):**
  - `TESTE F021 CONCLUIDO COM SUCESSO! GATE VALIDADO.` (`KyraFiles.App.IndexService` inativo, `RAM Working Set: 275.69 MB`, `CPU em repouso: 0 %`; emitiu aviso de higiene sobre pastas `bin\x64\Debug` pré-existentes no workspace).

## 4. Pontos de atenção e advertências técnicas

- **Outro computador já impactado antes desta versão:** instalar o pacote corrigido (ou rodar o script PowerShell de limpeza) remove as chaves quebradas da `v4.3.35.0` no outro computador.
- **Limitação da `HELOIZE-PC` sem VS C++:** `OpenDialog64.dll` / `SaveDialog64.dll` continuam não compiladas por `Quick-Ship.ps1` nesta máquina; a UI já impede ativar diálogo customizado sem as DLLs presentes.
- **`Drive\shell` na `HELOIZE-PC`:** a entrada externa `OpenInOneCommander` para executável inexistente não é tocada pelo KyraFiles.

## 5. Auditoria `F098-AUDIT-AGY` (`834cf933e..5be2baa2e`)

Status: **`CONFIRMED`** com comandos e saídas reais em desktop/registro isolados (sem roubo de foco e chaves de teste removidas após o ensaio).

- **(a) Arquivos `.reg` (`Get-Content` pós-`834cf933e`):**
  - [SetKyraFilesAsDefault.reg](file:///c:/desenv/utils/KyraFiles/src/KyraFiles.App/Assets/KyraFilesOpenDialog/SetKyraFilesAsDefault.reg): zero `[-HKEY...]` e zero `@=-`; grava apenas `HKCU\SOFTWARE\Classes\Folder\shell\open\command` = `"%LOCALAPPDATA%\Microsoft\WindowsApps\kyrafiles.exe" "%1"` com `"DelegateExecute"=""`.
  - [UnsetKyraFilesAsDefault.reg](file:///c:/desenv/utils/KyraFiles/src/KyraFiles.App/Assets/KyraFilesOpenDialog/UnsetKyraFilesAsDefault.reg): sem deletes incondicionais de `explore\command`, `CLSID\{52205fd8-...}`, `Directory\shell` `@=-` ou `openinfiles`; mantém apenas `[-HKEY_CURRENT_USER\SOFTWARE\Classes\Folder\shell\open\command]` (pendente de decisão na `F098-DISCOVERY`).
- **(b) Proteção de `openinfiles` por dono e alvo ausente:**
  - `ExplorerWindowRedirector.cs` (`L351-L366`, `L394-L398`): condicionado a `IsOwnedOpenInFilesCommand` (`KyraFiles.App.Launcher.exe`, `\WindowsApps\kyrafiles.exe`, `\WindowsApps\files.exe`) e `!File.Exists(executablePath)`.
  - Divergência de BOM confirmada em `HEAD` (`git show HEAD:src/KyraFiles.App/Utils/Shell/ExplorerWindowRedirector.cs`): primeiros 6 bytes `2F 2F 20 43 6F 70` (sem BOM, divergindo do item 3 acima que citou `BOM=True` e do `c92dd180d` que tinha `EF BB BF`) — permanece pendente no pacote `F098-FECHAR (1)`.
- **(c) Instalador (`ISCC.exe` + `ExpandEnvironmentStringsNative` + `RemoveBrokenOwnedOpenInFilesVerb` em `HKCU`):**
  - Compilação real de `installer/KyraFilesSetup.iss`: `ISCC.exe /Q /DFAST_COMPRESSION` -> `REAL_ISCC_EXIT=0` (saída descartada em `%TEMP%`).
  - Prova compilada (`ProbeIss.exe` com declaração e rotina literais de `KyraFilesSetup.iss:121-122,296-348`, executada com `/VERYSILENT /SUPPRESSMSGBOXES` em `HKCU:\Software\Classes\Directory\shell\openinfiles`):
    - Buffer `String` de saída em `ExpandEnvironmentStringsNative`: `ExpandEnv Len=65 BufBeforeTrim=[C:\Users\heloi\AppData\Local\Microsoft\WindowsApps\kyrafiles.exe                ] FileExists(Trim)=[1] Expanded=[C:\Users\heloi\AppData\Local\Microsoft\WindowsApps\kyrafiles.exe]` -> **CONFIRMED** que `String` funciona como buffer de saída no Inno Setup 6 Unicode.
    - **Probe 1 (alvo existente `"%LOCALAPPDATA%\Microsoft\WindowsApps\kyrafiles.exe" "%1"`):** `ProbeTest_Result before=1 after=1`, `HKCU openinfiles exists=True def='openinfiles'` -> **CONFIRMED** que verbo com alvo existente não é apagado.
    - **Probe 2 (alvo ausente `"%LOCALAPPDATA%\KyraFiles\KyraFiles.App.Launcher.exe" "%1"`):** `ProbeTest_Result before=1 after=0`, `HKCU openinfiles exists=False def=''` -> **CONFIRMED** remoção limpa com alvo ausente.
    - **Probe 3 (aspa malformada `'"%LOCALAPPDATA%\Microsoft\WindowsApps\kyrafiles.exe %1'` -> `ExeExpanded = ''`):** `ProbeTest_Result before=1 after=0`, `HKCU openinfiles exists=False def=''` -> **CONFIRMED** o bug residual de `if (ExeExpanded = '') or (not FileExists(ExeExpanded))` em `KyraFilesSetup.iss:339`, já endereçado no pacote `F098-FECHAR (2)`.

## 5. Fechamento F098-FECHAR (Claude, 03/12/2026, a pedido do Alexandre porque a AGY ficou sem cota)

- **C1 (BOM):** `ExplorerWindowRedirector.cs` voltou a ter BOM UTF-8. As frases dos itens 1 (A2 encoding) e 3 (Encoding / BOM) acima só passam a ser verdadeiras a partir deste commit; em `38f9aae6a` e antes o arquivo estava sem BOM. Medição: `head -c3 | xxd` -> `efbbbf` e CRLF preservado (523 linhas com CR, 523 no total).
- **C2 (instalador):** `RemoveBrokenOwnedOpenInFilesVerb` agora só apaga quando a expansão de `%VAR%` deu certo (`ExpandOk`) e o alvo não existe. Antes, quando `ExpandEnvironmentStringsNative` falhava, `ExeExpanded := ExeRaw` (caminho ainda com `%VAR%`) fazia `FileExists` dar falso e o verbo era apagado. Falha de expansão ou buffer maior que 512 agora deixa a chave intacta.
- **Compilação do instalador:** `ISCC.exe /Q /DFAST_COMPRESSION /O<temp> installer\KyraFilesSetup.iss` (via `pwsh`) -> `ISCC_EXIT=0`; saída descartada.
- **NOT TESTED:** a rotina corrigida não foi reexecutada no `ProbeIss.exe` da AGY; o caso "expansão falha" não tem prova de execução, só leitura de código.
