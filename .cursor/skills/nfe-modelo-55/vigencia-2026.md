# Matriz de vigência

Data-base: 29/11/2026. Este é um retrato temporal; confirme avisos posteriores antes de desenvolver.

## Em produção na data-base

| Documento | Versão | Produção relevante | Impacto no modelo 55 |
| --- | --- | --- | --- |
| NT 2024.001 | 1.20 | CRT 4/MEI desde 01/04/2025 | CRT 4 usa CSOSN; regras próprias de CFOP, GTIN e ICMS |
| NT Conjunta 2025.001 | 1.00 | 06/07/2026 | CNPJ e trecho da chave podem ser alfanuméricos |
| NT 2026.004 | 1.01 | 01/07/2026 | CNPJ/chave alfanuméricos nos leiautes e serviços |
| NT 2026.002 | 1.11 | base do Tipo 2 desde 03/08/2026 | NF-e 55 especial com `tpImp=6`, QR Code e possível `tpEmis=9` |
| NT 2026.009 | 1.00 | 17/09/2026 | CFOP 1.949/2.949 na regra I08-140 |
| NT 2025.002 | 1.53 | revisões em 16/11/2026 | núcleo RTC, protocolos, finalidades 5/6 e novos grupos |
| NT 2026.007 | 1.11 | 16/11/2026 | contribuinte exclusivo IBS/CBS pode emitir modelo 55 sem IE |
| NT 2023.002 | 1.02, parte | 11/11/2026 | inutilização desativada em AC, BA e SP |

Também permanecem vigentes, conforme escopo e UF, as NTs 2018.005 v1.52, 2019.001 v1.70, 2020.001 v1.60, 2020.006 v1.31, 2020.007 v1.40, 2021.001 v1.01, 2021.003 v1.50, 2023.004 v1.20 e 2023.005 v1.02.

## Publicadas, ainda não em produção na data-base

| Documento | Versão | Marco | Situação em 29/11/2026 |
| --- | --- | --- | --- |
| NT 2026.010 | 1.00 | 01/12/2026 | DANFE RTC aguardando produção; não houve etapa de teste indicada |
| NT 2026.005 | 1.00 | 14/12/2026 | Simples Nacional; evento 412140 permanece futuro |
| NT 2026.006 | 1.01 | 14/12/2026 | campos/evento de vínculo; uso efetivo do split previsto para 2027 |
| NT 2026.008 | 1.01 | 14/12/2026 | valores líquidos e regras, após postergação oficial |
| NT 2026.002 | 1.11, regras específicas | 14/12/2026 | I08-180, BA02-35 e VC02-40 adiadas |

O aviso SVRS de 12/11/2026 posterga para 14/12/2026 as NTs 2026.005, 2026.006 v1.01 e 2026.008 v1.00/v1.01. Esse aviso posterior prevalece sobre as datas 16/11 impressas nos PDFs.

## Compatibilidade do PL_010h v1.03

O Portal associa o pacote, publicado em 13/11/2026, às NTs 2026.006 v1.00, 2026.008 v1.01 e 2026.005 v1.00.

| Pacote | XSD/versão física | NT estrutural | Conteúdo relacionado | Diferença para a NT mais recente |
| --- | --- | --- | --- | --- |
| PL_010h v1.03 | `NFe/nfe_v4.00.xsd` | NF-e 4.00 histórica | Raiz `NFe` e inclusão do leiaute | Nenhuma mudança das NTs 005/006/008 |
| PL_010h v1.03 | `NFe/leiauteNFe_v4.00.xsd` | 2026.006 v1.00; 2026.008 v1.00; 2026.005 v1.00 | `gPgtoVinc`, valores líquidos, ICMS previsto e Simples Nacional | 2026.006 v1.01 só alterou cronograma; 2026.008 v1.01 alterou texto/regras, não a estrutura dos campos |
| PL_010h v1.03 | `NFe/tiposBasico_v4.00.xsd` | base anterior, incluindo 2025.002/2026.004 | CNPJ/chave, protocolos e tipos gerais | Sem alteração específica das três NTs |
| PL_010h v1.03 | `NFe/DFeTiposBasicos_v1.00.xsd` | 2025.002; 2026.006 v1.00; 2026.005 v1.00 | RTC, `TPgtoVinc` e tipos do Simples | Regras e cronogramas não são codificados no XSD |
| PL_010h v1.03 | `NFe/xmldsig-core-schema_v1.01.xsd` | XMLDSig histórico | Assinatura | Sem alteração |
| PL_010h v1.03 | `Evento/tiposBasico_v1.03.xsd` | base de eventos | CNPJ, protocolo e tipos comuns | Sem alteração específica |
| PL_010h v1.03 | `Evento/e110001_v1.00.xsd` | 2025.002 e eventos posteriores | Cancelamento de evento, incluindo 110300/412140 | O leiaute continua v1.00 |
| PL_010h v1.03 | `Evento/e110300_v1.00.xsd` | 2026.006 v1.00 | Vinculação da transação de pagamento | 2026.006 v1.01 não alterou XML |
| PL_010h v1.03 | `Evento/e412140_v1.00.xsd` | 2026.005 v1.00 | Tributação do Simples Nacional | Schema disponível; evento continua com implantação futura |

