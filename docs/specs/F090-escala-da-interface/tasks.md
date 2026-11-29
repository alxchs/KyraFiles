# F090 - Tarefas. Um commit por tarefa. Branch: `feature/f090-escala`, saindo da `main`.

- [ ] **T0: Spike de viabilidade, sem entrega (AC-1, AC-4, AC-5, AC-7)**
  - Em branch descartável, aplicar a opção A (transformação com layout compensado) na raiz e medir: corte, faixas, popups, clique e arraste, região de arraste da barra de título (`DragZoneHelper.cs:30`).
  - Pronto: relatório em `docs/agents/` com capturas e a decisão A, B ou C.
- [x] **T1: Modelo e persistência (FR-1, FR-2, AC-3)**
  - `AppUiScalePercent` em `IAppearanceSettingsService` e `AppearanceSettingsService` (padrão 100%, persistido em settings).
- [x] **T2: Serviço de aplicação (FR-3, AC-1, AC-2, AC-6, AC-7)**
  - `IUiScaleService` e `UiScaleService` aplicando transformação visual com layout compensado na `MainWindow` e janelas secundárias (`SettingsDialog`, `ToolbarCustomizationDialog`, `PropertiesWindow`, `HexEditorWindow`), e sincronização imediata em tempo real sem reiniciar o app.
  - Revisão 11/11/2026: corrigido bug de escala quadrática (`Scale` + `TransformMatrix`), corrigidos cálculos de `DragZoneHelper` e `FastContextFlyout`, extraída matemática pura para `UiScaleMath` com 19 asserções verdes em `tests/test-ui-scale-math.ps1`.
- [x] **T3: Interface em Configurações (NFR-3)**
  - `SettingsCard` e `ComboBoxEx` em `AppearancePage.xaml`; `AppearanceViewModel` com opções (80%, 90%, 100%, 110%, 125%, 150%); strings en-US e pt-BR; nome acessível.
- [ ] **T4: Popups, diálogos e atalhos (AC-4, AC-5)** — janelas secundárias (`SettingsDialog`, `ToolbarCustomizationDialog`, `PropertiesWindow`, `HexEditorWindow`) cobertas e `SettingsDialog` capturado a 125% (`docs/agents/evidence/f090/settings_125.png`); `D-F090-1` Opção A (v1 conservadora) aprovada em 18/11/2026; atalhos de teclado `Ctrl++`/`Ctrl+-` ficam como verificação manual (`NOT TESTED` via automação por regra de foco).
- [x] **T5: Prova de tela e desempenho (AC-1..AC-3, NFR-1)**
  - `tests/test-ui-scale-math.ps1`: **19/19 PASS**.
  - `tools/perf/f090_scale_test.ps1 -WaitSeconds 16` executado na `v4.3.34.0` (29/11/2026): **4/4 escalas (`80%`, `100%`, `125%`, `150%`) com `OBSERVED_PASS`** (`1892x887`, `RatioW=0,996`, `RatioH=0,991`, `IdleCpuPercent=0`, `WorkingSetMB=266,02–296,76 MB`, `IndexServiceActive=False`), capturas em `docs/agents/evidence/f090/` (incluindo `settings_125.png`).
  - Consolidado no handoff `docs/agents/handoffs/2026-11-29_frente1-homologacao.md`.

Regras: sem roubar foco; temporários em `%TEMP%\agy\<GUID>\...`; sem push nem merge sem pedido do Alexandre.
