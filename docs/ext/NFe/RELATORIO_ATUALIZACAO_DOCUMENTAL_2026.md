# Relatório de atualização documental — NF-e modelo 55

Data-base: 29/11/2026.

Escopo exclusivamente documental. Nenhuma funcionalidade do emissor foi implementada.

## 1. Resultado executivo

O MOC 7.0 continua sendo a referência-base. Sua aplicação vigente exige as Notas Técnicas, schemas, avisos de implantação e regras por UF publicados posteriormente.

O acervo foi atualizado com:

- MOC 7.0 Visão Geral, que faltava localmente;
- 25 Notas Técnicas relevantes ao modelo 55;
- PL_010h v1.03 oficial;
- pacotes de eventos RTC, cancelamento, CC-e, EPEC e distribuição DF-e;
- índice documental e matriz de vigência nas skills.

O novo emissor continua arquiteturalmente independente do emissor NFC-e do PDV.

## 2. Documentos obtidos

### MOC

| Documento | Versão | Situação |
| --- | --- | --- |
| MOC Visão Geral | 7.00, novembro/2020 | Base vigente, complementada por NTs |
| Anexo I — Leiaute e regras | 7.00/7.03, 2020 | Já existente; base histórica |
| Anexo II — DANFE | 7.00, 2020 | Já existente; complementado pelas NTs 2026.003 e 2026.010 |
| Anexo III — Contingência | 7.00, 2020 | Já existente; complementado por atos e NTs posteriores |

### Notas Técnicas arquivadas

Diretório: `docs/ext/NFe/normativos/`.

| Documento | Versão | Tema principal |
| --- | --- | --- |
| NT 2014.001 | 1.41 | EPEC |
| NT 2014.002 | 1.40 | Distribuição DF-e |
| NT 2018.005 | 1.52 | Responsável técnico e CSRT |
| NT 2019.001 | 1.70 | Regras tributárias e `cBenef` |
| NT 2020.001 | 1.60 | Manifestação do destinatário |
| NT 2020.006 | 1.31 | Intermediador |
| NT 2020.007 | 1.40 | Ator interessado/transportador |
| NT 2021.001 | 1.01 | Comprovante de entrega |
| NT 2021.003 | 1.50 | GTIN |
| NT 2023.002 | 1.02 | Fim futuro da autorização assíncrona e inutilização por UF |
| NT 2023.004 | 1.20 | Pagamentos |
| NT 2023.005 | 1.02 | Insucesso na entrega |
| NT 2024.001 | 1.20 | CRT 4/MEI e denegação |
| NT Conjunta DFe 2025.001 | 1.00 | CNPJ alfanumérico |
| NT 2025.002-RTC | 1.53 | Núcleo IBS/CBS/IS e novos grupos |
| NT 2026.001 | 1.02b | Provedor de Assinatura e Autorização |
| NT 2026.002 | 1.11 | DANFE Simplificado Tipo 2, offline e alertas |
| NT 2026.003 | 1.00 | Especificação gráfica do DANFE Tipo 2 |
| NT 2026.004 | 1.01 | CNPJ alfanumérico nos leiautes e serviços |
| NT 2026.005 | 1.00 | Simples Nacional |
| NT 2026.006 | 1.01 | Vinculação de pagamento |
| NT 2026.007 | 1.11 | Contribuinte exclusivo IBS/CBS sem IE |
| NT 2026.008 | 1.01 | Valor líquido e ICMS previsto |
| NT 2026.009 | 1.00 | CFOP 1.949/2.949 |
| NT 2026.010 | 1.00 | DANFE RTC |

### Pacotes XML

Diretório: `docs/ext/NFe/pacotes-oficiais/`.

| Pacote | Conteúdo |
| --- | --- |
| PL_010h v1.03 | Documento NF-e, XMLDSig, RTC e detalhes 110001/110300/412140 |
| Eventos RTC NT 2025.002 v1.40 | Detalhes dos eventos RTC e tipos básicos |
| Evento Cancelamento | 110111, envelopes, retorno e processamento |
| Evento CC-e | 110110, envelopes, retorno e processamento |
| Evento EPEC | 110140, envelopes, retorno e processamento |
| Distribuição DF-e v1.04 | Consulta, resumo e retorno da distribuição |

