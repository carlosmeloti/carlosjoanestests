---
name: Pedidos da pré-venda
overview: Levar para a tela de Pedidos da pré-venda os ajustes de layout do PDV a partir dos filtros recolhíveis, da pesquisa mais estreita, do foco inicial e das setas do teclado.
todos:
  - id: pesquisa-foco
    content: Estreitar a pesquisa, focar ao entrar e navegar a grade com as setas
    status: completed
  - id: filtros
    content: Painel de filtros recolhível, sem ciclo de caixa, com resumo do período
    status: completed
  - id: trilha-blocos
    content: Trilha centralizada e seletor Grade/Blocos gravado nos ajustes locais
    status: completed
  - id: detalhe
    content: Painel central com toggles de status, Confirmar e os botões sem texto cortado
    status: completed
  - id: doc
    content: Atualizar docs/fluxos/03-pedidos.md com a tela da pré-venda
    status: completed
isProject: false
---

# Pedidos da pré-venda

A tela está em [src/AcaiPos.PreVenda/MainWindow.xaml](src/AcaiPos.PreVenda/MainWindow.xaml) (por volta da linha 625) e em [src/AcaiPos.PreVenda/PedidosPreVenda.cs](src/AcaiPos.PreVenda/PedidosPreVenda.cs). A referência é [src/AcaiPos.Desktop/Views/PedidosView.xaml](src/AcaiPos.Desktop/Views/PedidosView.xaml). A pré-venda continua sem concluir venda.

## Lista

- Pesquisa na mesma faixa do PDV: duas partes da linha, com canal, status, data e Atualizar ao lado. Ao abrir Pedidos, o cursor entra nessa caixa.
- Seta para baixo na pesquisa seleciona o primeiro pedido e leva o foco para a lista. Na grade, cima e baixo andam uma linha. Subir da primeira linha devolve o foco à pesquisa.
- Painel de filtros avançados com botão para recolher e para abrir de novo. Entram período, horário, canal, status, entrega ou retirada e pagamento, mais o resumo do período (quantidade, ticket médio dos pagos e a parte que não está cancelada). O ciclo de caixa fica só no PDV.
- Trilha de status entre a pesquisa e a lista, centralizada, no tamanho do PDV. Ela acompanha o pedido selecionado. Cancelado deixa a trilha opaca e a legenda em aviso, com o motivo.
- Seletor Grade e Blocos, gravado em [src/AcaiPos.PreVenda/AjustesLocais.cs](src/AcaiPos.PreVenda/AjustesLocais.cs). Blocos em quatro colunas. Setas: cima e baixo pulam uma linha de blocos, esquerda e direita andam um bloco. O segundo clique num bloco já selecionado abre o detalhe.
- Linha e bloco com a faixa colorida do status à esquerda e o fundo de seleção do PDV.
- O detalhe deixa a coluna lateral e passa ao painel central de 800 px, aberto pelo lápis ou pelo segundo clique no bloco. Some a linha de canal e status. Os destinos viram botões na mesma linha, do status atual até o fim da trilha de entrega ou retirada. O atual abre pressionado. Confirmar só vale depois de um status à frente e fica oculto em Finalizado e Cancelado. O botão grande de avançar sai, porque ele só repetia o próximo passo. Informar forma, motivo e Cancelar pedido permanecem. Fechar e Cancelar pedido usam padding vertical zero para o texto não cortar.
- [docs/fluxos/03-pedidos.md](docs/fluxos/03-pedidos.md) passa a descrever essa tela da pré-venda junto com a do PDV.

Ficam no caixa, porque a pré-venda não efetiva a venda: o botão Pagar no PDV, o usuário autorizador e o PIN. O código curto `000001` já vale na pré-venda.
