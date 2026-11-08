---
name: Numero curto do pedido
overview: O código do pedido é 000001C1-1. A sequência zera a cada dia do ciclo e o número depois do hífen diz qual dia é. A pesquisa acha o pedido sem os zeros e com ou sem hífen.
todos:
  - id: sequencia
    content: Calcular 000001C1-1 em diante, até oito dígitos, zerando a cada dia do mesmo ciclo
    status: completed
  - id: chamadas
    content: PDV e pré-venda deixam o número vazio; o PDV envia o ciclo aberto e o índice C1, C2
    status: completed
  - id: pesquisa
    content: Achar 000001C1-1 ao pesquisar 1C1-1, 000001C1-1 ou 1C1 no PDV e na pré-venda
    status: completed
  - id: doc-numero
    content: Atualizar docs/fluxos/03-pedidos.md com o código curto e o sufixo do ciclo
    status: completed
isProject: false
---

# Número curto do pedido

O formato separa o ciclo e o dia dentro dele. `000001C1-1` é o primeiro pedido do primeiro ciclo, no primeiro dia. Se esse caixa atravessa a meia-noite, a contagem recomeça e o pedido vira `000001C1-2`: o `-2` é o segundo dia do mesmo ciclo. O `C1` fica antes do hífen e não muda até o ciclo fechar. O primeiro ciclo aberto no dia, pela ordem de `CashRegister.OpenedAt`, é C1; o seguinte é C2. A pré-venda não tem ciclo nem dia de caixa: o código dela é só `000001` e recomeça a cada dia.

`000001C1-1` se repete. Cada ciclo que for o primeiro do seu dia recomeça nesse código, e outro caixa também tem o seu. A contagem só não repete o código dentro de um ciclo e de um dia desse ciclo. `Numero` não é a chave do pedido. A chave continua `Pedido.Id`, um `Guid`. Não há índice único em `Numero`.

Pedido pago pelo PDV hoje grava o ticket da venda no número. O ticket continua na venda e no campo de ticket. O número do pedido, pago ou pendente, passa a ser esse código.

## Como nasce

`Pedido.GerarNumero` deixa de montar `P` + data e hora. O quadro, ao gravar um pedido sem número, olha os já existentes da mesma loja, do mesmo ciclo e do mesmo dia desse ciclo. Ignora códigos antigos que não seguem o formato e usa o maior + 1. Até 999999 a parte numérica sai com seis dígitos. Depois disso segue com sete e, no máximo, oito. Passou de oito dígitos, a gravação recusa. O número gravado é `000001C1-1`. O dia é a diferença, em datas locais, entre a abertura do caixa e o momento do pedido, começando em 1. Sem ciclo, a pré-venda usa o maior do dia local e grava `000001`. A conta fica no domínio, chamada por [src/AcaiPos.Application/Services/PedidoLocalService.cs](src/AcaiPos.Application/Services/PedidoLocalService.cs) e [src/AcaiPos.Hub/Services/PedidoService.cs](src/AcaiPos.Hub/Services/PedidoService.cs).

No PDV, o pedido pendente e o pago enviam o ciclo aberto em `CashRegisterId`, o índice C1 ou C2, o dia do ciclo e deixam o número vazio. O índice é o da abertura, entre os ciclos abertos naquela data local. O dia continua crescendo enquanto o mesmo ciclo segue aberto. Isso não põe o pendente no esperado do caixa. Na pré-venda, o número, o índice e o dia saem vazios. Pedido que já chega com número, como o teste do hub, não é renumerado.

O código antigo já gravado permanece.

## Pesquisa

Em [src/AcaiPos.Desktop/ViewModels/PedidosViewModel.cs](src/AcaiPos.Desktop/ViewModels/PedidosViewModel.cs) e em [src/AcaiPos.PreVenda/PedidosPreVenda.cs](src/AcaiPos.PreVenda/PedidosPreVenda.cs), a busca por número ignora maiúsculas e zeros à esquerda. `1C1-1` e `000001C1-1` encontram `000001C1-1`. `1C1` encontra os dias desse pedido no ciclo, `000001C1-1` e `000001C1-2`. `1` e `000001` encontram também `000001C2-1` e o `000001` da pré-venda.

## Documento

Em [docs/fluxos/03-pedidos.md](docs/fluxos/03-pedidos.md), o número do pedido passa a ser `000001C1-1` quando nasce no caixa. O filtro de ciclo também alcança o pedido pendente criado naquele caixa.