O ZIP oficial PL_010h v1.03 contém exatamente nove XSDs. A ausência de envelopes e eventos tradicionais não é erro de extração; esses artefatos são distribuídos em pacotes separados.

## 3. Situação das NTs em 29/11/2026

### Em produção

- NT 2024.001 v1.20: CRT 4/MEI.
- NT Conjunta 2025.001 e NT 2026.004: CNPJ alfanumérico.
- NT 2026.002 v1.11: base do DANFE Simplificado Tipo 2 desde 03/08/2026.
- NT 2026.009 v1.00: correção de CFOP desde 17/09/2026.
- NT 2025.002 v1.53: revisões RTC em produção desde 16/11/2026.
- NT 2026.007 v1.11: emissão do modelo 55 sem IE pelo contribuinte exclusivo IBS/CBS desde 16/11/2026.
- NT 2023.002 v1.02: inutilização desativada em AC, BA e SP desde 11/11/2026.

### Publicadas e ainda não em produção

- NT 2026.010 v1.00: implantação em produção do leiaute DANFE RTC em 01/12/2026; sem data de teste e sem declaração de obrigatoriedade universal nessa data.
- NT 2026.005 v1.00: Simples Nacional em 14/12/2026.
- NT 2026.006 v1.01: vinculação de pagamento em 14/12/2026.
- NT 2026.008 v1.01: valor líquido em 14/12/2026.
- Regras I08-180, BA02-35 e VC02-40 da NT 2026.002: 14/12/2026.

O aviso oficial SVRS de 12/11/2026 posterga para 14/12 as NTs 2026.005, 2026.006 e 2026.008. Ele é posterior aos PDFs e substitui suas datas de 16/11.

### Compatibilidade entre PL_010h e Notas Técnicas

O Portal Nacional descreve o PL_010h v1.03 como associado às NTs 2026.006 v1.00, 2026.008 v1.01 e 2026.005 v1.00.

| XSD | Versão física | Origem normativa relevante | Alteração incorporada | Diferença para a NT mais recente |
| --- | --- | --- | --- | --- |
| `NFe/nfe_v4.00.xsd` | 4.00 | NF-e 4.00 histórica | Raiz global `NFe` | Nenhuma alteração específica |
| `NFe/leiauteNFe_v4.00.xsd` | 4.00 | 2026.006 v1.00; 2026.008 v1.00; 2026.005 v1.00 | Pagamento vinculado, valores líquidos, ICMS previsto e Simples Nacional | 2026.006 v1.01 alterou apenas datas; 2026.008 v1.01 alterou texto e regras, sem mudar os campos |
| `NFe/tiposBasico_v4.00.xsd` | 4.00 | Base anterior, incluindo 2025.002/2026.004 | CNPJ/chave, protocolo e tipos gerais | Sem mudança causada pelas NTs 005/006/008 |
| `NFe/DFeTiposBasicos_v1.00.xsd` | 1.00 | 2025.002; 2026.006 v1.00; 2026.005 v1.00 | Tipos RTC, `TPgtoVinc` e Simples Nacional | Regras fiscais e cronogramas não são estruturais |
| `NFe/xmldsig-core-schema_v1.01.xsd` | 1.01 | XMLDSig histórico | Assinatura | Sem mudança |
| `Evento/tiposBasico_v1.03.xsd` | 1.03 | Base de eventos | CNPJ, protocolo e tipos comuns | Sem mudança específica |
| `Evento/e110001_v1.00.xsd` | 1.00 | 2025.002 e eventos posteriores | Cancelamento de evento, incluindo 110300/412140 | Leiaute permanece 1.00 |
| `Evento/e110300_v1.00.xsd` | 1.00 | 2026.006 v1.00 | Vinculação de pagamento | 2026.006 v1.01 não alterou XML |
| `Evento/e412140_v1.00.xsd` | 1.00 | 2026.005 v1.00 | Tributação do Simples Nacional | Schema disponível; evento ainda futuro |

A referência do Portal à NT 2026.006 v1.00 está correta para a origem estrutural:

- v1.00 criou `gPgtoVinc`, regras relacionadas e evento 110300;
- v1.01 alterou somente datas de homologação e produção;
- o cronograma foi posteriormente postergado para 14/12/2026 pelo aviso SVRS.

