# Preparação da Próxima Onda (Pós-v4.3.34.0) — AGY, 28/11/2026

Base oficial de partida: `main @ 243e82cfb` (`v4.3.34.0` publicada e verificada no ar em `https://github.com/alxchs/KyraFiles/releases/tag/v4.3.34.0`).

Estado herdado de [production-control.json](../../production/production-control.json): **80 SPECs** mapeadas (`63 completed`, `1 cancelled [F015]`, `1 in_progress [F054]`, `4 not_started [F039, F041, F046, F050]`, `11 in_validation homologáveis`, `1 in_validation reprovada [F035]`).

Ordenação aplicada conforme `METODO.md §26` (1º contenção de recursos/CPU/estabilidade → 2º valor visual → 3º menor esforço) e agrupamento por Release Trains (`D-TRAIN-1`, ~15–20 pts por entrega).

---

## Alertas herdados da `v4.3.34.0` (endereço imediato antes de fechar novo Train)

1. **Gate F021 (`v4.3.34.0`) acusou `CPU em repouso: 19.97 %`** (`AVISO: Consumo de CPU acima do esperado para repouso (< 5%)`, RAM Working Set `345.07 MB`, `KyraFiles.App.IndexService` rigorosamente inativo). Precisa de medição isolada pós-estabilização / investigação via `tools/perf/idle.ps1` antes da próxima release (`AGENTS.md` exige `0%` ou `< 5%`).
2. **Bug operacional em `tools/Quick-Ship.ps1:102`:** no modo `-Full`, `& $iscc @issArgs` falha com `ISCC.exe : You may not specify more than one script filename.` (exigiu rodar `ISCC.exe` direto + `-SkipBuild` na v4.3.32 e na v4.3.34).
3. **`F035` (`SPEC-0031`, 5 pts) REPROVADA no reteste de 27/11 (`025fbbc60`):** `docs/agents/evidence/F035/resultado-20261127-1227.md` registrou `AC-1` em `14/20` (6 rodadas perderam abas em disparo paralelo, ainda que com 0 crashes `1026`) e `AC-5` restaurado/visível porém sem primeiro plano (`Primeiro plano: False`).

---

## Frente 0 — Saúde, Tooling & Desbloqueio de Bug (Prioridade 1, ~1–2 dias / pacote pequeno)

| Pacote `[LIVRE]` | Escopo | Depende de | Critério de pronto |
|---|---|---|---|
| **O2-P0a (Tooling Quick-Ship)** | Corrigir passagem de argumento para `ISCC.exe` em `tools/Quick-Ship.ps1:100-102` (modo `-Full` e `-Fast`) | Nada | `Quick-Ship.ps1 -Full -SkipVerify` (ou invocação equivalente de `[4/5]`) gera `artifacts\Setup\KyraFilesSetup-*.exe` sem `You may not specify more than one script filename` |
| **O2-P0b (Diagnóstico CPU 19,97%)** | Medir `v4.3.34.0` instalada com `tools/perf/idle.ps1` e `verify_no_index_service.ps1`; se mantiver `>= 5%`, identificar thread/componente ofensor em branch `feature/diag-cpu-repouso-v4334` | Nada (app do usuário fechado) | Causa identificada com evidência em `docs/agents/evidence/` ou CPU em repouso confirmada `< 5%` |
| **O2-P0c (`F035` AC-1 / AC-5)** | Investigar corrida restante na fila de ativação paralela (`AC-1` 14/20) e decisão/correção sobre `AC-5` (primeiro plano) | Decisão do Alexandre para `AC-5` (ou fix de foco + corrida `AC-1`) | `tools/perf/test_f035_activation.ps1` com `20/20` no `AC-1` e `AC-5` aprovado conforme decisão |

---

## Frente 1 — Bateria Consolidada de Homologação (`11 SPECs in_validation`)

Executar sem roubar foco do Alexandre (com `KyraFiles.exe` do usuário fechado; scripts com `SW_SHOWNOACTIVATE` + `PrintWindow` + UIA). Seguir a ordem da auditoria (`P4` de `2026-11-25_2118_claude_auditoria-v4.3.33.md`):

