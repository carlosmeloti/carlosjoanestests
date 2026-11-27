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

`Saiu para entrega` só existe quando o tipo é entrega. Retirada vai de Pronto para Finalizado. No detalhe do PDV e da pré-venda, o status atual e os seguintes aparecem em botões na mesma linha. O atual abre pressionado. Confirmar só vale depois que outro botão, à frente, é pressionado. Cancelar pede motivo antes de Finalizado. Sem motivo, o detalhe mostra «É necessário informar o motivo do cancelamento». Com venda concluída, o cancelamento reutiliza `Sale.Cancel` (permissão e PIN). Sem venda, só o pedido muda.

Canal: `Loja`, `PreVenda`, `IFood`, `Food99`, `ZeDelivery`, `WhatsApp`, `Outra` (com nome livre). `SaleOrigin` da venda de balcão permanece `Pos`. `EnvioPendente` fica no pedido e nasce desligado. Ninguém chama API externa nesta etapa, salvo o canal WhatsApp, que entra pela API central e desce pelo hub. O detalhe está em [docs/integracoes/whatsapp.md](../integracoes/whatsapp.md).

Pedido de WhatsApp nasce Recebido e Pendente no hub, tenha o PIX caído ou não. A forma pretendida vem do cadastro da loja. Só PIX gera cobrança. Entrega com crédito (`CodigoTpag` 03) ou débito (04) marca levar a maquineta. O `txid` de um PIX já recebido no banco vai para `Payment.ExternalReference` quando o PDV grava a venda.

## Dois quadros

A API central não recebe pedido.

| Modo | Onde mora o quadro |
| --- | --- |
| PDV autônomo, `Configuracao.EnderecoHub` vazio | SQLite do caixa, tabelas criadas por `MigratePedidosAsync` |
| PDV com hub | `HubDbContext`. PDV e pré-venda leem e gravam ali. A venda continua só no SQLite do caixa |
| PDV com hub, hub mudo na gravação | SQLite do caixa, com `PendenteHub`. O ciclo de 30 s publica em `POST /api/pedidos`. Não entra em `SyncOperations` |

O hub guarda a forma, Pago ou Pendente, o `SaleId` e o ticket, sem chave estrangeira para o banco do caixa. Enquanto a tela de pedidos está aberta, cada app relê a cada poucos segundos e ao voltar para a tela. Essa releitura não entra no `SincronizadorFila`.

Com o endereço do hub preenchido e o hub mudo na gravação, o pedido fica no SQLite do caixa com `PendenteHub`. A tela de pedidos mostra essa linha junto com o que o hub devolver, e sozinha quando o hub não responde. Avançar, informar a forma, cancelar e pagar, enquanto a marca existir, alteram essa linha. O `POST` seguinte manda o estado atual, com `SaleId` e Pago se a venda já ocorreu. Pedido que já subiu e falha numa alteração seguinte não entra nessa marca.

`CicloSincronizacao`, depois da fila central, chama `PedidosQuadro.PublicarPendentesAsync` no mesmo intervalo de 30 segundos. O passo usa o endereço do hub e não exige a inscrição da API central. Sucesso tira a marca. Falha de rede mantém. Recusa de regra mantém, guarda a mensagem em `ErroHub` e não apaga o pedido. O mesmo `Id` no hub, com o mesmo estado, devolve a linha existente. Estado diferente recusa e o caixa mantém a pendência. `EnvioPendente` continua desligado.

Duas telas podem mudar o mesmo pedido. O gravar envia a `UpdatedAt` que a tela leu. Se o quadro já tem uma mais nova, recusa e a tela recarrega a linha.

## PDV

**Gravar** na efetivação segue como hoje: exige pagamento que feche o total, conclui a venda e não cria pedido. O seletor de cupom fiscal não muda.

