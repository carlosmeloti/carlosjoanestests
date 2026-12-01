# Fontes normativas e lacunas

## Ordem de consulta

1. Especificação arquitetural aprovada em `docs/ext/NFe/NFE_Modelo55_SPEC.md`.
2. Nota Técnica vigente e aviso oficial posterior para a regra fiscal analisada.
3. XSD vigente para estrutura XML.
4. MOC 7.0 e anexos para a base não alterada por NT.
5. Tabelas, atos e regras atuais da SEFAZ/UF.
6. Código e fluxos do repositório para identificar o estado implementado, não para substituir a norma.
7. Homologação como evidência operacional, nunca como substituto da norma.

Consulte [indice-documental.md](indice-documental.md) para localizar cada fonte e [vigencia-2026.md](vigencia-2026.md) para o retrato em 29/11/2026.

## Acervo local

- MOC 7.0 Visão Geral e os três anexos.
- PL_010h v1.03 oficial: nove XSDs; documento NF-e, XMLDSig e três detalhes de evento.
- Pacotes oficiais separados para eventos RTC, cancelamento, CC-e, EPEC e distribuição DF-e.
- Notas Técnicas vigentes e em implantação armazenadas em `docs/ext/NFe/normativos/`.
- Anexo I: MOC 7.0, leiaute e regras, consolidado em 2020.
- Anexo II: MOC 7.0, DANFE e código de barras, 2020.
- Anexo III: MOC 7.0, contingência NF-e 55, 2020.

As capas e controles internos dos anexos apresentam pequenas divergências de mês/revisão. Ao citar, informe título, versão, seção/página e, quando relevante, a divergência editorial. Não há MOC 8.0 identificado na data-base.

## Lacunas que bloqueiam conclusões

O PL_010h contém oficialmente apenas nove XSDs e não pretende ser o conjunto operacional completo. Ainda dependem de pacotes ou fontes separados:

- envelopes globais de envio e retorno;
- consulta de situação e status;
- inutilização;
- distribuição DF-e;
- processamento completo de todos os eventos;
- cancelamento da NF-e, Carta de Correção e EPEC;
- WSDLs, URLs e catálogo integral de rejeições.

Os pacotes separados necessários para cancelamento, CC-e, EPEC, distribuição e eventos RTC foram arquivados em `docs/ext/NFe/pacotes-oficiais/`. WSDLs e endpoints continuam dinâmicos e devem ser consultados no portal.

Os manuais de 2020 continuam como base, mas não fecham:

- IBS, CBS, IS e respectivos cronogramas;
- valores líquidos e novos totalizadores;
- notas de débito/crédito, pagamento antecipado e compra governamental;
- CRT 4 e contribuinte exclusivo IBS/CBS sem IE;
- CNPJ alfanumérico;
- DANFE Simplificado Tipo 2;
- tabelas vigentes de classificação tributária;
- endpoints, TLS, contingência e eventos atualmente disponíveis.

As NTs locais agora cobrem esses pontos no retrato de 29/11/2026. Revalide versão e aviso posterior antes de implementar.

## Como tratar divergências

- XSD prova forma, ordem, cardinalidade e pattern; não prova fórmula nem vigência.
- MOC/NT prova regra semântica dentro de sua versão e cronograma.
- Aviso oficial posterior pode alterar o cronograma impresso na NT.
- A biblioteca prova capacidade técnica, não conformidade normativa.
- Homologação aceita pode refletir regra ainda não ativada.

Registre a divergência e solicite decisão quando duas fontes vigentes forem incompatíveis. Não adapte silenciosamente regra do modelo 65 para o 55.