Não há motivo para criar `e110300_v1.01.xsd`, pois a revisão 1.01 da NT não alterou o XML.

Comparação com PL_010g v1.03:

- novo no 010h: `e412140_v1.00.xsd`;
- alterados: `leiauteNFe_v4.00.xsd` e `DFeTiposBasicos_v1.00.xsd`;
- inalterados: os outros seis XSDs;
- estruturas das NTs 2026.006 e 2026.008 já estavam no 010g;
- a mudança estrutural principal do 010h é a NT 2026.005.

### NT 2026.010 — significado de 01/12/2026

| Aspecto | Conclusão | Fonte |
| --- | --- | --- |
| Publicação | 01/10/2026 | Controle de versões, p. 3 |
| Disponibilidade dos modelos | Desde a publicação; dois modelos acompanham a NT | Seção 5, p. 7 |
| Teste/homologação | Não informado; coluna de teste contém `-` | Cronograma, p. 3 |
| Produção | 01/12/2026 | Cronograma, p. 3 |
| Obrigatoriedade universal | Não declarada | Ausência de cláusula na NT; cronograma da Receita separa disponibilidade e obrigatoriedade |

A NT 2026.010:

- altera somente representação em papel/PDF;
- não cria ou altera schema XML;
- não cria regra de autorização, código de rejeição ou bloqueio SEFAZ;
- usa tags já existentes;
- não autoriza inferir no DANFE informação ausente no XML.

Não foi localizado ato, versão ou aviso posterior que altere 01/12/2026. Produção não equivale automaticamente à obrigação de uso por todo emitente e em toda operação. A conformidade do DANFE decorre do MOC e do Ajuste SINIEF 07/05; cronogramas de obrigatoriedade do documento fiscal são tratados separadamente.

### NT 2026.008 v1.01 — composição de `vProd`

O conflito inicialmente identificado decorreu da extração de texto do PDF, que descartou a formatação de revisão.

No PDF visual oficial estão em vermelho e riscados:

- a frase de I11 segundo a qual IBS, CBS e IS comporiam `vProd` a partir de 2027;
- os trechos de VB01-10/VB01-20 segundo os quais `vProd` já conteria `vIBS`, `vCBS` e `vIS`.

Esses trechos pertencem à solução revogada da v1.00. A v1.01:

- retirou expressamente a seção “Composição do valor do produto com informações de IBS e CBS”;
- define `vProdLiq` sem tributos;
- define `vProd` sem IBS, CBS e IS;
- adiciona IBS, CBS e IS separadamente em `vItem`;
- define `vNFTot` como soma dos `vItem`.

A NT 2025.002 v1.53 confirma essa formação nas regras VB01 e W60.

A tensão que permanece é temporal:

- a descrição geral diz que `vItem` inclui todos os tributos;
- a exceção específica de VB01-10/VB01-20 determina que, em 2025/2026, IBS/CBS/IS e os monofásicos indicados não sejam somados;
- a exceção temporal prevalece em 2026;
- VB01/W60 continuam com implementação futura.

Tratamento provisório fundamentado:

1. Não implementar a solução da v1.00.
2. Em 2026, manter `vProd` sem IBS/CBS/IS e não acrescentar ao `vItem` as parcelas cobertas pela exceção.
3. Para 2027+, preparar regra versionada com inclusão separada em `vItem`, sem antecipar rejeições ainda futuras.
4. Manter `vNF` e `vNFTot` distintos.
5. Não calcular `vProdLiq` por simples subtração sem regra fiscal completa.

Até 29/11/2026 não foi localizada v1.02, errata separada ou esclarecimento posterior. A v1.01 é a correção oficial; a pendência remanescente é o cronograma de ativação das validações.

### Marcos futuros

- NB01-30, ICMS previsto: homologação 01/02/2027 e produção 01/03/2027.
- Rejeição de `indSinc=0`: homologação até 01/02/2027 e produção 05/04/2027.
- GTIN grupo V: homologação 01/04/2027 e produção 01/09/2027.

## 4. Documentos substituídos ou complementados