**Gravar como Pedido** aparece abaixo de Gravar só com o modo delivery ligado. O botão abre com o carrinho cheio e o desconto já liberado, sem forma lançada ou com as formas que fecham o total. Valor lançado que não fecha o total continua bloqueado. Antes de gravar, um painel pede entrega ou retirada, endereço, telefone e observação. Sem forma lançada, o painel fica mais largo e mostra à direita a seção **Pagamento na Entrega**, com as formas habilitadas da loja. A escolha é obrigatória e não lança valor na venda. Com o total já fechado, essa seção fica oculta e o painel permanece na largura de antes. Com cliente escolhido, o telefone sai do cadastro e o seletor abre num endereço do cadastro. Um único endereço entra mesmo sem a marca de entrega, e o tipo dele fica selecionado no combobox. Com vários, entra o marcado para entrega quando também existe Casa. Sem Casa, entra Trabalho. Sem marca de entrega, entra Casa e, na falta dela, Trabalho. Trocar o item troca o texto. O operador ainda pode editar os dois antes de confirmar. Sem cliente, o painel pede nome e telefone, os dois obrigatórios, e os demais campos nascem vazios. O endereço só é obrigatório na entrega. Sem um endereço que caiba nessa ordem, o seletor fica vazio e o endereço continua digitado.

Sem forma lançada na efetivação, o pedido nasce Recebido e Pendente, sem `Sale` e sem ticket, e guarda a forma escolhida em **Pagamento na Entrega**. O número são os cinco primeiros caracteres hexadecimais do `Pedido.Id`, como `A1B2C`. Pedido já gravado com oito caracteres permanece assim. O caixa aberto segue no filtro de ciclo e não entra no código. Não baixa estoque, não emite cupom e não entra no esperado do caixa. O carrinho esvazia e a navegação abre a tela de pedidos com o pedido gravado selecionado na grade. Se o quadro recusar por regra, o painel permanece aberto com o aviso e o carrinho fica. Se o hub não responder, o pedido fica neste caixa e o aviso diz que entra no hub quando ele voltar.

Com o total fechado, a mesma sequência conclui a `Sale` e cria o pedido Recebido, já Pago, com `SaleId`, ticket e as formas. O número do pedido é o mesmo recorte do Id. O ticket permanece na venda e no campo de ticket. Estoque, ticket, NFC-e e o esperado do caixa seguem a venda concluída. O carrinho esvazia e a navegação abre a tela de pedidos com esse pedido selecionado na grade. Dali em diante o status anda sozinho.

A opção **Imprimir guia de entrega**, em Configurações na área Pedidos, vale só para entrega. A guia sai na mesma bobina, com letra maior que a do ticket, e traz o número, o cliente, a forma, **PAGO** ou **PAGAMENTO NA ENTREGA**, e o endereço gravado sob o título Endereço de Entrega. No pedido pendente, a forma é a escolhida na seção **Pagamento na Entrega** e a linha **PAGAMENTO NA ENTREGA** permanece. Na venda com NFC-e, ela sai depois do cupom. Na venda paga sem NFC-e, o ticket não fiscal sai primeiro e a guia em seguida. No pedido ainda não pago, o mesmo ticket não fiscal é montado com os itens do pedido e sai antes da guia. Retirada não imprime. Falha de impressora não desfaz o pedido nem a venda.

Se a venda gravar e o quadro recusar o pedido por regra, a venda permanece e a tela avisa que o pedido não entrou. Se a falha for de rede, o pedido fica no caixa com pendência e o aviso da venda concluída não esconde isso.

Pedido que nasceu na pré-venda chega Pendente, com a forma já preenchida quando o atendente informou. Na grade, a coluna de pagamento mostra **Pagar no PDV** enquanto o pedido está pendente e não cancelado. O botão abre a efetivação com essa forma sugerida. **Gravar** conclui a venda e marca o mesmo pedido como Pago. Não nasce outro pedido. A venda entra no caixa que está aberto nesse momento. Fechar essa efetivação, quando o carrinho veio de um pedido, esvazia o carrinho e volta à grade.

