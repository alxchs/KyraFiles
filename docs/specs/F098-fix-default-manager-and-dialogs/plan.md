# F098: Plano Técnico

## Arquivos confirmados no código atual

1. [SetKyraFilesAsDefault.reg](file:///c:/desenv/utils/KyraFiles/src/KyraFiles.App/Assets/KyraFilesOpenDialog/SetKyraFilesAsDefault.reg)
   - Alterar para registrar exclusivamente `HKCU\SOFTWARE\Classes\Folder\shell\open\command` apontando para `"%LOCALAPPDATA%\Microsoft\WindowsApps\kyrafiles.exe" "%1"` (`hex(2)` `REG_EXPAND_SZ`) com `"DelegateExecute"=""`, alinhado com `installer/KyraFilesSetup.iss:73-74`, e remover chaves quebradas de `Folder\shell\explore\command` e `CLSID\{52205fd8-5dfb-447d-801a-d0b52f2e83e1}` caso tenham ficado da `v4.3.35.0`? Melhor: removê-las via `ExplorerWindowRedirector.CleanupBrokenDefaultRegistrations()` apenas quando apontarem para binário ausente ou ao desativar via `UnsetKyraFilesAsDefault.reg`.
2. [ExplorerWindowRedirector.cs](file:///c:/desenv/utils/KyraFiles/src/KyraFiles.App/Utils/Shell/ExplorerWindowRedirector.cs)
   - Atualizar `IsDefaultFileManager()` (`L322-L329`) para validar a existência real do executável extraído da linha de comando (`TryResolveCommandExecutable`).
   - Adicionar `CleanupBrokenDefaultRegistrations()` em `ExplorerWindowRedirector` para limpar exclusivamente chaves `HKCU\SOFTWARE\Classes` pertencentes ao KyraFiles/Files cujos executáveis ou DLLs estejam ausentes no disco (`Folder\shell\open\command`, `Folder\shell\explore\command`, `CLSID\{52205fd8-5dfb-447d-801a-d0b52f2e83e1}`, `Directory\shell\openinfiles` + `@=openinfiles`, `CLSID\{DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7}`, `CLSID\{C0B4E2F3-BA21-4773-8DBA-335EC946EB8B}`).
   - Adicionar `RemoveOpenFileDialogRegistrations()` para garantir remoção limpa de `{DC1C5A9C-...}` e `{C0B4E2F3-...}` no HKCU mesmo quando a DLL foi apagada.
3. [AdvancedViewModel.cs](file:///c:/desenv/utils/KyraFiles/src/KyraFiles.App/ViewModels/Settings/AdvancedViewModel.cs)
   - Em `SetAsDefaultExplorerAsync()` (`L50-L97`):
     - Limpar registros quebrados antes/depois via `ExplorerWindowRedirector.CleanupBrokenDefaultRegistrations()`.
     - Quando `IsSetAsDefaultFileManager == true`: verificar `File.Exists(Environment.ExpandEnvironmentVariables(@"%LOCALAPPDATA%\Microsoft\WindowsApps\kyrafiles.exe"))` antes de importar `SetKyraFilesAsDefault.reg` (se não existir, fazer fallback para `DetectResult()`).
     - Quando `IsSetAsDefaultFileManager == false`: apagar em `%LOCALAPPDATA%\KyraFiles` apenas os artefatos de launcher/dialog/reg (`KyraFiles.App.Launcher.exe`, `*.dll`, `*.reg`, `Branch.txt`), preservando `settings\` e `crash_guard.log`.
   - Em `SetAsOpenFileDialogAsync()` (`L111-L150`):
     - Quando `IsSetAsOpenFileDialog == true`: exigir que `KyraFiles.App.OpenDialog64.dll` ou `KyraFiles.App.SaveDialog64.dll` exista no `destFolder` antes de registrar.
     - Quando `IsSetAsOpenFileDialog == false`: após tentar `regsvr32 /u` para DLLs presentes, chamar `ExplorerWindowRedirector.RemoveOpenFileDialogRegistrations()` se as DLLs estiverem ausentes/órfãs.
4. [AppUpdateSideloadService.cs](file:///c:/desenv/utils/KyraFiles/src/KyraFiles.App/Services/App/AppUpdateSideloadService.cs)
   - No início de `CheckAndUpdateFilesLauncherAsync()` (`L130`), chamar `ExplorerWindowRedirector.CleanupBrokenDefaultRegistrations()` para auto-curar instalações vindas da `v4.3.35.0` logo ao abrir o KyraFiles.
5. [KyraFilesSetup.iss](file:///c:/desenv/utils/KyraFiles/installer/KyraFilesSetup.iss)
   - Em `CurStepChanged(ssPostInstall)`: limpar chaves `HKCU` quebradas deixadas por versões anteriores (`Folder\shell\open\command` / `explore\command` / `CLSID\{52205fd8-...}` com `Launcher.exe` inexistente; CLSIDs de diálogo sem DLL no disco; `Directory\shell` `openinfiles`).
   - Em `CurUninstallStepChanged(usUninstall)`: incluir remoção de `CLSID\{DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7}`, `CLSID\{C0B4E2F3-BA21-4773-8DBA-335EC946EB8B}`, `Directory\shell\openinfiles` e arquivos de launcher/reg em `{localappdata}\KyraFiles`.

## Verificação planejada

- Compilação `dotnet build src/KyraFiles.App/KyraFiles.App.csproj -c Release -p:Platform=x64 --no-restore -v:minimal -clp:ErrorsOnly` com `0` erros e `0` avisos.
- Matriz de reprodução em desktop isolado (`CreateDesktop`, sem roubar foco e com backup/restore automático do `HKCU`):
  1. Baseline limpo (`A_CleanExplorer`)
  2. Instalador com tarefa `replacewine` (`B_Installer_replacewine`)
  3. Regressão `v4.3.35.0` sem launcher (`C_v4.3.35_Broken`) -> falha reproduzida (`0x800401F5`)
  4. CLSID órfão de OpenDialog (`D_OrphanOpenDialogCLSID`) -> falha reproduzida (`0x8007007E`)
  5. Estado corrigido com novo `SetKyraFilesAsDefault.reg` + validação `Win+R`, `explore`, `IFileOpenDialog` duplo clique, `UnsetKyraFilesAsDefault.reg` e limpeza de registros órfãos.
- Gates obrigatórios: `tools/check-legacy-names.ps1` e `tools/perf/verify_no_index_service.ps1` (Gate F021).
