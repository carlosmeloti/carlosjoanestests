# Robô de pedidos no WhatsApp

O robô é a conversa por texto dentro do WhatsApp. Ele não é um modelo de linguagem e não mora no PDV, na pré-venda nem no hub. O projeto é `AcaiPos.Api`. A Meta fala só com essa API. O pedido confirmado é o mesmo que o cardápio grava. O hub só o enxerga no ciclo de descida.

| Peça | Arquivo |
| --- | --- |
| Máquina de estados | `src/AcaiPos.Api/WhatsApp/WhatsAppRobo.cs` |
| Entrada da mensagem, sessão e envio | `src/AcaiPos.Api/WhatsApp/WhatsAppServico.cs` (`ReceberMensagemAsync`, `SessaoAsync`, `AvisarPedidoAsync`) |
| Chamada ao Graph | `src/AcaiPos.Api/WhatsApp/WhatsAppEnvio.cs` |
| Conferência da assinatura | `WhatsAppAssinatura` no mesmo arquivo |
| Webhook HTTP | `WhatsAppWebhookController` em `src/AcaiPos.Api/Controllers/WhatsAppController.cs`, rota `webhook/whatsapp` |
| Sessão, mensagem e número | `SessaoWhatsApp`, `MensagemWhatsApp`, `NumeroWhatsApp` em `src/AcaiPos.Api/WhatsApp/Modelos.cs` |
| Registro no processo | `src/AcaiPos.Api/Program.cs` registra `WhatsAppServico`, `IWhatsAppEnvio` e `ICobrancaPix`. `WhatsAppRobo` nasce com `new` dentro de `ReceberMensagemAsync` |

## Inteligência

Não há modelo. Cada mensagem é um passo de um menu numerado. O estado e o rascunho ficam em `SessoesWhatsApp`, um registro por loja e telefone (`WaId`). O rascunho é JSON. `menu` ou `0` zera a sessão e mostra o menu de novo.

O robô aceita só o corpo de texto (`messages[].text.body`). Áudio, imagem e figurinha recebem o pedido para escrever. Frase livre não vira item. O número escolhido tem de cair na lista que a API acabou de montar a partir do catálogo da loja.

Na confirmação, `WhatsAppRobo` chama `WhatsAppServico.RegistrarAsync` com `IdExterno` `bot-` mais um nonce. A resposta de texto dessa etapa volta vazia, porque o serviço já manda a mensagem do pedido. Se a forma for PIX agora, essa mensagem leva o QR. As outras formas, e o PIX no ato, recebem só o número e o total.

## Alternativas de modelo de conversa

O que está no código é o menu numerado em texto. Três outras formas cabem no mesmo contrato (`RegistrarAsync`) e não estão ligadas:

| Forma | O que mudaria | Situação |
| --- | --- | --- |
| Menu numerado em texto | Nada. É o robô atual | No ar no código |
| Página `/cardapio/{lojaId}` | O cliente monta a cesta no navegador. O robô só entrega o link com `?wa=` | Já é a outra porta, no mesmo projeto |
| Listas e botões da Cloud API | Trocar o texto por mensagens interativas da Meta. O estado continua na sessão | Não implementado |
| Modelo de linguagem | Interpretar frase, áudio ou foto e ainda assim chamar `RegistrarAsync` com produto do catálogo | Fora desta entrega. Não há chave, prompt nem cliente de modelo |

Um modelo de linguagem, se entrar depois, substitui `WhatsAppRobo.TratarAsync`. Não substitui o webhook, a gravação do pedido nem o envio pelo Graph.

## Comunicação

```mermaid
graph LR
    cliente[Cliente] --> meta[Cloud API]
    meta -->|"POST assinado"| webhook[Webhook]
    webhook --> robo[Robo]
    robo --> banco[MySQL]
    robo -->|"PIX agora"| pix[Cobranca PIX]
    webhook -->|"texto ou imagem"| envio[Graph API]
    envio --> meta
    hub[Hub] -->|"status"| webhook
    webhook -->|"aviso de status"| envio
```

O POST chega em `https://{api}/webhook/whatsapp`. O GET da mesma rota só devolve o `hub.challenge` quando `hub.mode` é `subscribe` e `hub.verify_token` confere com `WhatsApp:VerifyToken`.

No POST, a API confere `X-Hub-Signature-256` com `WhatsApp:AppSecret`. Sem a assinatura, responde 401 e não chama o robô. Com a assinatura, lê `entry[].changes[].value`. O `metadata.phone_number_id` tem de existir em `NumerosWhatsApp`. Número desconhecido é ignorado. `messages[].id` repetido também. O `from` vira o telefone da sessão, só com dígitos.