Enquanto o pedido está aberto, a grade e o detalhe do PDV podem trocar os itens. Aberto é pagamento pendente, fora de Finalizado e fora de Cancelado. A configuração **Não permitir alteração a partir de** aceita vazio, Aceito, Em preparo, Pronto ou Saiu para entrega. Vazio não trava por status. O status escolhido e os seguintes travam. Pago, Finalizado e Cancelado travam sempre. O PDV grava a opção e, com o endereço do hub preenchido, envia a mesma opção ao hub. O hub aplica esse corte em qualquer caixa. A inscrição do terminal não entra nessa decisão.

Na grade em linhas, a coluna de pagamento mostra **Alterar** quando a troca é permitida e **Pagar no PDV** quando o pedido ainda pode ser pago. O detalhe mostra **Alterar Itens** quando o status configurado permite a troca. Os dois abrem a venda com os itens, o cliente, o desconto e o acréscimo, sem abrir o pagamento. A venda mostra a faixa **Alterando o pedido {numero}**. No lugar de Pagar e Gravar ficam **Gravar alterações** e **Cancelar**, fora do overlay de pagamento. Cupom, CPF e **Gravar como Pedido** ficam fora desse modo. Catálogo, quantidade, preço e desconto do carrinho continuam os da venda.

**Gravar alterações** abre de novo o painel de gravar como pedido, com entrega ou retirada, endereço, telefone e observação do pedido. A seção **Pagamento na Entrega** aparece quando o pedido não está pago, com a forma atual selecionada. Confirmar grava os itens e o endereço em `POST /api/pedidos/{id}/itens`. No pedido pendente, a forma segue em `POST /api/pedidos/{id}/forma`. **Voltar** fecha o painel e mantém o carrinho. **Cancelar** esvazia o carrinho e volta à grade sem gravar. O endereço do hub decide o destino, como na criação. Sem endereço, inscrito ou não, a troca grava no SQLite do caixa. Com hub e o pedido ainda marcado `PendenteHub`, a troca grava nesse caixa, a marca permanece e o aviso diz que entra no hub quando ele voltar. O ciclo de 30 s publica o pedido com a lista nova. Com o hub respondendo, a troca vai em `POST /api/pedidos/{id}/itens` e o corte usado é o que está gravado no hub. Com o hub mudo e o pedido já publicado nele, a tela de alteração permanece, o carrinho fica e o aviso mostra a falha de rede. Avançar, cancelar e pagar esse pedido também esperam o hub. Não nasce uma segunda fila para uma lista que o hub ainda não viu.

**Pagar no PDV** abre a efetivação também quando o pedido já está Finalizado e o pagamento ainda está Pendente. **Gravar** conclui a venda e marca esse pedido como Pago. A lista de itens só é regravada se o carrinho mudou antes de gravar. Pedido finalizado recusa essa troca: a venda não começa e a tela mostra o aviso. Com o carrinho igual ao pedido, a venda segue e o pedido não é reescrito.

A pré-venda usa o mesmo modo no carrinho que já existe. Não tem SQLite de pedido e não efetiva venda. Na grade em linhas, **Alterar** aparece na coluna de pagamento quando a troca é permitida. O detalhe mostra **Alterar Itens** quando o status configurado permite a troca. O corte vem de `GET /api/pedidos/ajuste`. **Alterar** carrega itens, cliente, desconto e acréscimo e volta à tela de venda, com a faixa **Alterando o pedido {numero}**. **FINALIZAR VENDA** sai desse modo. No lugar ficam **Gravar alterações** e **Cancelar**. Gravar envia `POST /api/pedidos/{id}/itens`. O carrinho esvazia e a tela de pedidos volta com esse pedido selecionado na grade. Cancelar esvazia o carrinho e volta aos pedidos sem gravar. Hub mudo mantém o carrinho e mostra o aviso.

