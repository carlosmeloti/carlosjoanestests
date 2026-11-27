---
name: Pedidos WhatsApp
overview: A API central confirma o pedido e o hub desce na hora. O cliente escolhe uma forma do cadastro da loja no MySQL; só PIX gera cobrança. Cartão na entrega avisa a loja para mandar a maquineta.
todos:
  - id: canal-docs
    content: Adicionar CanalPedido.WhatsApp e atualizar 03-pedidos, a regra acai-pos e um doc curto docs/integracoes/whatsapp.md, com forma pretendida e PIX agora ou no ato
    status: completed
  - id: caixa-entrada
    content: Na AcaiPos.Api, persistir mensagem e pedido WhatsApp no MySQL, com preço do catálogo, idempotência e consulta da loja pelo token do hub
    status: completed
  - id: pix
    content: Cobrança PIX só quando a forma escolhida for PIX, na confirmação ou no ato, com webhook que marca a cobrança sem segurar o pedido e txid na venda quando o PIX tiver caído
    status: completed
  - id: cardapio
    content: Página pública /cardapio/{lojaId} com produtos, adicional, entrega ou retirada, e a lista de formas habilitadas da loja vinda do MySQL
    status: completed
  - id: robo
    content: Webhook da Cloud API, vínculo phone_number_id→loja, conversa que oferece as formas da loja e envia o QR só quando a forma for PIX agora
    status: completed
  - id: descida
    content: O hub puxa todo pedido confirmado e a atualização do PIX, e devolve status; a API central envia o WhatsApp
    status: completed
  - id: grade
    content: Filtro WhatsApp no PDV e na pré-venda, contagem de Recebido, a forma pretendida na coluna e o aviso de levar maquineta na entrega com cartão
    status: completed
isProject: false
---

# Pedidos pelo WhatsApp

A API central no Azure é a porta de entrada e de distribuição. O WhatsApp não fala com o PDV nem com a pré-venda. Esses dois aplicativos continuam falando só com o hub.

Confirmar o pedido e pagar são momentos diferentes. Cardápio e robô gravam o pedido na API central e o hub desce essa linha no ciclo seguinte, tenha o PIX caído ou não.

O cliente vê as formas habilitadas da loja, lidas do MySQL pela API central. Ele escolhe a forma pretendida. Só PIX gera cobrança e QR. Dinheiro, crédito, débito e as demais ficam registradas no pedido para a loja se preparar. O pagamento delas acontece no caixa, na entrega ou na retirada, com as formas que o PDV já tem.

Quando a forma é PIX, o cliente escolhe a hora:

- PIX agora. A cobrança e o QR saem na confirmação.
- PIX no ato. O QR sai quando a retirada está pronta ou quando a entrega sai.

Entrega com crédito ou débito (`CodigoTpag` 03 ou 04) marca o pedido para levar a maquineta com o entregador. Retirada com cartão não marca, porque a maquineta está na loja.

A `Sale` só nasce quando o PDV grava. A forma pretendida já vem preenchida e o pagamento segue Pendente até esse Gravar. PIX recebido no banco continua Pendente até lá. A forma PIX é sem troco, então esse valor fica fora do dinheiro esperado do caixa.

O quadro operacional continua no `HubDbContext`. Este canal exige hub. A frase de [docs/fluxos/03-pedidos.md](docs/fluxos/03-pedidos.md) ("a API central não recebe pedido") passa a dizer: a API central guarda o pedido de WhatsApp e a cobrança PIX; o quadro e a venda continuam na loja. O mesmo texto entra em [.cursor/rules/acai-pos.mdc](.cursor/rules/acai-pos.mdc). Adaptador de iFood, 99Food e Zé Delivery continua fora.

## O que muda em relação ao documento de `docs/ext`

O item 13 desse documento é o fluxo que vale. O restante descreve outro produto e fica de fora: aplicativo MAUI novo, SignalR no desktop, estados extras de conferência, parser de texto livre e fila no Service Bus.

O que entra:

- Webhook da Meta e resposta ao cliente só na API central. O webhook do PIX também fica só nela.
- Pedido persistido no MySQL, com id global. A loja adota esse id.
- O hub ([src/AcaiPos.Hub/Services/DescidaNuvem.cs](src/AcaiPos.Hub/Services/DescidaNuvem.cs)) sincroniza, no ciclo de 30 s que já desce o catálogo.
- PDV e pré-venda só falam com o hub.
- Status alterado no hub sobe para a API central, e só ela chama a Meta.

