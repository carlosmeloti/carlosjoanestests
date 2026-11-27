---
name: Pedido de acréscimo
overview: Pedido pago não recebe item novo. O acréscimo nasce como outro pedido, com o próprio pagamento e o próprio cupom, guardando o id do pedido original.
todos:
  - id: vinculo
    content: Guardar PedidoOrigemId no pedido, no caixa e no Hub
    status: pending
  - id: acrescentar
    content: No detalhe do pedido pago, abrir a venda já ligada ao pedido original
    status: pending
  - id: doc-acrescimo
    content: Registrar em docs/fluxos/03-pedidos.md que o acréscimo é outro pedido
    status: pending
isProject: false
---

# Acréscimo como segundo pedido

Um pedido pago não deve ter os itens reescritos, com ou sem NFC-e. A venda já entrou no caixa: estoque, ticket e o esperado do caixa estão fechados. A NFC-e, quando existe, é outro documento fechado. Os itens do `Pedido` já nascem imutáveis em [Pedido.cs](src/AcaiPos.Domain/Entities/Pedido.cs): `Criar` recebe a lista e não há operação para incluir linha depois.

O caminho é um segundo pedido. Ele leva só os itens novos, copia cliente, telefone, endereço e entrega ou retirada, e guarda o `Id` do pedido original. O número continua sendo os oito hex do próprio `Id`. O status nasce Recebido. O pagamento nasce Pendente, salvo quando o operador fecha o total na hora: aí nasce outra `Sale`, outro ticket e, se o seletor de cupom estiver ligado, outra NFC-e. O pedido original não muda.

Cancelar o cupom e emitir um só documento de novo fica fora. Isso é outro fluxo, para quando o cliente exige um único cupom e o cancelamento ainda é possível.

## Onde isso aparece

No detalhe de um pedido pago e não cancelado, no PDV, um botão Acrescentar abre a venda com o cliente, o telefone, o endereço e o tipo já preenchidos, e o carrinho vazio. Gravar pedido usa o painel que já existe. O novo pedido grava `PedidoOrigemId`.

Na grade, a linha do acréscimo mostra o número do pedido original. Os dois andam o status por conta própria. A pré-venda vê o vínculo porque ele mora no pedido, não na venda.

`PedidoOrigemId` entra no SQLite do caixa e no Hub, coluna nula, sem chave estrangeira. O `POST` do pedido leva o campo. Pedido que o Hub ainda não tem continua na fila local com esse id junto.

[docs/fluxos/03-pedidos.md](docs/fluxos/03-pedidos.md) passa a dizer que item de pedido pago não muda, e que o acréscimo é outro pedido ligado ao primeiro.