Cliente e vendedor entram como nome e id, sem chave estrangeira. O pedido guarda o texto do telefone e do endereço, sem a chave do endereço. O cadastro do cliente tem vários endereços. O pedido usa um único endereço mesmo sem a marca de entrega. Com vários, usa o marcado para entrega quando existe Casa; sem Casa, usa Trabalho; sem a marca, usa Casa e depois Trabalho.

## Pré-venda

**Gravar** continua criando `Orcamento`. **Gravar pedido** cria Recebido no hub, abre a grade com esse pedido selecionado e não mexe no orçamento. Sem cliente escolhido, o painel exige nome e telefone. O endereço só é obrigatório na entrega. O número é o mesmo recorte de cinco hex do Id. Pedido já gravado com oito caracteres permanece assim. Nessa gravação, e depois no detalhe, o atendente pode informar a forma. Isso não cria `Sale`, não baixa estoque e não emite cupom. O quadro mostra a forma com Pendente.

A pré-venda tem a mesma tela de pedidos: pesquisa com o cursor ao entrar, setas na grade e nos blocos, trilha do pedido selecionado e o painel de filtros. O filtro de ciclo de caixa fica só no PDV. O detalhe abre no centro, com o status atual e os seguintes em botões na mesma linha. O atual abre pressionado. Confirmar só vale depois que outro botão, à frente, é pressionado. A pré-venda avança o status, inclusive até Finalizado, e cancela. Não efetiva venda. Quando o PDV grava a venda, a pré-venda passa a ver Pago, o ticket e as formas confirmadas.

## Tela

No PDV, o item Pedidos da operação só aparece com o modo delivery. Cinco cartões contam o dia corrente, independente do filtro da grade: novos (Recebido), preparando (Aceito e Em preparo), prontos, finalizados no dia e a soma dos pagos do dia. A grade lista o intervalo De/Até, inclusive Finalizado e Cancelado, vinte linhas por página. A opção **Atualizar a grade automaticamente**, em Configurações na área Pedidos, nasce ligada. Ligada, a grade recarrega sozinha a cada quatro segundos. Desligada, a recarga fica no botão Atualizar e na abertura da tela. No modo de linhas, ela tem cabeçalho: Pedido, Canal, Cliente, Status, Pagamento, Entrega e Total. Entre Pagamento e Entrega, **Reimprimir o pedido** manda de novo o documento daquela linha. Pedido pago com NFC-e reimprime o cupom. Pedido ainda não pago, ou pago sem NFC-e, imprime o ticket não fiscal. Se a linha é entrega, a guia sai em seguida. Com cliente cadastrado, a reimpressão e a guia impressa ao gravar o pagamento de um pedido já existente leem o nome e o endereço atuais do cadastro, pela mesma escolha de endereço usada ao gravar o pedido. O cupom de NFC-e permanece o documento da venda. Sem cliente no cadastro, a impressão usa o texto gravado no pedido. A coluna Entrega, enquanto o pedido não está Finalizado, mostra o tipo e o tempo desde a gravação. Finalizado grava `FinalizadoEm` e a coluna passa a mostrar o tempo entre `CriadoEm` e esse instante. Cancelado não grava `FinalizadoEm`. Os dois seletores abrem no dia atual. O painel de filtros avançados restringe período, horário, canal, status, entrega ou retirada e pagamento. No PDV, o ciclo de caixa também entra e alcança o pedido pendente criado naquele caixa. A pré-venda usa a mesma grade, a trilha e os blocos, sem o ciclo e sem o botão de pagar. Na coluna de pagamento, **Alterar** abre o modo de troca de itens descrito acima. A pesquisa de quatro ou cinco caracteres hexadecimais acha o começo do código novo, sem distinguir maiúsculas. O código antigo de oito caracteres continua sendo achado por um recorte de quatro a oito. `1C1-1` e `000001C1-1` ainda acham o código antigo do ciclo. `1C1` acha os dias desse ciclo. `1` acha a sequência 1 dos códigos antigos. O resumo do período usa o que a grade está filtrando: quantidade, ticket médio dos pagos e a parte que não está cancelada.