- NT 2025.002 v1.53 substitui suas revisões anteriores e substituiu a RT NT 2024.002 IBS/CBS.
- NT 2026.008 v1.01 substitui a v1.00.
- NT 2026.004 v1.01 substitui a v1.00 e acrescenta inutilização ao recorte do CNPJ alfanumérico.
- NT 2024.001 v1.20 substitui v1.00/v1.10 para CRT 4.
- NT 2020.001 v1.60 substitui as NTs 2012.002 e 2013.001 para manifestação.
- NT 2021.003 v1.50 substitui a NT 2017.001 para GTIN.
- NT 2024.002 ECONF recebeu conteúdo retirado da NT 2023.004; não deve ser confundida com a RT NT 2024.002 IBS/CBS.
- MOC Anexo II é complementado pela NT 2026.010 no DANFE RTC e pelas NTs 2026.002/2026.003 no Tipo 2.
- MOC Anexo III é complementado pelas restrições atuais de EPEC, SVC e inutilização.

## 5. Comparação com as orientações anteriores

### Permanecem válidas

- MOC 7.0 como referência-base.
- Separação entre estrutura XSD, regra MOC/NT e comportamento em homologação.
- Necessidade de XML real, validação XSD, assinatura e homologação.
- PL_010h não é suficiente para todos os serviços.
- Independência arquitetural do emissor NF-e 55.
- PFX e senha permanecem na máquina.

### Foram corrigidas

1. **QR Code no modelo 55**
   - Antes: proibição absoluta.
   - Agora: continua proibido no DANFE tradicional, mas é permitido no DANFE Simplificado Tipo 2.

2. **`tpEmis=9` no modelo 55**
   - Antes: sempre inválido.
   - Agora: inválido no fluxo tradicional, permitido no Tipo 2 sob a NT 2026.002.

3. **Código de barras**
   - Antes: CODE-128C como regra absoluta.
   - Agora: CNPJ alfanumérico exige alternância CODE-128C/CODE-128A.

4. **Inutilização**
   - Antes: serviço nacional uniforme.
   - Agora: AC, BA e SP o desativaram; o comportamento é parametrizado por UF.

5. **Autorização assíncrona**
   - Antes: fluxo permanente.
   - Agora: ainda aceita na data-base, mas será rejeitada em produção em 05/04/2027.

6. **Valor líquido**
   - Antes: contexto baseado na NT 2026.008 v1.00.
   - Agora: v1.01 vigente, texto riscado reconhecido como removido e cronograma postergado; permanece pendente a ativação das validações.

7. **DANFE RTC**
   - Antes: lacuna sem documento atual.
   - Agora: NT 2026.010 v1.00, produção em 01/12/2026.

### Funcionalidades documentais acrescentadas

- CNPJ e chave alfanuméricos.
- Protocolo de 15/17 posições e `cStat` de 3/4.
- CRT 4/MEI.
- Contribuinte exclusivo IBS/CBS sem IE.
- Finalidades de crédito e débito.
- Compras governamentais e pagamento antecipado.
- Simples Nacional na RTC.
- Vinculação de pagamento/split.
- Autorização com alerta.
- DANFE Simplificado Tipo 2.
- Eventos RTC e eventos operacionais separados.

## 6. Impactos arquiteturais

- CNPJ, chave, protocolo e status não podem ser armazenados como tipos numéricos.
- Regras precisam ser versionadas por data, ambiente, UF, CRT, finalidade e modalidade.
- Autorização síncrona deve ser o caminho principal.
- Timeout deve reconciliar por chave antes de retransmitir.
- Inutilização e EPEC devem ser capacidades por UF.
- DANFE tradicional, RTC e Tipo 2 exigem variantes explícitas.
- Eventos precisam de estado, pacote, autor, prazo e protocolo próprios.
- Endpoints e WSDLs devem ser configuráveis e consultados no catálogo oficial.
- A biblioteca Unimake.DFe precisa ser confrontada com todos os grupos e pacotes atuais.

## 7. Pendências e dúvidas

1. Permanecem sem data definitiva:
   - obrigatoriedade geral de `vProdLiq`;
   - VB01-10/VB01-20;
   - evento 412140;
   - obrigatoriedade do vínculo de pagamento;
   - adoção de protocolo de 17 posições na NF-e 55.

