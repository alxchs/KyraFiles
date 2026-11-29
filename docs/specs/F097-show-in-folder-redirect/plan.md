# F097: plano

## Causa raiz (CONFIRMED, 2026-11-29)

- "Mostrar na pasta" usa `SHOpenFolderAndSelectItems`, que ignora `Folder\shell\open`; quem cobre isso é `ExplorerWindowRedirector`.
- O instalador (`installer/KyraFilesSetup.iss:73`, tarefa `replacewine`) grava `"...\WindowsApps\kyrafiles.exe" "%1"`.
- A detecção (`ExplorerWindowRedirector.IsDefaultFileManager`, `AdvancedViewModel`, `AboutViewModel`) só reconhecia `KyraFiles.App.Launcher.exe`, então o redirecionador ignorava toda janela. `debug.log` sem nenhuma linha "Explorer window".
- `AdvancedViewModel` importava `SetFilesAsDefault.reg`/`UnsetFilesAsDefault.reg`, mas os assets se chamam `SetKyraFilesAsDefault.reg`/`UnsetKyraFilesAsDefault.reg`: o botão de Configurações não aplicava nada.

## Mudança

- `ExplorerWindowRedirector.IsDefaultFileManager()` público, reconhece launcher e alias; os dois viewmodels usam esse método (AC-1, AC-2).
- Nomes de `.reg` corrigidos (AC-3).
- Não mexer: instalador, arquivos `.reg`, lógica de captura do redirecionador.

## Testes

- AC-1/AC-2/AC-3: manual, com build instalado (NOT TESTED até a prova).
