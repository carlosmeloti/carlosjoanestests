# Fluxo 05 — Entrada de NFe

| Campo | Valor |
| --- | --- |
| Id | `operacional.entrada-nfe` |
| Nome | Recebimento de XML da NFe modelo 55 |
| Tipo | Operacional |
| Atores | Administrador e gerente no Management |
| Pré-condição | Sessão de pessoa com `catalogo.gerir`. A loja da sessão tem CNPJ gravado pelo Contador. |
| Resultado de sucesso | A nota entra uma vez, o saldo daquela loja sobe e o caixa recebe produto e saldo na próxima descida do catálogo. |

A tela fica no Management. A API central lê o XML, casa o item e grava. O PDV não importa nota e não põe essa entrada na fila de saída. Cancelar o documento na SEFAZ não faz parte deste fluxo.

## Leitura

`POST /api/entradas-nfe/previa` recebe o XML. A chave são os 44 dígitos de `infNFe/@Id`. O número é `nNF`, o total é `total/ICMSTot/vNF`. Modelo diferente de 55 é recusado. `SEM GTIN` não vira código de barras.

O destinatário tem de ser o CNPJ da loja da sessão, a coluna sombra de `Stores`. Sem esse CNPJ, a prévia recusa. CNPJ diferente devolve a nota com situação de destinatário não permitido e não confirma.

O botão Ver abre o bloco `emit` inteiro: nome, fantasia, documento, inscrições, CNAE, CRT e o endereço. O chip diz fornecedor cadastrado quando o CNPJ já existe na empresa, e fornecedor novo quando a confirmação ainda vai criá-lo. Essa tela não grava.

O item casa, nesta ordem, com o cadastro da empresa: código de barras numérico, depois o `cProd` já vinculado àquele fornecedor. O segundo item com o mesmo `cProd` fica repetido e a tela não abre a edição. `SEM GTIN` continua sem código nesta leitura. A geração, quando pedida, acontece só na confirmação.

## Recebimento

`POST /api/entradas-nfe` grava numa transação. Fornecedor nasce pelo CNPJ do emitente, ou é reaproveitado. Item sem produto cria o cadastro com NCM, CEST e origem informados na página do item, CFOP `5102`, CSOSN `102` e CST de PIS/COFINS `49`. O preço de venda é o digitado. O custo desta loja recebe `vUnCom` quando a página deixa a opção marcada. Produto que já existe não tem nome, NCM nem fisco reescritos. O preço de venda desta loja só muda se a página marcar a opção.

O preço de venda sugerido, quando o markup da empresa está ativo, é `vUnCom` multiplicado pelo fator, com duas casas. O campo continua editável. Markup ausente, desativado ou custo zero não interrompe a nota: o preço fica manual.

A tela pode pedir EAN interno para item sem GTIN que cria produto. O tipo é o padrão da loja, gravado em Parâmetros: EAN-13 com prefixo `20` ou EAN-8 com prefixo `2`, mais o dígito verificador. O contador é da empresa. Produto que já existe não ganha código e não perde o que tem. Item com GTIN, ou com código digitado na página, fica com esse código. A prévia não reserva número. Cancelar o recebimento não devolve o número à faixa.

A quantidade soma em `SaldosLoja` da loja da sessão. O `UpdatedAt` faz o produto voltar no `GET /api/catalogo?desde=`. O caixa aplica o saldo recebido e ainda soma os deltas locais não aceitos. Não nasce `StockMovement` de terminal. A chave fica única enquanto o recebimento está ativo. A segunda confirmação responde conflito.

O vínculo do `cProd` com o produto fica na linha até esta confirmação. Fechar o arquivo sem confirmar não grava cadastro.

## Cancelamento do recebimento

`POST /api/entradas-nfe/{id}/cancelamento` desfaz a entrada desta loja. Cada item perde a quantidade somada. Preço e custo desta loja voltam ao valor anterior quando a entrada os alterou. Produto nascido nesta nota, sem venda, sem movimento de estoque e sem saldo em outra loja, sai do cadastro e o vínculo daquele `cProd` sai junto. Se já houve movimento, o produto permanece. A entrada fica estornada, a chave libera e a mesma nota pode ser recebida de novo. Fornecedor e vínculos de produtos que já existiam permanecem.