O que não entra:

- SignalR. A descida de 30 s é a notificação desta entrega.
- Tela nova de conferência e estados "aguardando conferência" ou "aguardando confirmação do cliente".
- Interpretação de frase livre, áudio, imagem de pedido e IA.
- Cadastro provisório de `Cliente`. Telefone já cadastrado desce com o id e o nome. Senão, nome e telefone ficam no pedido, sem chave estrangeira.
- Service Bus e um segundo id local.
- Estorno automático do PIX. Cancelar um pedido já pago no banco não devolve o valor por esta entrega.
- Segurar o pedido na central até o PIX cair.

## Caminho

```mermaid
flowchart LR
    cliente[Cliente]
    meta[WhatsAppCloudApi]
    central[ApiCentralAzure]
    pix[ProvedorPix]
    mysql[(MySqlRemoto)]
    hub[HubApiLocal]
    sqlite[(SqliteDoHub)]
    apps[PdvEPreVenda]
    cliente --> meta
    meta --> central
    central --> mysql
    central --> pix
    pix -->|webhook quando pagar| central
    hub -->|desce pedido e PIX, sobe status| central
    hub --> sqlite
    apps --> hub
    central -->|resposta| meta
```

O id nasce na API central. `Pedido.Criar` já aceita esse id, e o número de oito hex sai de `Pedido.NumeroDe`. Mensagem ou confirmação repetida não abre outra linha.

Cada pedido traz `CanalPedido.WhatsApp` (valor novo, sem deslocar `Outra = 99`), telefone, nome, entrega ou retirada, endereço quando for entrega, a forma pretendida e itens do catálogo central. O preço é o `SalePrice` ativo na gravação. Adicional de açaí vai na observação do item, até 240 caracteres. Se a forma for PIX, o pedido guarda se a cobrança é agora ou no ato. Entrega com cartão grava `LevaMaquineta`.

A linha permanece no MySQL, com a cobrança quando ela existir, a marca do que o hub já acusou e o último status espelhado. O hub grava com `PedidoService.GravarAsync` assim que o pedido está confirmado. Id já existente conta como acusado. Uma descida seguinte atualiza `ReferenciaPix` e o estado da cobrança no mesmo pedido.

## Formas e PIX

A lista do comprador sai das `FormaPagamento` habilitadas da loja no MySQL, pela API central. Cardápio e robô usam essa leitura. Não usam o SQLite do caixa nem o do hub. A resposta pública traz id, descrição e ordem, e diz se a forma é PIX (`CodigoTpag` 17) ou cartão (03 crédito, 04 débito). O código fiscal não aparece para o cliente.

A forma escolhida desce no pedido com `FormaPagamentoId` e `FormaPagamentoDescricao`, que o quadro já sabe mostrar. O pagamento permanece Pendente. Escolher crédito, débito ou dinheiro não abre cobrança e não pede QR.

`LevaMaquineta` nasce verdadeiro só quando o tipo é entrega e a forma é cartão. O campo vai em [Pedido](src/AcaiPos.Domain/Entities/Pedido.cs), em `PedidoRemoto`, no esquema do hub e no `Migrate*` do caixa. Grade e detalhe, no PDV e na pré-venda, mostram levar a maquineta.

A cobrança automática existe só para a forma PIX. Sem uma forma PIX habilitada e sem troco, a escolha PIX é recusada. As outras formas da loja continuam na lista.

A porta `ICobrancaPix` na API central cria a cobrança e traduz o webhook do provedor. Credencial da loja (client id, segredo e chave) fica em configuração, fora do código. Trocar de provedor troca essa classe. O contrato segue a cobrança imediata do Bacen: `txid`, payload copia-e-cola e status concluído.

Dois momentos:

- Agora. A cobrança nasce com o pedido. O cliente recebe o QR e o copia-e-cola na hora. O prazo é de 30 minutos. O pedido já desceu.
- No ato. Não há cobrança na confirmação. Ela nasce quando o hub sobe Pronto, no caso de retirada, ou Saiu para entrega. A API central manda o QR nessa hora, também com 30 minutos. Entrega e retirada usam o mesmo instrumento. O que muda é o status que dispara o QR.

