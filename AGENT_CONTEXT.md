# CONTEXTO DE DESENVOLVIMENTO

Estado atual, curto. Atualize ao mudar de fase/tarefa (METODO.md §1).

```text
PROJECT        KyraFiles. Regras: MASTER_SPEC.md; continuidade: docs/agents/CONTINUITY.md
OBJECTIVE      File manager moderno com UX mais previsível. Ver MASTER_SPEC.md §2 e §44
REGRA DA MAIN  PROIBIDO alterar direto na main. AGY e Claude criam branches próprias (feature/<nome>) e integram via squash/rebase + ff-only mantendo histórico linear.
REGRA WORKFLOW DESCONTINUAÇÃO DA COLAB (09/11/2026 - Alexandre): Branch colab descontinuada e apagada local e remotamente. O projeto agora trabalha exclusivamente com a main (branches feature/<nome> saindo da main e integradas via squash/rebase + ff-only).
REGRA CICLO    RELEASE TRAINS (18/11/2026 - Alexandre, D-TRAIN-1): Lotes de 3–5 SPECs (~15–20 pts) por Train, com 1 build Release x64 (0/0), 1 bateria consolidada de validação/UIA/Gate F021/Win+E e 1 instalador por lote.
REGRA PERF     MANDATÓRIO: Em HIPÓTESE ALGUMA devolver na main com performance pior que a main anterior. Sem lentidão.
REGRA RELAT    Todo final de lote/spec exige relatório de conclusão com detalhes importantes, pontos de atenção e comparativo de performance.
FILA           🟢 [ONDA 2 PREPARADA] Frente 0 (CPU repouso v4.3.34.0 19,97%, Quick-Ship ISCC, F035 bloqueado) · Frente 1 (Homologação 11 SPECs in_validation: F090→F086→F063→F062→F060-Onda A→F095→Lote 0) · Frente 2 (F054 resto T0/T2b..T5 → F039 → F041 → F046 → F050-T0)
REGRA FOCO     MANDATÓRIO (29/10/2026): NUNCA roubar o foco da tela do usuário. Na HELOIZE-PC, testes podem rodar o tempo todo sem janela visível/foco.
REGRA VERSAO   MANDATÓRIO (21/10/2026): O número da versão DEVE ser incrementado a CADA atualização integrada na main.
MAQUINA        18/11/2026 (Alexandre): Desenvolvimento 100% centralizado na HELOIZE-PC; testes liberados o tempo todo; produção contínua sem IA ociosa.
CURRENT BRANCH feature/prep-proxima-onda (AGY, 28/11/2026): preparação da próxima onda após v4.3.34.0 publicada (main @ 243e82cfb); plano completo em docs/agents/handoffs/2026-11-28_1835_agy_preparacao-proxima-onda.md.
LAST DECISION  28/11/2026: v4.3.34.0 publicada (243e82cfb) com F054 parcial (T1 + T2a); pendentes D-F054-1 (YAML T2c), F035 (AC-1/AC-5) e F050 T1-T3 pós-T0.
NEXT ACTION    Integrar feature/prep-proxima-onda na main (ou iniciar F054 restante / lote de homologação / diagnóstico CPU v4.3.34.0 a partir da main @ 243e82cfb).
BLOCKER        F035 (AC-1 14/20 e AC-5 sem primeiro plano aguardando decisão/correção); F050 T1-T3 aguardando T0 + decisão do Alexandre.
PRODUCAO       2026-11-28: fonte de verdade em docs/production/production-control.json (main @ 243e82cfb, 63 concluídas, 1 cancelada, 11 in_validation homologáveis, 1 in_validation reprovada [F035], 1 in_progress [F054], 4 not_started [F039/F041/F046/F050]).