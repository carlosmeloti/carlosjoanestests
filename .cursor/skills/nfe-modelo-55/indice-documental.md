# Índice documental da NF-e modelo 55

Data-base: 29/11/2026.

Use este arquivo para localizar a fonte. Leia o documento original antes de implementar. Revalide a versão no Portal Nacional quando a tarefa ocorrer após a data-base.

## Portais oficiais

- Notas Técnicas: `https://www.nfe.fazenda.gov.br/portal/listaConteudo.aspx?tipoConteudo=04BIflQt1aY=`
- Manuais: `https://www.nfe.fazenda.gov.br/portal/listaConteudo.aspx?tipoConteudo=ndIjl+iEFdE=`
- Schemas: `https://www.nfe.fazenda.gov.br/portal/listaConteudo.aspx?tipoConteudo=BMPFMBoln3w=`
- Serviços e endpoints: `https://dfe-portal.svrs.rs.gov.br/Nfe/Servicos`
- Avisos de implantação: `https://dfe-portal.svrs.rs.gov.br/Nfe/Avisos`
- MOC consolidado auxiliar: `https://moc.sped.fazenda.pr.gov.br/NFe_NFCe/VisaoGeral.html`

## Base MOC

- Visão Geral 7.00: `docs/ext/NFe/normativos/MOC-7.0-Visao-Geral.pdf`
- Anexo I, leiaute e validação: `docs/ext/NFe/manuais/ANEXO I - Leiaute e Regra de Validação - NF-e e NFC-e.pdf`
- Anexo II, DANFE: `docs/ext/NFe/manuais/ANEXO II -Manual EspecificaçõesTécnicas - Danfe-Código-Barras.pdf`
- Anexo III, contingência: `docs/ext/NFe/manuais/Anexo III - Manual de Contingência - NF-e.pdf`

O MOC 7.0 permanece como base. As NTs posteriores alteram campos, regras, serviços e cronogramas.

## Estrutura e RTC

- RTC principal, IBS/CBS/IS, crédito/débito, compras governamentais, antecipação e protocolos:
  `docs/ext/NFe/normativos/NT-2025.002-v1.53-RTC.pdf`
- Simples Nacional e evento 412140:
  `docs/ext/NFe/normativos/NT-2026.005-v1.00-Simples-Nacional.pdf`
- Vinculação de pagamento e evento 110300:
  `docs/ext/NFe/normativos/NT-2026.006-v1.01-Vinculacao-Pagamento.pdf`
- Emissão sem IE por contribuinte exclusivo IBS/CBS:
  `docs/ext/NFe/normativos/NT-2026.007-v1.11-Emissao-sem-IE.pdf`
- Valor líquido e ICMS previsto:
  `docs/ext/NFe/normativos/NT-2026.008-v1.01-Valor-Liquido.pdf`
- Correção de CFOP 1.949/2.949 exclusiva do modelo 55:
  `docs/ext/NFe/normativos/NT-2026.009-v1.00-CFOP.pdf`
- DANFE RTC exclusivo do modelo 55:
  `docs/ext/NFe/normativos/NT-2026.010-v1.00-DANFE-RTC.pdf`

## CRT, cadastro e identificadores

- CRT 4/MEI e fim da denegação:
  `docs/ext/NFe/normativos/NT-2024.001-v1.20-CRT-4-MEI.pdf`
- CNPJ alfanumérico, regra transversal:
  `docs/ext/NFe/normativos/NT-Conjunta-DFe-2025.001-v1.00-CNPJ-Alfanumerico.pdf`
- CNPJ alfanumérico nos leiautes e serviços NF-e:
  `docs/ext/NFe/normativos/NT-2026.004-v1.01-CNPJ-Alfanumerico.pdf`
- GTIN:
  `docs/ext/NFe/normativos/NT-2021.003-v1.50-GTIN.pdf`
- CST, benefício fiscal e validações por UF:
  `docs/ext/NFe/normativos/NT-2019.001-v1.70-Regras-Tributarias-cBenef.pdf`
- Responsável técnico e CSRT:
  `docs/ext/NFe/normativos/NT-2018.005-v1.52-Responsavel-Tecnico-CSRT.pdf`

