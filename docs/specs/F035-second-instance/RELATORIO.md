# Relatório de Validação: SPEC-0031 (F035 — Segunda instância e abertura direta)

**Última atualização:** 29/11/2026
**Branch:** `feature/f035-ac1-ac5-fix`
**Status:** EM VALIDAÇÃO (`in_validation` — AC-1/AC-2/AC-3 confirmados; AC-5 aguardando validação final de primeiro plano no desktop `Default`; T4/T5 AC-4 ainda abertos)
**Pontos:** 5 pts
**Evidências atuais:** `docs/agents/evidence/F035/` (`resultado-20261129-0010.csv`, `resultado-20261129-0010.md`, `ac5_janela_ativa.png`, `nfr001-20261129.csv`)

---

## 1. Correções Aplicadas nesta Rodada (O2-P0c / Deadlock ao estacionar)
1. **Deadlock WinUI 3 `ReferenceTrackerNativeObjectWrapper` x GC bloqueante (`kyra_8964.dmp`):**
   - `MemoryTrimHelper.cs` e `AppMemoryHelper.cs`: removidos `GC.Collect(..., blocking: true, compacting: true)` e `GC.WaitForPendingFinalizers()` em background (substituídos por coleta não bloqueante `GCCollectionMode.Default`/`Optimized` com `blocking: false`, mantendo `K32EmptyWorkingSet`).
   - `App.xaml.cs` (`TryEmptyWorkingSetWhenIdle`): aguarda janela de 2,5 s cancelável antes de podar working set, evitando corrida no ciclo estacionar/retomar.
   - `MainWindow.xaml.cs` (`ShowAndRestoreWindow`): cancela trims pendentes (`MemoryTrimHelper.CancelPendingTrim()`, `AppMemoryHelper.NotifyActivity()`).
2. **Estacionamento, retomada e latência de abas (`AC-1` / `AC-5`):**
   - `Program.cs`: referência estática `_currentAppInstance` para impedir coleta pelo GC quando estacionado.
   - `App.xaml.cs`: `args.Handled = true` antes do primeiro `await` em `Window_Closed`; guarda `!AppModel.IsMainWindowClosed` após `WaitClosingAll()`; `CheckAppUpdate()` adiado em `Task.Run` com delay de 5 s na retomada.
   - `MainPageViewModel.cs`: `PrepareStartupTabsSignal()` e carregamento único (`_initialResourcesLoaded`) de tema/drives/rede ao reutilizar `MainPage` em cache.
   - `MainWindow.xaml.cs`: serialização de ativações concorrentes com `_activationGate` (`SemaphoreSlim(1, 1)`), `NavigateToMainPageAndWaitAsync`, e restauração em `ShowAndRestoreWindow()`.
   - `Win32Helper.WindowManagement.cs` / `NativeMethods.txt`: `IsIconic` + `ShowWindow(SW_RESTORE)`, `BringWindowToTop`, `SwitchToThisWindow`.
   - `tools/perf/test_f035_activation.ps1`: fechamento real via `WM_CLOSE` com falha explícita se permanecer visível; medição de Z-order real normal (`IsTopZOrderWindow`) e separação explícita entre desktop isolado (`exebox-...`) e `InputDesktop`.

---

## 2. Matriz de Critérios de Aceite (Estado Verificado em 29/11/2026)

| ID | Cenário | Estado | Evidência / Observação Real |
|---|---|---|---|
| **AC-1** | 5 aberturas com < 1 s (principal estacionada), 20 rodadas | `CONFIRMED` | **20/20 rodadas** aprovadas (`resultado-20261129-0010.csv`), `7,9s`–`11,4s` para convergência das 5 abas, 0 eventos 1026 |
| **AC-2** | Files fechado: 2 aberturas -> 1 janela com 2 pastas | `CONFIRMED` | 1 janela, 2 abas (`System32`, `Windows`), 0 eventos 1026 (`resultado-20261129-0010.csv`) |
| **AC-3** | Diálogo `-outputpath` permanece isolado | `CONFIRMED` | Processo de diálogo isolado ativo, 0 eventos 1026 (`resultado-20261129-0010.csv`) |
| **AC-4** | Abertura direta de `%LOCALAPPDATA%\Programs\KyraFiles\KyraFiles.exe` | **FALHA (`T4`/`T5` pendentes)** | Sonda real em 29/11/2026 gerou evento `.NET Runtime` 1026 + `Application Error` 1000 (`COMException 0x80040154 REGDB_E_CLASSNOTREG`) |
| **AC-5** | Principal estacionada trazida à frente | `OBSERVED` (visível/restaurada/aba/TopoZ) / `NOT TESTED` (foreground em `Default`) | No desktop isolado `exebox-...`: `Visivel=True`, `Restaurada=True`, `AbaWindows=True`, `TopoZ=True`, captura em `ac5_janela_ativa.png` (`1892x887`); `GetForegroundWindow()` retorna `0x0` fora do `InputDesktop` (`Default`) |
| **NFR-001** | Abertura única com janela já aberta ≤ 2 s (10 rodadas) | `OBSERVED` (parcial) | `6/10` ≤ 2 s (`1154`–`1958 ms`: `System32`, `Media`, `Fonts`, `Cursors`, `Tasks`, `Temp`); `4/10` > 2 s (`Help` `2639 ms`, `Resources` `2802 ms`, `Inf` `4340 ms`, `Web` `5263 ms`) em `nfr001-20261129.csv` |
