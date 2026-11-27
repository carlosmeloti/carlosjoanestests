# WhatsApp

| Campo | Valor |
| --- | --- |
| Id | `integracao.whatsapp` |
| Status | Canal de pedido. Não é adaptador de marketplace. |
| Entrada | API central no Azure |
| Quadro | Hub da loja. PDV e pré-venda só falam com o hub. |

O cliente entra por duas portas. O robô conversa no WhatsApp. O cardápio é a página `/cardapio/{lojaId}` da API central, aberta por um link. As duas gravam o mesmo pedido. O robô está descrito em [whatsapp-robo.md](whatsapp-robo.md).

A lista de formas é a das `FormaPagamento` habilitadas da loja no MySQL. O cliente declara a forma pretendida. Só a forma com `CodigoTpag` 17 gera cobrança PIX. Crédito (`03`) e débito (`04`) numa entrega marcam `LevaMaquineta`. A venda continua nascendo no PDV.

PIX agora cobra na confirmação. PIX no ato cobra quando a retirada fica pronta ou a entrega sai. O pedido desce ao hub nos dois casos, antes do pagamento. A cobrança desta entrega é `ICobrancaPix`. A classe registrada, `CobrancaPixLocal`, gera o `txid` e o copia-e-cola e aceita o webhook próprio. Um provedor de banco substitui essa classe.

Credenciais ficam na configuração: `WhatsApp:VerifyToken`, `WhatsApp:AppSecret`, `WhatsApp:Token`, `WhatsApp:PixSegredo`. O número da loja é gravado em `POST /api/whatsapp/numeros` com `X-Chave-Admin`.
