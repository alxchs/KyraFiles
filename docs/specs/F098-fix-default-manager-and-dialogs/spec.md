# F098: Correção da associação como gerenciador padrão e proteção dos diálogos de arquivo

Status: PROPOSTA (correção urgente de regressão em produção após `v4.3.35.0`, 2026-12-03)

## 1. Problema

Na publicação `v4.3.35.0` (`c92dd180d`), a correção do nome do arquivo `.reg` em `AdvancedViewModel` (`SetKyraFilesAsDefault.reg`) passou a aplicar chaves em `HKCU\SOFTWARE\Classes\Folder\shell\open\command`, `Folder\shell\explore\command` e `CLSID\{52205fd8-5dfb-447d-801a-d0b52f2e83e1}\shell\opennewwindow\command` apontando para `%LOCALAPPDATA%\KyraFiles\KyraFiles.App.Launcher.exe` com `DelegateExecute = ""`.

Porém `Quick-Ship.ps1` / `Publish-Release.ps1` compilam via `dotnet build` (sem `Build-Native.ps1` e sem VS C++ instalado na `HELOIZE-PC`), logo `KyraFiles.App.Launcher.exe`, `KyraFiles.App.OpenDialog64.dll` e `KyraFiles.App.SaveDialog64.dll` **não existem** no pacote publicado nem na pasta instalada.

Consequências reproduzidas:
1. **Executar (`Win+R`) e barra de endereços/verbos do Shell:** falham com `CO_E_APPNOTFOUND` (`0x800401F5`, `"Application not found"` / `"Aplicativo não encontrado"`).
2. **Diálogos de Abrir/Salvar arquivos:** registros órfãos em `CLSID\{DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7}` ou `{C0B4E2F3-BA21-4773-8DBA-335EC946EB8B}` apontando para DLLs ausentes geram `0x8007007E` (`FileNotFoundException`) e não são removidos ao desativar a opção, além de sobrescritas órfãs em `Folder\shell\explore` / `Directory\shell` quebrarem a navegação padrão.
3. **Desativação destrutiva:** desligar "Definir como gerenciador de arquivos padrão" em Configurações > Avançado executava `Remove-Item -Recurse` em `%LOCALAPPDATA%\KyraFiles`, ameaçando `settings\` e `crash_guard.log`.

## 2. Critérios de aceite

- **AC-1:** Ativar "Definir como gerenciador de arquivos padrão" em Configurações > Avançado associa `Folder\shell\open\command` a um executável existente (`%LOCALAPPDATA%\Microsoft\WindowsApps\kyrafiles.exe "%1"`) e **não** escreve `Folder\shell\explore\command` nem `CLSID\{52205fd8-...}` apontando para binário inexistente; se o executável alvo não existir no disco, a associação não é gravada.
- **AC-2:** Executar (`Win+R` / `ShellExecuteEx`), verbo `explore` e duplo clique em pastas/unidades dentro de `OpenFileDialog` (`IFileOpenDialog`) funcionam sem erro (`0x00000000`) tanto na opção padrão quanto com associação ativada via Configurações ou tarefa `replacewine` do instalador.
- **AC-3:** `ExplorerWindowRedirector.IsDefaultFileManager()` retorna `false` se o executável referenciado em `Folder\shell\open\command` não existir no disco.
- **AC-4:** Desativar "Definir como gerenciador de arquivos padrão" ou "Usar como diálogo padrão de abrir/salvar" remove todas as chaves KyraFiles/Files (inclusive CLSIDs órfãos de diálogo sem DLL presente no disco) e preserva `settings\` e `crash_guard.log` em `%LOCALAPPDATA%\KyraFiles`.
- **AC-5:** Na inicialização (`AppUpdateSideloadService.CheckAndUpdateFilesLauncherAsync`) e no instalador (`KyraFilesSetup.iss` na instalação e desinstalação), associações quebradas do KyraFiles/Files (`KyraFiles.App.Launcher.exe` ausente, `OpenDialog`/`SaveDialog` sem DLL, `Directory\shell` = `openinfiles`) são auto-reparadas sem tocar associações de terceiros.