## Serviços, pagamentos e eventos

- Fim futuro da autorização assíncrona e inutilização em AC/BA/SP:
  `docs/ext/NFe/normativos/NT-2023.002-v1.02-Fim-Assincrona-Inutilizacao.pdf`
- EPEC:
  `docs/ext/NFe/normativos/NT-2014.001-v1.41-EPEC.pdf`
- Distribuição DF-e:
  `docs/ext/NFe/normativos/NT-2014.002-v1.40-Distribuicao-DFe.pdf`
- Manifestação do destinatário:
  `docs/ext/NFe/normativos/NT-2020.001-v1.60-Manifestacao-Destinatario.pdf`
- Ator interessado/transportador:
  `docs/ext/NFe/normativos/NT-2020.007-v1.40-Ator-Interessado.pdf`
- Comprovante de entrega:
  `docs/ext/NFe/normativos/NT-2021.001-v1.01-Comprovante-Entrega.pdf`
- Insucesso na entrega:
  `docs/ext/NFe/normativos/NT-2023.005-v1.02-Insucesso-Entrega.pdf`
- Intermediador:
  `docs/ext/NFe/normativos/NT-2020.006-v1.31-Intermediador.pdf`
- Pagamentos:
  `docs/ext/NFe/normativos/NT-2023.004-v1.20-Pagamentos.pdf`
- Provedor de Assinatura e Autorização:
  `docs/ext/NFe/normativos/NT-2026.001-v1.02b-PAA.pdf`

## DANFE e contingência especial

- NF-e 55 em operação típica de NFC-e, emissão offline e autorização com alerta:
  `docs/ext/NFe/normativos/NT-2026.002-v1.11-DANFE-Simplificado-Tipo-2.pdf`
- Especificação gráfica do DANFE Simplificado Tipo 2:
  `docs/ext/NFe/normativos/NT-2026.003-v1.00-DANFE-Simplificado-Tipo-2.pdf`

Não misture o DANFE tradicional com o Tipo 2. QR Code, `infNFeSupl`, `tpImp=6` e `tpEmis=9` só alcançam o modelo 55 nas condições especiais do Tipo 2.

## Pacotes XML

- PL_010h v1.03:
  `docs/ext/NFe/pacotes-oficiais/PL_010h_v1.03.zip`
- Eventos RTC:
  `docs/ext/NFe/pacotes-oficiais/Eventos-RTC-NT-2025.002-v1.40.zip`
- Cancelamento:
  `docs/ext/NFe/pacotes-oficiais/Evento-Cancelamento-NFe.zip`
- Carta de Correção:
  `docs/ext/NFe/pacotes-oficiais/Evento-CCe.zip`
- EPEC:
  `docs/ext/NFe/pacotes-oficiais/Evento-EPEC.zip`
- Distribuição DF-e:
  `docs/ext/NFe/pacotes-oficiais/Distribuicao-DFe-v1.04.zip`

O PL_010h oficial contém nove XSDs e é deliberadamente complementar. O conjunto operacional depende dos demais pacotes, NTs e WSDLs.

## Consulta por funcionalidade

- Montagem XML: MOC Anexo I + PL_010h + NT 2025.002.
- CRT 1/4 versus 2/3: NT 2024.001 + NT 2025.002 + NT 2026.005.
- Valores e totais RTC: NT 2025.002 v1.53 + NT 2026.008 v1.01.
- Certificado e assinatura: MOC Visão Geral + Unimake.DFe vigente.
- Autorização e protocolo: MOC Visão Geral + NT 2023.002 + NT 2025.002.
- CNPJ/chave: NT Conjunta 2025.001 + NT 2026.004.
- DANFE tradicional: MOC Anexo II + NT 2026.010.
- DANFE Simplificado Tipo 2: NT 2026.002 + NT 2026.003.
- Contingência: MOC Anexo III + NT 2014.001 + NT 2026.002 + atos/avisos por UF.
- Eventos: pacote específico + NT que instituiu o evento.
- Tabelas externas: Portal Nacional/SVRS e regras da UF na data da emissão.
