---
name: nfe55-xml-schema
description: Orienta geração, serialização, assinatura e validação do XML NF-e modelo 55 com PL_010h v1.03 e Unimake.DFe. Use ao trabalhar com tags, tipos, ordem, cardinalidade, RTC, assinatura, protocolo ou erros de schema da NF-e 55.
---

# XML e schemas da NF-e 55

## Leitura obrigatória

1. Leia a skill `nfe-modelo-55`.
2. Leia [contexto-schemas.md](contexto-schemas.md) e [contexto-leiaute-validacao.md](contexto-leiaute-validacao.md).
3. Abra o XSD exato do elemento alterado; o contexto é índice, não substituto do schema.

## Procedimento

1. Fixe `ide/mod=55` no domínio; `TMod` também aceita 65.
2. Monte o documento na ordem das `xs:sequence`.
3. Respeite `xs:choice`, cardinalidades, patterns e escalas decimais.
4. Não emita tag opcional vazia.
5. Trate CNPJ, chave, protocolo e código de status como texto nos tamanhos vigentes.
6. Diferencie NF-e tradicional de DANFE Simplificado Tipo 2 antes de validar `infNFeSupl`, `tpImp` e `tpEmis`.
7. Diferencie validação estrutural de regra SEFAZ e vigência de NT.
8. Use Unimake.DFe para serialização e assinatura; não monte XML ou XMLDSig por concatenação.
9. Assine a referência de `infNFe/@Id` e valide o XML assinado. `TNFe` exige `ds:Signature`, então o rascunho sem assinatura não passa no schema. A ordem deste corte é assinar o rascunho já gravado e só então validar. O conjunto é `docs/ext/NFe/PL_010h_v1.03/NFe`, a partir de `nfe_v4.00.xsd`, com `xmldsig-core-schema_v1.01.xsd`. Os XSD de evento não entram. A assinatura implementada usa `AssinaturaDigital` sobre `infNFe`, atributo `Id` e algoritmo `Sha1`. IBS, CBS e IS só são gravados com a política em vigor e o bloco completo; isso não calcula esses tributos. Pelas regras W34-10 e W34-20 da NT 2025.002-RTC, grava `IBSCBSTot` somente quando ao menos um item declara `IBSCBS`, pela soma dos campos já arredondados, inclusive zero. Não escolhe schema pela data de emissão.
10. Preserve XML assinado, retorno, protocolo e XML processado sem reconstrução posterior.
11. Não valide envelopes ou eventos completos apenas com o PL_010h.

## Provas exigidas

- XML real, não apenas objeto C#.
- Validação pelo conjunto correto de XSDs.
- Comparação de grupos e totais com a norma vigente.
- Testes negativos de ordem, choice, cardinalidade e pattern.
- Homologação separada da validação XSD.

Ao relatar uma conclusão, marque-a como comprovada pelo XSD, definida pelo MOC/NT ou inferida da biblioteca.
