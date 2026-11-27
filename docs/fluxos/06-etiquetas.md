# Fluxo 06 — Etiquetas de produto

| Campo | Valor |
| --- | --- |
| Id | `operacional.etiquetas` |
| Nome | Etiqueta térmica de produto |
| Tipo | Operacional |
| Atores | Administrador e gerente no Management |
| Pré-condição | Sessão de pessoa com `catalogo.gerir`. A impressora de etiquetas está instalada no Windows da retaguarda. |
| Resultado de sucesso | A loja grava o modelo e imprime a quantidade pedida com o preço daquela loja. |

O menu Etiquetas, em Cadastros, abre duas telas. Configurações grava o modelo. Impressão escolhe esse modelo, busca o produto por nome, SKU ou código e define a quantidade de cada um. Preço e unidade entram na etiqueta, mas não são critério de busca. A API central guarda o modelo na loja do token. O caixa, a pré-venda e o hub não imprimem etiqueta e o modelo não entra no sincronismo.

## Face e mídia

A face é uma etiqueta: um tamanho da lista e as caixas em milímetros a partir do canto superior esquerdo. Cada propriedade entra uma vez. Nome, preço, SKU, EAN em texto, código de barras, unidade, nome da loja e logo. Custo, estoque e dados fiscais ficam de fora. Cada caixa guarda o alinhamento do conteúdo: esquerda, centro ou direita, e topo, meio ou fundo. O desenho da prévia e da impressão usa esse alinhamento dentro da caixa.

A mídia diz quantas faces cabem no que a impressora avança. A coluna é a quantidade de faces na mesma linha, de 1 a 8, com o vão horizontal de 0 a 40 mm. A fileira mede `colunas × largura da face + os vãos`. A quantidade pedida é de faces, encaixadas nessa fileira; a última linha pode ficar incompleta. O número de fileiras não fica gravado: vem da quantidade.

Na impressora de etiqueta, cada fileira é uma página com a largura da fileira e a altura da face. Duzentas faces de uma coluna de 40×25 mm são duzentas páginas de 40×25 mm. O intervalo, a marca preta e o avanço ficam no driver, no tamanho da etiqueta. O vão vertical, a largura de papel e a posição no rolo não entram nessa página. Na bobina de recibo, o vão vertical separa uma fileira da seguinte na mesma tira. A impressora avança só até o último ponto pintado e ignora branco no fim da página, então o vão não pode ficar depois da última fileira de cada trecho. O formulário da bobina corta página mais alta que ele (na prática, cerca de 297 mm). A tira segue em outro trabalho quando passa de 250 mm. A tela de impressão guarda o avanço por impressora. Uma TM-T, Bematech ou Daruma sugere bobina. As demais sugerem etiqueta.

A largura do papel posiciona a fileira no rolo. Zero usa a largura da fileira, e a etiqueta sai à esquerda. Com a largura da área útil, a posição esquerda, centro ou direita desloca a fileira inteira. Se a fileira for mais larga que o papel informado, a tela avisa e ainda grava. Na TM-T20X a área útil é 72 mm no rolo de 80 mm e 52 mm no rolo de 58 mm.

O preço impresso é o `SalePrice` de `PrecosLoja` da loja da sessão. O nome é `Store.Name`. A logo é a gravada em `Stores.Logo`.

## Gravação e impressão

`GET /api/gestao/etiquetas` lista os modelos da loja e o nome dela. `POST` cria, `PUT /api/gestao/etiquetas/{id}` substitui as caixas, `DELETE` exclui. Um modelo padrão por loja: marcar outro desmarca o anterior. Tamanho fora da lista, caixa fora da face, colunas fora de 1 a 8, fileiras gravadas diferentes de 1, papel mais estreito que a face e espaço fora de 0 a 40 mm são recusa. Papel mais estreito que a fileira é aviso, não recusa. Loja não lê modelo de outra.

A retaguarda desenha a face a 203 dpi e manda o trabalho ao spooler do Windows, sem diálogo. O nome da impressora fica na máquina. Treze dígitos com verificador válido saem como EAN-13. Outro código sai como Code 128.
