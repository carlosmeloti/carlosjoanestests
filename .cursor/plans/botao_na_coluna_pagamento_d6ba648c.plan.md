---
name: Botao na coluna pagamento
overview: O botão de efetivar sai da última coluna e passa a ocupar a célula de pagamento dos pedidos pendentes, com o texto Pagar no PDV. As demais linhas mantêm o texto e a grade volta a alinhar.
todos:
  - id: mover-botao
    content: Colocar Pagar no PDV na coluna de pagamento e deixar a coluna do lápis só com o lápis
    status: completed
  - id: doc-botao
    content: Atualizar docs/fluxos/03-pedidos.md com o botão na coluna de pagamento
    status: completed
isProject: false
---

# Botão na coluna de pagamento

A ideia fecha. Cada linha da grade é um grid próprio. A última coluna está em `Auto` e só cresce quando o botão aparece, então as colunas do meio dessa linha andam para a esquerda. Com o botão dentro da coluna de pagamento, que já tem largura fixa, todas as linhas passam a medir igual.

## Grade

Em [src/AcaiPos.Desktop/Views/PedidosView.xaml](src/AcaiPos.Desktop/Views/PedidosView.xaml), a coluna do pagamento (hoje 140) mostra o botão quando `PodeAbrir` e o texto `PagamentoLinha` nos outros casos. O botão sai da coluna do lápis. Essa coluna volta a ter largura fixa, só com o lápis.

O rótulo do botão passa a ser **Pagar no PDV**, em fonte menor e altura 36, para caber na coluna sem cortar. Pedido pendente cancelado continua com o texto, sem botão. Pago e Estornado também ficam em texto, inclusive `PIX · Pago`.

Quando o botão aparece, a forma some da célula (`PIX · Pendente` vira só o botão). Ela continua no detalhe e segue sugerida ao abrir a efetivação. O comando continua o mesmo `AbrirCommand`.

Em [src/AcaiPos.Desktop/ViewModels/PedidosViewModel.cs](src/AcaiPos.Desktop/ViewModels/PedidosViewModel.cs), `Acao` deixa de existir. `PodeAbrir` permanece: pendente e não cancelado.

## Documento

Em [docs/fluxos/03-pedidos.md](docs/fluxos/03-pedidos.md), a menção a Abrir no PDV na grade passa a descrever o botão Pagar no PDV na coluna de pagamento.
