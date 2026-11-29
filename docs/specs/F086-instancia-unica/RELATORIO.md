# F086 - Relatorio de Validacao

Data original: 02/11/2026  
Reteste completo (Frente 1): **29/11/2026** na versao **v4.3.34.0** (`tools/perf/measure_f086_instances.ps1`, evidencia em `docs/agents/evidence/F086/resultado.csv`).

## Estado por AC (29/11/2026)

| AC | Estado | Resultado | Evidencia |
|---|---|---|---|
| AC-1 | `CONFIRMED` | `PASS` | `Processos=1, PIDInicial=18268, PIDFinal=18268` apos disparo sem args |
| AC-2 | `CONFIRMED` | `PASS` | `Processos=1, Abas=(Windows, Home, System32)` apos `kyrafiles.exe C:\Windows\System32` |
| AC-3 | `CONFIRMED` | `PASS` | App fechado + 2 aberturas simultaneas (`C:\Windows`, `C:\Windows\System32`) -> `Processos=1, Abas=(Windows, System32)` |
| AC-4 | `CONFIRMED` | `PASS` | Com `OpenTabInExistingInstance=false`, manteve `Processos=1, PID=18268` |
| AC-5 | `FAILED` | `FAIL` | Principal suspenso (`NtSuspendProcess`, `HungPID=22052`) bloqueou a segunda instancia por `18048ms` (`AssumedPID=none`) |
| AC-6 | `OBSERVED` | `PASS` | `kyrafiles.exe -outputpath <arquivo>` abriu processo isolado (`DialogPID=11672, Hwnd=0x6B0A26`, encerrou apos conclusao do fluxo `-outputpath`) |

## Bug Real Exposto no AC-5

- Em `src/KyraFiles.App/Program.cs:479`, `RedirectActivationTo` executa `keyInstance.RedirectActivationToAsync(args).AsTask().Wait()` de forma bloqueante e sem timeout.
- Quando a instancia primaria esta congelada (`HungPID=22052`), `RedirectActivationToAsync` nunca retorna e nenhuma nova instancia assume dentro da janela de `<= 18s`.
- **Acao:** Spec mantida em `in_validation` ate correcao de timeout + takeover/desregistro de chave em `Program.cs:479` (em branch propria).

---

## Historico (02/11/2026)
- Medicao original: n = 1 rodada, `AC-1` OBSERVED (PID 25252), `AC-2..6` NOT TESTED. Memoria privada: 290 MB.
- Defeitos corrigidos na ocasiao: `Themes/Generic.xaml`, `Package.appxmanifest` duplicado e `Remove-AppxPackage -PreserveApplicationData`.
