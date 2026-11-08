# Fluxo 03 — Pedidos

| Campo | Valor |
| --- | --- |
| Id | `operacional.pedidos` |
| Nome | Pedido de entrega ou retirada no PDV e na pré-venda |
| Tipo | Operacional |
| Atores | Operador do caixa, atendente da pré-venda |
| Pré-condição | No PDV, `Configuracao.ModoDelivery` ligado. Na pré-venda, hub acessível. |
| Resultado de sucesso | O pedido existe no quadro do caixa ou do hub, com status de entrega e situação de pagamento independentes. |

Pedido não é `Sale` e não é `Orcamento`. A venda continua nascendo em `Sale.Create`, no SQLite do caixa. O orçamento continua sendo cotação no hub. Este fluxo vale sobre a parte de status e pagamento de [docs/integracoes/delivery-visao-geral.md](../integracoes/delivery-visao-geral.md). Adaptador de iFood, 99Food, Zé Delivery ou outra plataforma continua fora.

## Duas linhas

O pedido carrega duas linhas que não se consultam.

| Linha | Valores | Quem muda |
| --- | --- | --- |
| Entrega | Recebido, Aceito, Em preparo, Pronto, Saiu para entrega, Finalizado, Cancelado | Tela de pedidos do PDV e da pré-venda |
| Pagamento | Pago, Pendente, Estornado, com a forma ao lado | Pago só quando o PDV conclui a `Sale`. Pendente enquanto a venda não entrou no caixa. Estornado quando um pedido pago é cancelado |

Finalizado não consulta se a venda existe. A coluna mostra `PIX · Pago`, `Estornado` ou o texto de pendente quando o pedido está cancelado. Pedido pendente que não está cancelado mostra o botão Pagar no PDV no lugar desse texto. Pedido pendente não entra no esperado do caixa. Pedido pago entra no ciclo em que a venda foi gravada e não segura o fechamento.

`Saiu para entrega` só existe quando o tipo é entrega. Retirada vai de Pronto para Finalizado. No detalhe do PDV e da pré-venda, o status atual e os seguintes aparecem em botões na mesma linha. O atual abre pressionado. Confirmar só vale depois que outro botão, à frente, é pressionado. Cancelar pede motivo antes de Finalizado. Com venda concluída, o cancelamento reutiliza `Sale.Cancel` (permissão e PIN). Sem venda, só o pedido muda.

Canal: `Loja`, `PreVenda`, `IFood`, `Food99`, `ZeDelivery`, `Outra` (com nome livre). `SaleOrigin` da venda de balcão permanece `Pos`. `EnvioPendente` fica no pedido e nasce desligado. Ninguém chama API externa nesta etapa.

## Dois quadros

A API central não recebe pedido.

| Modo | Onde mora o quadro |
| --- | --- |
| PDV autônomo, `Configuracao.EnderecoHub` vazio | SQLite do caixa, tabelas criadas por `MigratePedidosAsync` |
| PDV com hub | `HubDbContext`. PDV e pré-venda leem e gravam ali. A venda continua só no SQLite do caixa |

O hub guarda a forma, Pago ou Pendente, o `SaleId` e o ticket, sem chave estrangeira para o banco do caixa. Enquanto a tela de pedidos está aberta, cada app relê a cada poucos segundos e ao voltar para a tela. Isso não entra no `SincronizadorFila` nem no ciclo de 30 s.

Duas telas podem mudar o mesmo pedido. O gravar envia a `UpdatedAt` que a tela leu. Se o quadro já tem uma mais nova, recusa e a tela recarrega a linha.

## PDV

**Gravar** na efetivação segue como hoje: exige pagamento que feche o total, conclui a venda e não cria pedido. O seletor de cupom fiscal não muda.

**Gravar como Pedido** aparece abaixo de Gravar só com o modo delivery ligado. O botão abre com o carrinho cheio e o desconto já liberado, sem forma lançada ou com as formas que fecham o total. Valor lançado que não fecha o total continua bloqueado. Antes de gravar, um painel pede entrega ou retirada, endereço quando for entrega, telefone e observação.

Sem forma, o pedido nasce Recebido e Pendente, sem `Sale`, sem ticket e sem forma. O número são os oito primeiros caracteres hexadecimais do `Pedido.Id`, como `A1B2C3D4`. O caixa aberto segue no filtro de ciclo e não entra no código. Não baixa estoque, não emite cupom e não entra no esperado do caixa. O carrinho esvazia e a navegação abre a tela de pedidos. Se o quadro recusar, o carrinho permanece.

Com o total fechado, a mesma sequência conclui a `Sale` e cria o pedido Recebido, já Pago, com `SaleId`, ticket e as formas. O número do pedido é o mesmo recorte do Id. O ticket permanece na venda e no campo de ticket. Estoque, ticket, NFC-e e o esperado do caixa seguem a venda concluída. O carrinho esvazia e a navegação abre a tela de pedidos nessa linha. Dali em diante o status anda sozinho.

Se a venda gravar e o quadro recusar o pedido, a venda permanece e a tela avisa que o pedido não entrou.

Pedido que nasceu na pré-venda chega Pendente, com a forma já preenchida quando o atendente informou. Na grade, a coluna de pagamento mostra **Pagar no PDV** enquanto o pedido está pendente e não cancelado. O botão abre a efetivação com essa forma sugerida. **Gravar** conclui a venda e marca o mesmo pedido como Pago. Não nasce outro pedido. A venda entra no caixa que está aberto nesse momento.

Cliente e vendedor entram como nome e id, sem chave estrangeira. O endereço fica no pedido.

## Pré-venda

**Gravar** continua criando `Orcamento`. **Gravar pedido** cria Recebido no hub e não mexe no orçamento. O número é o mesmo recorte de oito hex do Id. Nessa gravação, e depois no detalhe, o atendente pode informar a forma. Isso não cria `Sale`, não baixa estoque e não emite cupom. O quadro mostra a forma com Pendente.

A pré-venda tem a mesma tela de pedidos: pesquisa com o cursor ao entrar, setas na grade e nos blocos, trilha do pedido selecionado e o painel de filtros. O filtro de ciclo de caixa fica só no PDV. O detalhe abre no centro, com o status atual e os seguintes em botões na mesma linha. O atual abre pressionado. Confirmar só vale depois que outro botão, à frente, é pressionado. A pré-venda avança o status, inclusive até Finalizado, e cancela. Não efetiva venda. Quando o PDV grava a venda, a pré-venda passa a ver Pago, o ticket e as formas confirmadas.

## Tela

No PDV, o item Pedidos da operação só aparece com o modo delivery. Cinco cartões contam o dia corrente, independente do filtro da grade: novos (Recebido), preparando (Aceito e Em preparo), prontos, finalizados no dia e a soma dos pagos do dia. A grade lista o intervalo De/Até, inclusive Finalizado e Cancelado, vinte linhas por página. Os dois seletores abrem no dia atual. O painel de filtros avançados restringe período, horário, canal, status, entrega ou retirada e pagamento. No PDV, o ciclo de caixa também entra e alcança o pedido pendente criado naquele caixa. A pré-venda usa a mesma grade, a trilha e os blocos, sem o ciclo e sem o botão de pagar. A pesquisa de quatro a oito caracteres hexadecimais acha o começo do código novo, sem distinguir maiúsculas. `1C1-1` e `000001C1-1` ainda acham o código antigo do ciclo. `1C1` acha os dias desse ciclo. `1` acha a sequência 1 dos códigos antigos. O resumo do período usa o que a grade está filtrando: quantidade, ticket médio dos pagos e a parte que não está cancelada.
