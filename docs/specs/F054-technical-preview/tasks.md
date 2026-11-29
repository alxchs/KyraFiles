# F054 — Prévia técnica — TASKS

Status: APROVADO (Claude, 25/11/2026). Seguir também os "Ajustes da revisão" do `plan.md`.

Regras: seguir `plan.md`; build Release x64 sem erros; medir NFR-001 (≤ 300 ms para 1 MB); manter gate F021 (`verify_no_index_service.ps1`) e `check-legacy-names.ps1` verdes; temporários em `%TEMP%\agy\<GUID>\desenv\utils\KyraFiles\Files\`.

- [ ] **T0 — Medição baseline da prévia atual.** Medir tempo de abertura e memória de `CodePreview` e `TextPreview` para arquivos `.cs`, `.json`, `.csv` e `.log` (1 MB e 200 MB) e registrar em `docs/agents/evidence/F054/baseline.md`. Atende: ponto em aberto §8, NFR-001.
  - `[LIVRE]` T0 · depende de nada (rodar quando não houver `KyraFiles.exe` em uso pelo usuário; ajustar caminho temporário para `%TEMP%\agy\` se executado pela AGY) · pronto = `docs/agents/evidence/F054/baseline.md` com tempos e pico de RAM para 1 MB e 200 MB via `tools/perf/f054_preview_baseline.ps1` · NÃO inclui = alterações de código
- [x] **T1 — Realce de sintaxe estendido e numeração de linha.** _(Entregue na `main` em `243e82cfb` / `v4.3.34.0`: realce JSON/YAML/INI/TOML/shell/SQL/Python, números de linha, paleta sem vermelho, leitura limitada em `BaseStorageFile.ReadTextAsync` e testes `PreviewCodeLanguagesTests`; prova visual de tela permanece pendente na T5.)_ Atende: US1, AC-1, FR-003.
- [ ] **T2 — Prévia em árvore para JSON/XML/YAML.** Criar `StructuredTreePreviewViewModel` e `StructuredTreePreview` com nós recolhíveis e exibição de linha/coluna em erro de sintaxe. Atende: US2, AC-2, AC-3.
  - `[FEITO]` (integrado na `main @ 243e82cfb`, `v4.3.34.0`) T2a · pronto = montador `StructuredTreeBuilder` para JSON/XML com limite de nós, cancelamento e linha/coluna do erro, com 10 testes `StructuredTreeBuilderTests` verdes · NÃO inclui = tela, YAML
  - `[LIVRE]` T2b · depende de T2a (já na `main`) · pronto = `StructuredTreePreview` (`TreeView`) + `StructuredTreePreviewViewModel` ligados no `InfoPaneViewModel` com alternância Texto ↔ Árvore · NÃO inclui = YAML, CSV, `tail -f`
  - `[LIVRE]` T2c · depende de T2a e decisão `D-F054-1` em `DECISIONS.md` (conservador: leitor próprio por indentação em `StructuredTreeBuilder`) · pronto = suporte a árvore YAML com testes unitários AOT-safe · NÃO inclui = CSV, `tail -f`
- [ ] **T3 — Prévia tabular virtualizada para CSV.** Criar `CsvPreviewViewModel` e `CsvPreview` com leitura sob demanda para 100 mil linhas sem carregar tudo em RAM. Atende: US3, AC-4.
  - `[LIVRE]` T3 · depende de nada (`T2b` independente) · pronto = `CsvPreviewViewModel` + `CsvPreview` virtualizados respeitando limite de FR-002 e cancelamento AC-7, com testes de janela/memória · NÃO inclui = `tail -f`
- [ ] **T4 — Modo acompanhar (`tail -f`), limite de arquivo e cancelamento rápido.** Atualizar `TextPreviewViewModel.cs` e `InfoPaneViewModel.cs` para `FileShare.ReadWrite | FileShare.Delete`, leitura limitada em arquivos > limite, botão "Acompanhar" e cancelamento de prévias intermediárias. Atende: US4, AC-5, AC-6, AC-7, FR-001, FR-002.
  - `[LIVRE]` T4 · depende de nada · pronto = leitura incremental com `FileShare.ReadWrite | FileShare.Delete`, toggle "Acompanhar", aviso de truncamento e cancelamento de prévias intermediárias · NÃO inclui = validação NFR-001 em lote
- [ ] **T5 — Validação de performance (NFR-001) e fechamento.** Medir tempo de exibição (≤ 300 ms em 1 MB) e uso de RAM; validar ACs 1–7, rodar gate F021 e `check-legacy-names.ps1`, atualizar `STATUS.md` e `AGENT_CONTEXT.md`. Atende: NFR-001.
  - `[LIVRE]` T5 · depende de T0, T2b, T2c, T3, T4 · pronto = evidências AC-1..AC-7 + NFR-001 registradas, captura de tela, Gate F021 e `check-legacy-names.ps1` aprovados, relatório final emitido · NÃO inclui = outras SPECs
