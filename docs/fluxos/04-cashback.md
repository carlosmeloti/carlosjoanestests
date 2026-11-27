# Fluxo 04 — Cashback

| Campo | Valor |
| --- | --- |
| Id | `operacional.cashback` |
| Nome | Fidelização por cashback da própria loja |
| Tipo | Operacional |
| Atores | Operador do caixa, administrador e gerente no retaguarda |
| Pré-condição | Cliente identificado na venda. Rede disponível para resgatar. |
| Resultado de sucesso | A central concede crédito quando a venda concluída sobe no lote e só debita saldo de uma reserva confirmada. |

A carteira mora só na API central, por cliente e empresa, compartilhada entre as lojas. O caixa não guarda saldo. Hub, pré-venda, Contador e Softaway.Api ficam de fora. Pedido e orçamento não geram crédito. `CpfConsumidor` não identifica o participante: sem `ClienteId` não há crédito e não há cadastro automático.

## Concessão

O crédito nasce quando a venda `Completed` entra em `POST /api/lotes`. A chave `concessao:{vendaId}` é única: reenviar o mesmo id não gera segundo crédito. A base é `max(0, Subtotal - DiscountAmount - cashback da venda)`. Acréscimo não entra. O arredondamento é comercial, duas casas, `MidpointRounding.AwayFromZero`. Abaixo de R$ 0,01 não há crédito.

A regra vigente no momento da venda fica fotografada no crédito (percentual, base, liberação e vencimento). Trocar a regra encerra a anterior e não reescreve crédito já emitido. Crédito com liberação futura fica pendente e não resgata. Programa desligado para novas concessões. O saldo já disponível continua resgatável, salvo `BloquearResgate`.

Cliente ainda ausente na central, ou falha inesperada, grava pendência. O lote não é recusado. O worker e o próximo envio da mesma venda tentam de novo.

## Reserva e confirmação

Resgate é só online, antes de concluir a venda no caixa. Sem API, a venda segue sem cashback. `POST /api/cashback/resgates` devolve o valor pedido ou recusa: não passa do saldo, nem do percentual, nem com devedor em aberto. A reserva dura 2 horas. A chave enviada pelo caixa é única.

O programa define o tratamento, um por empresa. O operador não escolhe no caixa. No login, o PDV consulta se o programa está ativo. Sem programa ativo, ou sem resposta da API, saldo, previsão e os botões de cashback ficam fora da efetivação. Com o programa ativo, Configurações guarda a escolha de exibir ou omitir esses campos. A omissão não altera a carteira nem a concessão do lote.

- Compõe o total da nota. A forma fixa `…0005` usa `tPag` 19. O total da venda não cai. A reserva vai em `Payment.ExternalReference`.
- Abate como desconto. Não há linha de pagamento. `Sale.CashbackValor` sai do total e a NFC-e soma esse valor ao desconto rateado no `vDesc`, distinto do desconto digitado. `Sale.CashbackReservaId` guarda a reserva. `vNF`, imposto e comissão ficam sobre o total já abatido.

A venda guarda o modo da reserva. Mudar a configuração depois não reescreve nota nem crédito já emitidos.

Depois de gravar a venda, o caixa chama `POST /api/cashback/resgates/{id}/confirmar`. Se esse POST falhar, a reserva permanece: o lote confirma de novo pela mesma chave. Remover o cashback no caixa chama o cancelamento da reserva. Reserva abandonada ou vencida volta ao saldo no worker. O worker não sobe no ambiente `Testing`.

Lote que chega depois da reserva expirada não volta a venda. O que o saldo ainda cobre é debitado. A diferença vira devedor e `CashbackDivergencia`.

## Cancelamento e devedor

O único estorno é o cancelamento integral da venda, reenviado no mesmo id. O crédito ainda aberto daquela venda é estornado. O que o cliente já usou ou ainda tem reservado vira `Devedor`. O disponível não fica negativo. Com devedor, não há resgate novo. A próxima concessão quita o devedor antes de liberar saldo. O cancelamento no caixa não é desfeito.

Cancelar uma venda que usou cashback devolve o valor às parcelas originais, com o vencimento original. Parcela já vencida entra e expira no mesmo passo.

Devolução parcial não existe neste estágio. Quando existir, o estorno do crédito é `min(saldo do crédito, round(base devolvida × percentual gravado / 100, 2))`.

## Gestão

`fidelidade.consultar` (gerente e administrador) lê carteira, extrato e indicadores. `fidelidade.gerir` (administrador) grava programa, regra e ajuste. O ajuste exige motivo de pelo menos 10 caracteres. O documento do cliente sai mascarado, com os dois últimos dígitos. Indicadores do período: concedido, resgatado, expirado, aberto, clientes com carteira, clientes que resgataram, vendas que geraram, vendas que usaram e resgate sobre o concedido. Não há indicador de faturamento causado pelo cashback.