| Ordem | SPEC | Pts | Estado / Script verificado | O que falta provar por `AC-n` |
|---:|---|---:|---|---|
| 1 | **F090** (`SPEC-0074`) | 5 | `tools/perf/f090_scale_test.ps1` (já corrigido para abortar se app aberto; temp em `%TEMP%\agy\`) | Escalas 80/100/125/150%, janelas secundárias, `Ctrl++`/`Ctrl+-`, NFR-1 (`ratioW`/`ratioH` UIA + `resultado.csv`) |
| 2 | **F086** (`SPEC-0070`) | 3 | Criar/rodar script `tools/perf/measure_f086_instances.ps1` (conforme `RELATORIO.md`) | `AC-2` a `AC-6` (`NOT TESTED` até aqui) |
| 3 | **F063** (`SPEC-0058`) | 8 | `tools/perf/measure_f063_memory_restore.ps1` *(atenção: restaura janela; rodar só com Alexandre ausente)* | 10 rodadas `C6/C7` + captura tela Sobre `C8` |
| 4 | **F062** (`SPEC-0057`) | 5 | Código e localização declarados prontos; `docs/specs/F062-diagnostico-memoria-ecossistema/tasks.md` ainda em rascunho | Alinhar `tasks.md` ao código real e capturar tela Sobre sem roubar foco |
| 5 | **F060-Onda A** (`SPEC-0055`) | 13 | 78/78 unitários; Onda B (SFTP/Script) movida para backlog final | Provas visuais de tela `M1`, `M2` (Hex) e `M5` (Split/Combine) |
| 6 | **F095** (`SPEC-0079`) | 5 | Re-auditoria `a6fc46b0b` aprovada; build 0 erros | Provar `AC-6` (execução real do instalador removendo legado e registrando 1 pacote) e `AC-9` (CD real `.github/workflows/cd-*.yml` ou dispatch manual) |
| 7 | **Lote 0** (`F017`, `F061`, `F020`, `F022`, `F065`) | 20 | Evidência atual só por commit (`F017` 5p, `F061` 5p, `F020` 2p, `F022` 3p, `F065` 5p); `verify_win_e_health.ps1` e `f017_test_persistence.ps1` existem | Checklist consolidado por `AC-n` com comandos/capturas na versão instalada |

---

## Frente 2 — Onda de Features SDD Aprovadas (`~29 pts` totais → dividir em 2 Trains)

Ordem oficial (`METODO §26` + auditoria `25/11`): **`F054` (fechamento) → `F039` → `F041` → `F046` → `F050-T0`**.

### Train Sugerido A (~11 pts restantes): Fechar `F054` + `F039` (ou fechar `F054` + Frente 0/Frente 1)
1. **`F054` — Prévia técnica** (`SPEC-0050`, 5 pts — *T1 e T2a já entregues na `main @ 243e82cfb`*):
   - `[LIVRE]` **T0**: rodar `tools/perf/f054_preview_baseline.ps1` *(observação: linha 22 usa `%TEMP%\claude\`, ajustar para `%TEMP%\agy\` ao executar pela AGY)* com app fechado → `docs/agents/evidence/F054/baseline.md`.
   - `[LIVRE]` **T2b**: `StructuredTreePreview` (`TreeView`) + `StructuredTreePreviewViewModel` no `InfoPaneViewModel` (alternância Texto ↔ Árvore).
   - `[LIVRE]` **T2c**: suporte YAML na árvore (seguir escolha conservadora `D-F054-1` em `DECISIONS.md` caso não haja outra orientação).
   - `[LIVRE]` **T3**: `CsvPreviewViewModel` + `CsvPreview` virtualizados (100k linhas, respeitando FR-002 e AC-7).
   - `[LIVRE]` **T4**: `tail -f` com `FileShare.ReadWrite | FileShare.Delete`, limite com aviso e cancelamento rápido (`AC-5..7`).
   - `[LIVRE]` **T5**: NFR-001 (`<= 300 ms` para 1 MB), ACs 1–7, captura de tela, Gate F021, `check-legacy-names.ps1`, relatório final.
2. **`F039` — O que está ocupando meu disco** (`SPEC-0035`, 8 pts — `plan.md` e `tasks.md` APROVADOS):
   - Branch dedicada `feature/F039-disk-usage-map` (após devolução do item anterior na `main`, ou worktree isolado via `ia work` para T1 puro sem interferência).
   - Atenção do plano aprovado: `DiskUsageScanner` em `KyraFiles.App.Search.Index` sem acordar `KyraFiles.App.IndexService`, checar `FILE_ATTRIBUTE_RECALL_ON_DATA_ACCESS` (nunca baixar OneDrive só-nuvem), e definir teto medido de RAM em 1M entradas sintéticas na `T5`.

### Train Sugerido B (~16 pts + gate T0): `F041` + `F046` + `F050-T0`
3. **`F041` — Comparar e sincronizar duas pastas** (`SPEC-0037`, 8 pts — `plan.md` e `tasks.md` APROVADOS): `T1..T4` (sem espelho/apagar no destino; `ContentHash` em blocos; integração com `IOperationQueue`; 100k arquivos/lado <= 5s).
4. **`F046` — Busca profunda na rede** (`SPEC-0042`, 8 pts — `plan.md` e `tasks.md` APROVADOS): `T0 R-rede-baseline` (pode rodar cedo em paralelo) → `T1..T4` (`NetShareEnum` via `CsWin32` + `DirectPInvoke` `NETAPI32.dll`; timeout desde enumeração inicial).
5. **`F050-T0` — Terminal embutido (apenas medição T0)** (`SPEC-0046`, **aprovado só até T0**): prototipar e comparar `WebView2 + xterm.js` vs renderizador VT nativo com números de RAM, tempo até prompt, impacto no instalador e Job Object (`KILL_ON_JOB_CLOSE`); parar para decisão do Alexandre antes de `T1..T3`.

---

## Nota de ambiente observada em 28/11/2026

- `docs/agents/evidence/F036/` tem 3 CSVs guardados no stash local `f036-csvs-ship` (do `/ship v4.3.34.0`), pois `main` inclui `b15d1ff49` (F096) exigindo `KYRAFILES_WRITE_EVIDENCE=1` para não sujar a árvore durante `dotnet test`.
- `backup/feature/F054-technical-preview-pre-merge` preserva o histórico pré-squash da entrega parcial F054.