2. A NT 2026.010 não declara:
   - data de homologação;
   - obrigatoriedade universal em 01/12/2026;
   - sanção ou rejeição pelo uso do leiaute anterior.

3. WSDLs e endpoints não foram congelados no repositório porque variam por UF, ambiente e autorizador.

4. Tabelas de `cClassTrib`, meios de pagamento, CFOP, NCM, CEST, GTIN e `cBenef` devem ser obtidas na data da implementação.

5. É necessário validar a versão adotada da Unimake.DFe contra:
   - PL_010h v1.03;
   - CNPJ alfanumérico;
   - protocolos de 17 posições;
   - DANFE Tipo 2;
   - eventos e grupos RTC.

## 8. Skills atualizadas

- `.cursor/skills/nfe-modelo-55/`
  - índice documental;
  - matriz de vigência;
  - fontes normativas;
  - contexto fiscal;
  - impactos arquiteturais.
- `.cursor/skills/nfe55-xml-schema/`
  - CNPJ alfanumérico;
  - protocolos ampliados;
  - escopo oficial do PL_010h;
  - exceção do Tipo 2.
- `.cursor/skills/nfe55-sefaz-operacao/`
  - autorização síncrona;
  - inutilização por UF;
  - EPEC e contingência;
  - pacotes operacionais.
- `.cursor/skills/nfe55-danfe/`
  - DANFE RTC;
  - CNPJ alfanumérico;
  - DANFE Simplificado Tipo 2.

## 9. Fontes on-line

- Portal Nacional — Notas Técnicas:
  `https://www.nfe.fazenda.gov.br/portal/listaConteudo.aspx?tipoConteudo=04BIflQt1aY=`
- Portal Nacional — Schemas:
  `https://www.nfe.fazenda.gov.br/portal/listaConteudo.aspx?tipoConteudo=BMPFMBoln3w=`
- SVRS — Documentos:
  `https://dfe-portal.svrs.rs.gov.br/Nfe/Documentos`
- SVRS — Serviços:
  `https://dfe-portal.svrs.rs.gov.br/Nfe/Servicos`
- SVRS — Avisos:
  `https://dfe-portal.svrs.rs.gov.br/Nfe/Avisos`
- MOC consolidado:
  `https://moc.sped.fazenda.pr.gov.br/NFe_NFCe/VisaoGeral.html`
- PL_010h v1.03:
  `https://www.nfe.fazenda.gov.br/portal/exibirArquivo.aspx?conteudo=YhWikFoTxUo=`
- NT 2026.006 v1.01:
  `https://dfe-portal.svrs.rs.gov.br/NFE/DownloadArquivoEstatico/?nomeArquivo=NT_2026.006_v1.01_RTC_VinculacaoPagamento.pdf&sistema=NFE&tipoArquivo=3`
- NT 2026.008 v1.01:
  `https://dfe-portal.svrs.rs.gov.br/NFE/DownloadArquivoEstatico/?nomeArquivo=NT_2026.008_v1.01_RTC_ValorLiquido.pdf&sistema=NFE&tipoArquivo=3`
- NT 2026.010 v1.00:
  `https://dfe-portal.svrs.rs.gov.br/NFE/DownloadArquivoEstatico/?nomeArquivo=NFe_NT_2026.010_v1_00_DANFE_RTC.pdf&sistema=NFE&tipoArquivo=3`
- Ato Técnico Conjunto nº 8/2026:
  `https://www.cgibs.gov.br/upload/arquivos/202610/01120217-nfe-nfc-cte-notas-faturas-e-demais-atc-rfb-sufis-cgibs-diretoria-executiva-n-8-de-29-de-setembro-de-2026.pdf`
- Aviso SVRS de 12/11/2026:
  `https://dfe-portal.svrs.rs.gov.br/Nfe/Avisos/3012`
- Cronograma RTC da Receita Federal:
  `https://www.gov.br/receitafederal/pt-br/acesso-a-informacao/acoes-e-programas/reforma-tributaria-do-consumo/orientacoes-da-reforma-tributaria/cronograma`
- Ajuste SINIEF 07/05:
  `https://www.confaz.fazenda.gov.br/legislacao/ajustes/2005/AJ007_05`