Estados da cobrança, só na central: sem cobrança, Aguardando, Recebido, Expirado. Webhook repetido não cria outro pedido nem outra cobrança. Valor divergente do total não marca Recebido. Expirar não tira o pedido do quadro e não cancela a entrega. A página e o robô geram outra cobrança no mesmo pedido, com outro `txid`. O número não muda.

O QR é a imagem gerada na API a partir do payload, mais o copia-e-cola. No cardápio, a página do pedido mostra os dois quando a cobrança existe e consulta o status. No WhatsApp, a conversa manda a imagem e o texto. A página só abre com o token emitido na gravação.

Quando o banco confirma, a central avisa o cliente e o hub atualiza a linha que já está no quadro. Ela continua Recebido, ou no status em que o operador deixou, com pagamento Pendente, forma PIX e o `txid` em `ReferenciaPix` de [Pedido](src/AcaiPos.Domain/Entities/Pedido.cs). O campo viaja em `PedidoRemoto`, no esquema do hub e no `Migrate*` do caixa. A coluna mostra que o PIX já caiu e mantém o botão Pagar no PDV.

No Gravar de um PIX já recebido, `Sale.AddPayment` passa a aceitar a referência externa e grava o `txid` em `Payment.ExternalReference`. Se o cliente pagou no ato por uma forma que o caixa já tem, o Gravar segue o fluxo atual do PDV, sem `txid`.

## Cardápio e robô

Os dois chamam a mesma gravação na API central. Os dois perguntam entrega ou retirada e mostram as formas da loja. A hora do PIX só aparece quando a forma escolhida é PIX.

Página em `/cardapio/{lojaId}`. Lista categoria, nome e preço dos produtos ativos. Não mostra custo, estoque nem dado fiscal. O cliente monta a cesta, escreve o adicional, escolhe retirada ou entrega, escolhe a forma, informa nome e telefone e confirma. PIX agora abre o QR em seguida. PIX no ato, e qualquer outra forma, mostram o número do pedido. No PIX no ato, a página avisa que o QR chega quando o pedido estiver a caminho ou pronto para retirar.

O robô é a Cloud API oficial. Credenciais em configuração (`VerifyToken`, `AppSecret`, token do número). Tabela nova liga `phone_number_id` à loja, gravada com `X-Chave-Admin`. Webhook com verificação GET e POST assinado por `X-Hub-Signature-256`. A conversa oferece o link do cardápio ou o pedido no chat: categoria, produto, quantidade, adicional, mais itens, retirada ou entrega, forma da loja, hora do PIX quando for o caso, endereço, nome, confirmação.

O link aberto pelo robô leva um token curto com o telefone de quem chamou. Sem janela de 24 h a Meta não deixa a API chamar o cliente primeiro. Nesse caso o QR fica na página.

## Volta do status

No mesmo ciclo de 30 s, o hub envia status de pedidos WhatsApp mais novos do que o espelho central. A API central manda a mensagem de sessão: aceito, em preparo, pronto, saiu para entrega, finalizado, cancelado. Fora da janela de 24 h a mensagem não sai; o pedido local não depende disso.

Pronto, na retirada, e Saiu para entrega disparam a cobrança de quem escolheu PIX no ato, se ainda não houver cobrança Recebida. O aviso de PIX recebido sai na hora do webhook. PDV e pré-venda não chamam a Meta nem o provedor do PIX.

## O que o operador vê

`WhatsApp` entra no filtro de canal do PDV e da pré-venda (`PedidosViewModel`, `PedidosPreVenda`, `PedidoTexto.Canal`). Com o modo delivery ligado, o item Pedidos do menu mostra a contagem de Recebido do dia. A grade, os cartões e o Pagar no PDV permanecem. A coluna mostra a forma pretendida. No PIX, distingue aguardando, no ato e já recebido no banco. Entrega com cartão mostra levar a maquineta.

## Fora desta entrega

- Cobrança automática de dinheiro, cartão ou outra forma que não seja PIX. Essas formas entram só como intenção.
- Estorno do PIX pela API.
- Catálogo no Commerce Manager da Meta.
- Complemento estruturado, parser de texto livre, áudio e imagem de pedido.
- SignalR e fila externa.
- Adaptador de marketplace.
- Pedido de WhatsApp no PDV sem hub.

## Em paralelo, fora do código

A Meta pede conta Business, número e app aprovados. O PIX pede a conta do provedor, a chave e o webhook público apontando para a API no Azure. O código se prova com um `ICobrancaPix` falso, payload assinado e o cardápio antes disso.
