# Contexto dos schemas PL_010h v1.03

Diretório: `docs/ext/NFe/PL_010h_v1.03/`.
Namespace fiscal: `http://www.portalfiscal.inf.br/nfe`.
Namespace XMLDSig: `http://www.w3.org/2000/09/xmldsig#`.

## Mapa dos arquivos

- `NFe/nfe_v4.00.xsd`: elemento global `NFe`, tipo `TNFe`; inclui `leiauteNFe_v4.00.xsd`.
- `NFe/leiauteNFe_v4.00.xsd`: documento, serviços tipados e protocolo; inclui tipos básicos e importa XMLDSig.
- `NFe/tiposBasico_v4.00.xsd`: tipos escalares da NF-e.
- `NFe/DFeTiposBasicos_v1.00.xsd`: tipos RTC incluídos como schema sem `targetNamespace`.
- `NFe/xmldsig-core-schema_v1.01.xsd`: `ds:Signature`.
- `Evento/tiposBasico_v1.03.xsd`: tipos compartilhados dos detalhes de evento.
- `Evento/e110001_v1.00.xsd`: cancelamento de evento, não cancelamento da NF-e.
- `Evento/e110300_v1.00.xsd`: vinculação de transação de pagamento.
- `Evento/e412140_v1.00.xsd`: tributação do Simples Nacional pelo Fisco.

## Documento

`TNFe` ordena `infNFe`, `infNFeSupl?` e `ds:Signature`. Na NF-e 55 tradicional, impeça `infNFeSupl`. A exceção é o DANFE Simplificado Tipo 2 da NT 2026.002/2026.003, que possui regras próprias e não deve ser habilitado por acidente.

Dentro de `infNFe`, a sequência central é:

`ide`, `emit`, `avulsa?`, `dest?`, retirada/entrega, `autXML*`, `det` (1–990), `total`, `transp`, `cobr?`, `pag`, intermediador, informações adicionais e grupos especiais.

Os grupos de `ide`, `emit`, `dest`, `det` e vários tributos são tipos anônimos. Não cite nomes de classes da Unimake como se fossem tipos do XSD.

## Produto, imposto e totais

Em `det/prod`, observe especialmente:

- identificação, NCM/CEST, CFOP;
- unidade, quantidade, valor unitário e `vProd`;
- par opcional `vUnComLiq` + `vProdLiq`;
- unidade e quantidade tributáveis;
- frete, seguro, desconto, outras despesas e `indTot`;
- grupos específicos de importação, exportação, rastreio e segmentos.

`det/imposto` escolhe ramo ICMS ou ISSQN. ICMS escolhe exatamente um grupo CST/CSOSN aplicável, incluindo os grupos RTC presentes no pacote. PIS e COFINS também usam escolhas exclusivas.

O pacote contém:

- `IS` do tipo `TIS`;
- `IBSCBS` do tipo `TTribNFe`;
- `ICMSPrevistoPagtoAntecip`;
- `det/vItem`;
- `total/vProdLiqTot`, `ISTot`, `IBSCBSTot` e `vNFTot`;
- grupos de compra governamental, pagamento antecipado, débito e crédito.

O XSD não valida fórmulas, somatórios, condições fiscais nem datas de vigência.

## Restrições estruturais úteis

- A ordem de `xs:sequence` é obrigatória.
- `xs:choice` torna alternativas mutuamente exclusivas.
- `det`: 1–990.
- `NFref`: até 999 no XSD fornecido.
- `autXML`: até 10.
- `detPag`: 1–100.
- `dup`: até 120.
- `TEnviNFe/NFe`: até 50, embora o pacote não exponha o envelope como elemento global.
- Decimais usam ponto, sem sinal, agrupador ou notação científica.
- `TMod` aceita 55 e 65; o subsistema deve restringir 55.
- `cEAN` e `cEANTrib` aceitam vazio, `SEM GTIN` ou comprimentos previstos no pattern.
- CNPJ e chave são tipos textuais e podem conter letras conforme NT Conjunta 2025.001 e NT 2026.004.
- `nProt` aceita 15 ou 17 posições e `cStat`, 3 ou 4; não persista como número ou coluna fixa histórica.

Consulte os tipos simples exatos para escala e zero permitido. Muitos valores monetários são strings validadas por regex, não `xs:decimal`.

## Assinatura e protocolo

O schema exige `ds:Signature` no documento. `TNfeProc` combina `NFe` e `protNFe`; `TProtNFe/infProt` contém ambiente, aplicação, chave, recebimento, protocolo, digest, status e motivo.

Não implemente algoritmos de assinatura manualmente. Confirme a saída da Unimake.DFe contra o XMLDSig e o ambiente SEFAZ vigentes.

## Escopo do pacote

O ZIP oficial PL_010h v1.03, publicado em 13/11/2026, contém exatamente os mesmos nove XSDs deste diretório. Não se trata de falha de extração: é um pacote complementar das NTs RTC.

O Portal o associa à NT 2026.006 v1.00, apesar de a v1.01 ser o documento vigente. Isso é correto: a v1.00 criou `gPgtoVinc` e o evento 110300; a v1.01 alterou somente o cronograma, sem mudar XML. Da mesma forma, a NT 2026.008 v1.01 alterou texto e regras, mas não a estrutura dos campos já presentes.

Existem tipos como `TEnviNFe`, `TRetEnviNFe`, `TConsReciNFe` e `TRetConsReciNFe`, mas faltam elementos globais e schemas completos para autorização, consulta, inutilização, distribuição e processamento de eventos. Use os pacotes separados em `docs/ext/NFe/pacotes-oficiais/`.

O PL_010h valida o documento e três detalhes específicos; não prova que todos os envelopes operacionais estão corretos.
