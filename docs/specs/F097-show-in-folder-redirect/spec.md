# F097: "Mostrar na pasta" abre no KyraFiles

Status: APROVADO (correção de backend, regra de urgência de 06/11/2026) · 2026-11-29

## Problema

Com o KyraFiles marcado como gerenciador de arquivos padrão pelo instalador, o botão "Mostrar na pasta" de navegadores (ex.: lista de downloads do Vivaldi) abre o Explorador do Windows.

## Critérios de aceite

- **AC-1** Dado o KyraFiles aberto e associado como padrão pelo instalador, quando outro programa pede "mostrar na pasta", então a pasta abre no KyraFiles com o item selecionado e a janela do Explorador fecha.
- **AC-2** Dado o KyraFiles associado como padrão por qualquer um dos dois caminhos (instalador ou Configurações), então Configurações > Avançado mostra a opção ligada.
- **AC-3** Ligar/desligar "padrão" em Configurações > Avançado aplica de fato a associação.

## Fora de escopo

- Redirecionar com o KyraFiles fechado (o redirecionador vive no processo do app).
- Unificar instalador e Configurações num único caminho de associação.
