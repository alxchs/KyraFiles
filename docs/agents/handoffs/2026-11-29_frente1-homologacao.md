# Handoff — Frente 1: Homologação Consolidada das SPECs `in_validation` (29/11/2026)

**Branch:** `feature/frente1-homologacao` (base `main @ 0b2459e34`, builds sobre `v4.3.34.0`)  
**Executor:** AGY  
**Regra de execução:** Execução não-intrusiva sem roubo de foco do desktop (`OpenDesktop("Default")` + `PrintWindow(..., 2)` + UIA somente leitura / padrões UIA).

---

## Resumo do Lote Validado

| SPEC | Legacy | Pontos | Decisão Frente 1 | Evidência Principal |
|---|---|---|---|---|
| `SPEC-0074` | `F090` | 5 | **`completed`** | `tests/test-ui-scale-math.ps1` (19/19 PASS); `f090_scale_test.ps1 -WaitSeconds 16` **4/4 escalas `OBSERVED_PASS`** (80/100/125/150%, `1892x887`, `IdleCpuPercent=0`, `WorkingSetMB=266,02–296,76`, `IndexServiceActive=False`); `settings_125.png` sem clipping. (`Ctrl++`/`Ctrl+-` segue `NOT TESTED` por automação para não enviar entrada global). |
| `SPEC-0057` | `F062` | 5 | **`completed`** | `EcosystemMemoryDiagnosticsTests` **8/8 PASS** (`396ms`); `About > Ecosystem Memory Usage` capturado (`docs/agents/evidence/F062/about_memory.png`: `RAM: 296.4 MB \| Private: 171.3 MB (1 active process(es))`, `Version: 4.3.34.0 • 2026-11-29 00:03:26`) batendo com `Get-Process` (`WS=308.05 MB \| Priv=173.12 MB`). `tasks.md` reconciliado. |
| `SPEC-0017` | `F020` | 2 | **`completed`** | `tools/perf/test_f020_logic.ps1` **16/16 PASS**; validação ao vivo na `v4.3.34.0` (`c:\windows\` + `C:\WINDOWS` -> `count=1 names=(Windows)`); aba Settings substituída intencionalmente por janela modal na `F082` (já `completed`). |
| `SPEC-0019` | `F022` | 3 | **`completed`** | DI de `IHelpService`/`HelpService` e `HelpViewModel` confirmado em `AppLifecycleHelper.cs`; pacote único `KyraFiles 4.3.34.0` instalado em `Programs\KyraFiles`; 4 execuções contínuas > 19s sem crash na bateria da `F090`. |
| `SPEC-0070` | `F086` | 3 | **Mantida `in_validation` (BUG REAL)** | `tools/perf/measure_f086_instances.ps1` (`docs/agents/evidence/F086/resultado.csv`): **AC-1..AC-4 `PASS`**, **AC-6 `PASS`** (`DialogPID=11672, Hwnd=0x6B0A26`), **`AC-5` `FAIL`** (`HungPID=22052, AssumedPID=none, Tempo=18048ms`). Bug localizado em `src/KyraFiles.App/Program.cs:479` (`keyInstance.RedirectActivationToAsync(args).AsTask().Wait()` bloqueia sem timeout quando a instância primária está suspensa). |
| `SPEC-0058` | `F063` | 8 | **Mantida `in_validation`** | `C8` visual confirmado via `F062/about_memory.png`; benchmark visual de 10 restaurações (`tools/perf/measure_f063_memory_restore.ps1`) não pôde rodar com segurança porque usa `SetWindowVisualState(Normal)` + `CopyFromScreen` (roubo de foco e incompatível com desktop isolado), e `MemoryTrimHelper.cs` tem correção pendente em `feature/f035-ac1-ac5-fix`. |
| `SPEC-0055` | `F060` | 13 | **Mantida `in_validation`** | **74/74 testes unitários PASS** (`SplitEngineTests`, `CombineEngineTests`, `HexFileBufferTests`, `HexFileSaverTests`, `HexHelpersTests`, `NaturalSearchParserTests`, `NaturalSearchPostFilterTests` em `5s 548ms`) + CSVs headless 4 GB conferidos. Telas reais WinUI de Split/Combine (`M1-T5`), Hex Editor (`M2-T5`) e Search chips (`M5-T3`) ainda `NOT TESTED` ao vivo. (Onda B adiada em `D-F060-2`). |
| `SPEC-0079` | `F095` | 5 | **Mantida `in_validation`** | `Get-AppxPackage KyraFiles*` -> pacote único `KyraFiles 4.3.34.0` em `Programs\KyraFiles`; regex `-creplace` de `.github/scripts/Configure-AppxManifest.ps1:53` validada preservando `namespace KyraFiles.App`. Pendente execução real do workflow CD (`AC-9`) e re-instalação limpa do setup. |
| `SPEC-0059` | `F065` | 5 | **Mantida `in_validation`** | **22/22 testes unitários PASS** (`EverythingResultLineTests`, `EverythingQueryScopeTests` em `386ms`) + CSVs `t0_baseline.csv`/`t4_comparison.csv` conferidos. Captura visual ao vivo da coluna Nome + Caminho em Detalhes (`AC-1..AC-7`) ainda `NOT TESTED`. |
| `SPEC-0014` | `F017` | 5 | **Mantida `in_validation`** | `verify_win_e_health.ps1 -RunSelfTest` **7/7 PASS**; entrada `HKCU\...\Run\KyraFilesWatchdog` registrada; porém execução ao vivo na sessão retornou `[FALHA]` (`HotkeyService vivos: 0; Watchdog vivos: 0`) e atalho físico `Win+E` depende da sessão real do usuário. |
| `SPEC-0056` | `F061` | 5 | **Mantida `in_validation`** | Idem `F017`: self-test `7/7 PASS`; execução ao vivo `[FALHA]` com 0 processos Watchdog/Hotkey ativos na sessão atual + verificação física do `Win+E` pendente no desktop do Alexandre. |

---

## Próximas Ações Recomendadas

1. **Corrigir `F086 AC-5` em branch dedicada:** adicionar timeout + lógica de takeover/substituição de chave em `src/KyraFiles.App/Program.cs:479` (`RedirectActivationToAsync`).
2. **Validar em sessão com o usuário fora do teclado ou manualmente:**
   - `F035 AC-5` na `Default` desktop (confirmar `Primeiro plano=True` real em `feature/f035-ac1-ac5-fix`).
   - `F063` C6/C7 (adaptar `measure_f063_memory_restore.ps1` para `PrintWindow` e rodar após `F035`).
   - `F017`/`F061` (confirmar `KyraFiles.Watchdog.exe` / `KyraFiles.HotkeyService.exe` ativos na sessão do usuário + `Win+E`).
   - `F060-Onda A` (`M1-T5`, `M2-T5`, `M5-T3`) e `F065` (capturas de tela de UI ao vivo).
   - `F095 AC-9` (execução real do pipeline CD / instalador).
