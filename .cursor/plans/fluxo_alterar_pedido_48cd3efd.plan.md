---
name: Fluxo alterar pedido
overview: A troca de itens ganha entrada e gravação próprias no PDV e na pré-venda. A inscrição não decide o destino. Sem hub ou com o pedido retido no caixa, a gravação fica local.
todos:
  - id: entrada-grade
    content: Botão Alterar na grade do PDV, ao lado de Pagar no PDV, usando a mesma abertura sem pagamento
    status: completed
  - id: modo-venda
    content: Faixa, Gravar alterações e Cancelar na venda do PDV, fora do overlay de pagamento
    status: completed
  - id: fechar-pagamento
    content: Fechar o pagamento de um pedido volta à grade e esvazia o carrinho
    status: completed
  - id: destinos
    content: Gravar no caixa sem hub, no hub e no pedido retido quando o hub está mudo, sem consultar a inscrição
    status: completed
  - id: prevenda
    content: Alterar na grade e no detalhe da pré-venda, com o carrinho e o POST de itens no hub
    status: completed
  - id: doc-fluxo
    content: Atualizar docs/fluxos/03-pedidos.md com o fluxo no PDV, na pré-venda e nos três destinos
    status: completed
isProject: false
---

# Fluxo próprio para alterar o pedido

Hoje **Pagar no PDV** abre o overlay de pagamento em [MainWindow.xaml](src/AcaiPos.Desktop/MainWindow.xaml). **Gravar alterações** está dentro desse overlay. Fechar o pagamento revela o carrinho, e a gravação some com o painel. **Alterar**, no detalhe, carrega o mesmo carrinho e também esconde o painel.

A troca passa a ser um modo do carrinho, no PDV e na pré-venda. A regra já gravada não muda: pago, finalizado, cancelado e o corte configurado continuam travando. A inscrição do terminal não entra nessa decisão.

## PDV

Na grade em linhas, a coluna de pagamento mostra **Alterar** quando `PodeAlterar` e **Pagar no PDV** quando o pedido ainda pode ser pago. Os dois cabem empilhados na coluna de 140 px, com altura 36, padding horizontal e alinhamento vertical no centro. O comando da linha chama o mesmo `AlterarPedidoAsync` que o detalhe já usa. O botão do detalhe permanece.

`AlterarPedidoAsync` continua carregando itens, cliente, desconto e acréscimo, sem abrir o pagamento. A venda mostra a faixa **Alterando o pedido {numero}**. No lugar de Pagar e Gravar, a tela da venda oferece:

- **Gravar alterações**, pelo `PedidosQuadro.SubstituirItensAsync` que já existe. O carrinho esvazia e a tela de pedidos volta com a lista nova.
- **Cancelar**, que esvazia o carrinho e volta aos pedidos sem gravar.

Cupom, CPF e **Gravar como Pedido** ficam fora desse modo. Catálogo, quantidade, preço e desconto do carrinho continuam os da venda.

**Pagar no PDV** segue abrindo a efetivação e marcando o mesmo pedido como pago. Fechar esse overlay, quando o carrinho veio de um pedido, esvazia o carrinho e volta aos pedidos. Se o carrinho do pedido mudou antes de **Gravar** a venda, a substituição continua ocorrendo antes da `Sale`. Recusa da regra impede a venda e mostra o aviso.

## Destinos do PDV

O endereço do hub decide, como na criação do pedido. `EnviarAsync` em [PedidosQuadro.cs](src/AcaiPos.Desktop/Sync/PedidosQuadro.cs) já escolhe o caminho. A tela não consulta a inscrição.

- Sem endereço de hub, inscrito ou não: a troca grava no SQLite do caixa.
- Com hub e o pedido ainda marcado `PendenteHub`: a troca grava nesse caixa, a marca permanece e o aviso diz que entra no hub quando ele voltar. O ciclo de 30 s publica o pedido com a lista nova.
- Com hub respondendo: `POST /api/pedidos/{id}/itens`. O corte usado é o que está gravado no hub.
- Com hub mudo e o pedido já publicado nele: a tela de alteração permanece, o carrinho fica e o aviso mostra a falha de rede. Avançar, cancelar e pagar esse pedido também esperam o hub. Não nasce uma segunda fila para uma lista que o hub ainda não viu.

## Pré-venda

O terminal de pedidos usa o carrinho que já existe, o mesmo que **Resgatar** usa para a cotação. Não tem SQLite de pedido e não efetiva venda.

Na grade em linhas, **Alterar** aparece na coluna de pagamento quando `Pedido.AceitaItens` permite. O detalhe ganha o mesmo botão. O corte vem de `GET /api/pedidos/ajuste`.

**Alterar** carrega itens, cliente, desconto e acréscimo no carrinho e volta à tela de venda, com a faixa **Alterando o pedido {numero}**. **FINALIZAR VENDA** sai desse modo. No lugar ficam **Gravar alterações** e **Cancelar**. Gravar envia `POST /api/pedidos/{id}/itens`. O carrinho esvazia e a tela de pedidos volta. Cancelar esvazia o carrinho e volta aos pedidos sem gravar. Hub mudo mantém o carrinho e mostra o aviso, como as outras gravações da pré-venda.

## Documento

[docs/fluxos/03-pedidos.md](docs/fluxos/03-pedidos.md) registra a entrada na grade, a faixa, **Gravar alterações**, **Cancelar**, os três destinos do PDV e o mesmo modo na pré-venda.