Cada resposta de texto sai em `POST https://graph.facebook.com/{versao}/{phoneNumberId}/messages`. A imagem do QR sobe antes em `/{phoneNumberId}/media` e a mensagem seguinte referencia o `id` dessa mídia, com o copia-e-cola na legenda. Se o upload falha, ou se `WhatsApp:Token` está vazio, a API manda só o texto. A resposta do Graph não é tratada. Fora da janela de 24 horas a Meta recusa a mensagem e o pedido local segue igual.

O aviso de status não passa pela máquina de estados. O hub faz `POST /api/whatsapp/pedidos/{id}/status` com o token do terminal. `AplicarStatusAsync` grava o espelho e, se houver `WaId`, manda o texto de aceito, em preparo, pronto, saiu para entrega, finalizado ou cancelado. Pronto na retirada, e saiu para entrega, disparam a cobrança de quem escolheu PIX no ato.

## Passos da conversa

| Estado | O que o cliente envia | Próximo estado |
| --- | --- | --- |
| `inicio` | `1`, `cardapio` ou `cardápio` | Permanece. Devolve o link `/cardapio/{lojaId}?wa={TokenLink}` |
| `inicio` | `2` ou `pedido` | `categoria` |
| `categoria` | Número da lista | `produto` |
| `produto` | Número da lista | `quantidade` |
| `quantidade` | Número maior que zero. Vírgula no formato brasileiro vale | `adicional` |
| `adicional` | Texto, ou `-`, `nao`, `não` | `mais`. O texto vai na observação do item, até 240 caracteres |
| `mais` | `1` volta à categoria. `2` segue | `categoria` ou `tipo` |
| `tipo` | `1` retirada. `2` entrega | `forma` ou `endereco` |
| `endereco` | Texto com pelo menos 5 caracteres | `forma` |
| `forma` | Número da forma habilitada da loja | `momento` se `CodigoTpag` for 17. Senão `nome` |
| `momento` | `1` PIX agora. `2` PIX no ato | `nome` |
| `nome` | Pelo menos 2 caracteres | `confirma`. Mostra itens, total, `1` confirma e `2` cancela |
| `confirma` | `1` grava. `2` descarta | `inicio` |

O preço de cada item é o `SalePrice` ativo na gravação, não o texto que o cliente viu se o cadastro mudou no meio. Entrega com crédito (`03`) ou débito (`04`) marca levar a maquineta dentro de `RegistrarAsync`, não no robô.

## Integrações externas

- **WhatsApp Cloud API da Meta.** Webhook de entrada e Graph de saída. Versão padrão `v21.0`.
- **MySQL da API central.** Catálogo, formas, sessão, mensagem recebida e pedido. O robô não lê o SQLite do caixa nem o do hub.
- **`ICobrancaPix`.** Só quando a forma escolhida é PIX e o momento é agora. A classe registrada hoje é `CobrancaPixLocal`, que não cobra num banco.
- **Hub, indireto.** O robô não chama o hub. O pedido fica em `PedidosCanal` até o ciclo de 30 segundos.

PDV e pré-venda não entram nessa conversa.

## Configuração

Na API, em ambiente. Não há seção `WhatsApp` no `appsettings.json` do repositório.

| Chave | Uso no robô |
| --- | --- |
| `WhatsApp:VerifyToken` | GET de verificação do webhook |
| `WhatsApp:AppSecret` | HMAC do POST |
| `WhatsApp:Token` | Bearer do Graph. Vazio faz o envio não sair |
| `WhatsApp:GraphVersao` | Opcional. Sem valor, `v21.0` |
| `WhatsApp:EnderecoPublico` | Base do link do cardápio. Sem valor, usa o host do request |
| `WhatsApp:PixSegredo` | Não é lido pelo robô. Serve ao webhook `POST /api/pix/webhook` |
| `Sync:ChaveAdmin` | Cabeçalho `X-Chave-Admin` de `POST /api/whatsapp/numeros` |

O vínculo do número é um registro, não uma chave:

```json
{ "phoneNumberId": "id da Meta", "lojaId": "id remoto da loja", "displayNumber": "opcional" }
```

`lojaId` é o da inscrição do terminal, a claim `store_id`. Sem esse registro o webhook assinado responde 200 e descarta a mensagem.

Na Meta, a URL de callback é `https://{api}/webhook/whatsapp`, o campo assinado é `messages`, e o token permanente do número é o `WhatsApp:Token`. O `phone_number_id` do painel é o que entra no vínculo.

Para a conversa listar alguma coisa, a loja precisa de categoria ativa, produto ativo e ao menos uma forma habilitada. Sem forma PIX de `CodigoTpag` 17 e `CalculaTroco` falso, a escolha PIX é recusada na gravação.