Conclusão: não existe incompatibilidade estrutural entre PL_010h e NT 2026.006 v1.01. A v1.00 criou o schema; a v1.01 alterou somente datas. O cronograma válido vem do aviso posterior de 12/11/2026.

Comparado ao PL_010g v1.03, o PL_010h acrescenta `e412140_v1.00.xsd`, altera `leiauteNFe_v4.00.xsd` e `DFeTiposBasicos_v1.00.xsd` para o Simples Nacional e mantém os outros seis arquivos. Estruturas de pagamento e valor líquido já existiam no 010g.

## Alcance da data da NT 2026.010

- Publicação e disponibilidade dos modelos: 01/10/2026; a seção 5 informa que os modelos acompanham a NT.
- Implantação em teste/homologação: não informada; a coluna contém `-`.
- Implantação em produção: 01/12/2026.
- Obrigatoriedade universal em 01/12/2026: não declarada pela NT.
- Schema ou rejeição SEFAZ: não há alteração.

Produção significa disponibilidade operacional do leiaute, não prova isolada de obrigatoriedade para toda emissão. A conformidade do DANFE decorre do MOC e do Ajuste SINIEF 07/05, enquanto a obrigação de emissão por determinados contribuintes/operações possui cronograma próprio.

## Interpretação vigente de `vProd`

A extração textual da NT 2026.008 v1.01 perde a formatação de revisão. No PDF visual, estão riscados:

- a frase de que IBS/CBS/IS comporiam `vProd` a partir de 2027;
- os trechos de VB01-10/VB01-20 que diziam que `vProd` já conteria `vIBS`, `vCBS` e `vIS`.

A redação vigente é:

- `vProdLiq`: sem tributos;
- `vProd`: sem IBS, CBS e IS;
- `vItem`: recebe os tributos separadamente conforme VB01;
- `vNFTot`: soma dos `vItem`;
- em 2025/2026, a exceção temporal impede somar IBS/CBS/IS e monofásicos indicados ao `vItem`;
- para 2027+, a regra projetada soma essas parcelas em `vItem`, mas as validações VB01/W60 continuam sem data de ativação.

Não há v1.02 ou errata separada até a data-base. A v1.01 é a correção oficial da solução da v1.00. A pendência remanescente é de ativação das validações, não de composição de `vProd`.

## Marcos de 2027 já publicados

| Regra | Homologação | Produção | Fonte |
| --- | --- | --- | --- |
| Obrigatoriedade de `ICMSPrevistoPagtoAntecip` NB01-30 | 01/02/2027 | 01/03/2027 | NT 2026.008 v1.01 |
| Rejeição de autorização assíncrona `indSinc=0` | até 01/02/2027 | 05/04/2027 | NT 2023.002 v1.02 |
| GTIN grupo V, construção civil | 01/04/2027 | 01/09/2027 | NT 2021.003 v1.50 |

## Validações sem data definitiva

- Obrigatoriedade geral de `vProdLiq` (I11c-10).
- Conferências VB01-10/VB01-20 de `vItem`/`vNFTot`.
- Obrigatoriedade nacional integral do grupo IBS/CBS em todos os cenários.
- Evento 412140 do Simples Nacional.
- Ativação efetiva do split payment e obrigatoriedade de `gPgtoVinc`.
- Uso de protocolo de 17 posições para NF-e modelo 55 por alguma UF.

Não transforme schema disponível ou regra descrita como futura em obrigatoriedade de produção.

## Situação documental

- MOC vigente: 7.0, base de 2020, complementado por NTs.
- Schema do documento: PL_010h v1.03, publicado em 13/11/2026.
- DANFE tradicional RTC: NT 2026.010 v1.00.
- CNPJ alfanumérico: implantado; campos devem ser texto.
- Autorização assíncrona: ainda aceita em 29/11/2026, mas arquitetura nova deve priorizar síncrona.
- Inutilização: não é mais uniforme; AC, BA e SP desativaram o serviço.
