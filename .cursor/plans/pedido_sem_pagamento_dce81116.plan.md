---
name: Pedido sem pagamento
overview: Gravar como Pedido deixa de exigir forma de pagamento. Sem forma, o pedido nasce Recebido e Pendente, sem venda. Com o total fechado, a venda e o pedido pago continuam como hoje.
todos:
  - id: liberar-botao
    content: Liberar Gravar como Pedido e a confirmação do painel sem forma lançada, mantendo o bloqueio quando o valor não fecha o total
    status: completed
  - id: gravar-pendente
    content: Sem forma, criar o pedido Recebido e Pendente sem venda; com o total fechado, manter a venda e o pedido pago
    status: completed
  - id: doc-fluxo
    content: Atualizar o parágrafo do PDV em docs/fluxos/03-pedidos.md com os dois caminhos
    status: completed
isProject: false
---

# Gravar pedido sem forma de pagamento

Sim. O domínio já aceita pedido Recebido e Pendente sem forma, sem `Sale` e sem ticket. A trava está só no PDV: `SaveAsOrderCommand` e `ConfirmarPedidoCommand` usam `CanSavePayment()`, que exige formas lançadas fechando o total, em [src/AcaiPos.Desktop/ViewModels/MainViewModel.cs](src/AcaiPos.Desktop/ViewModels/MainViewModel.cs).

## Quando o botão libera

Nova condição, no lugar de `CanSavePayment()` nesses dois comandos:

- carrinho com itens, desconto já liberado, sem NFC-e em andamento e sem pedido vindo de Abrir no PDV
- nenhuma forma lançada, ou as formas já fecham o total

Valor lançado que não fecha o total continua bloqueado. Completar o pagamento ou remover a forma antes de gravar o pedido. **Gravar** não muda: segue exigindo o total fechado e não cria pedido.

## O que cada caminho grava

O painel de entrega ou retirada continua igual: endereço obrigatório na entrega, telefone e observação. A legenda do painel acompanha o caminho.

- Total fechado: `CompleteSaleAsync` como hoje. A venda conclui e o pedido nasce Recebido e Pago, com `SaleId`, ticket e formas. Estoque, NFC-e e o esperado do caixa seguem a venda.
- Nenhuma forma: `PedidosQuadro.CriarAsync` com `Pagamento` Pendente, sem forma, sem `SaleId` e sem ticket. O número sai de `Pedido.GerarNumero`. Não baixa estoque, não emite cupom e não entra no caixa. O carrinho esvazia e a tela abre em Pedidos. Se o quadro recusar, o carrinho permanece.

## Documento

Em [docs/fluxos/03-pedidos.md](docs/fluxos/03-pedidos.md), o parágrafo do PDV deixa de dizer que Gravar como Pedido usa a mesma trava de pagamento. Passa a descrever os dois caminhos. O invariante segue o mesmo: a venda só nasce quando o pagamento fecha.
