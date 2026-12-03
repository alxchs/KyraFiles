# F098: Tarefas

- [x] T1: Reproduzir em desktop isolado os cenários de quebra (`Win+R`, `explore`, `IFileOpenDialog` com duplo clique e CLSID órfão).
- [x] T2: Atualizar `SetKyraFilesAsDefault.reg` para apontar para `%LOCALAPPDATA%\Microsoft\WindowsApps\kyrafiles.exe` e remover chaves quebradas de `Folder\shell\explore` / `CLSID\{52205fd8-...}`.
- [x] T3: Implementar validação de binário em `ExplorerWindowRedirector.IsDefaultFileManager()`, `CleanupBrokenDefaultRegistrations()` e `RemoveOpenFileDialogRegistrations()`, integrando em `AdvancedViewModel.cs` e `AppUpdateSideloadService.cs`.
- [x] T4: Atualizar `installer/KyraFilesSetup.iss` para auto-reparar chaves quebradas na instalação/atualização e remover CLSIDs de diálogo na desinstalação.
- [x] T5: Compilar Release x64, executar matriz de validação isolada pós-correção e rodar `check-legacy-names.ps1` + `verify_no_index_service.ps1` + revisão `git diff`.
