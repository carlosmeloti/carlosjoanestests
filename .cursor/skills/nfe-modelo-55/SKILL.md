---
name: nfe-modelo-55
description: Orienta análise, arquitetura, implementação e validação do emissor independente de NF-e modelo 55 na API central do Exímio, incluindo CRT 1 a 4, RTC, Unimake.DFe, SEFAZ, DANFE e contingência. Use em qualquer trabalho sobre emissão, XML, tributação, eventos ou operação de NF-e 55.
---

# NF-e modelo 55 no AcaiPos

## Antes de trabalhar

1. Leia `docs/ext/NFe/NFE_Modelo55_SPEC.md`.
2. Leia [indice-documental.md](indice-documental.md), [vigencia-2026.md](vigencia-2026.md), [contexto-arquitetura.md](contexto-arquitetura.md), [fontes-normativas.md](fontes-normativas.md) e [contexto-fiscal.md](contexto-fiscal.md).
3. Carregue a skill especializada conforme o recorte:
   - XML, XSD, assinatura ou leiaute: `nfe55-xml-schema`;
   - autorização, protocolo, eventos ou contingência: `nfe55-sefaz-operacao`;
   - DANFE ou código de barras: `nfe55-danfe`.
4. Leia a fonte original citada pelo contexto antes de concluir uma regra fiscal.
5. Registre modelo, operação, UF, ambiente, data, CRT e finalidade analisados.

## Limites obrigatórios

- A arquitetura aprovada está em `docs/ext/NFe/ARQUITETURA_NFE55.md`. A API central emite; o Management apenas consome a API.
- Não reutilize arquitetura, serviços, classes de negócio nem fluxos do emissor NFC-e do PDV.
- O emissor NFC-e existente deve permanecer intacto. O PFX da NFC-e continua no caixa.
- Use Unimake.DFe como componente tecnológico, sem criar dependência com `NfeCliente`. O módulo da NF-e 55 é `src/AcaiPos.NFe55`.
- O A1 da NF-e 55 fica cifrado na central, com a chave de criptografia fora do MySQL.
- A Fase 1 cobre modelo, numeração, tentativa e bloqueio. A Fase 2 monta o XML não assinado. A Fase 3 valida o XML assinado no PL_010h e o persiste. A Fase 4 transmitiu em homologação, com `indSinc=1`, recibo para `103` e `105` e consulta pela chave só sem `nRec`, provada com canal falso. No Ubuntu, a SVRS autorizou a primeira NF-e 55 do Exímio (`cStat` 100, protocolo `315260000181300`). O TLS real do `NFeStatusServico` passou no Ubuntu (`cStat` 107) e falhou no Windows. DANFE, eventos e contingência exigem autorização própria.
- Não confunda emissão de NF-e com o recebimento de XML de compra descrito em `docs/fluxos/05-entrada-nfe.md`.

## Método

1. Separe evidência em três camadas:
   - estrutura comprovada pelo XSD;
   - regra de negócio do MOC/NT;
   - comportamento observado em homologação.
2. Em divergências, não escolha silenciosamente: cite versão, seção, campo, regra, exceção e cronograma.
3. Não use os manuais de 2020 para fechar regras de RTC, CRT 4, serviços ou tabelas vigentes.
4. Revalide documentos marcados como futuros ou em implantação quando a data da tarefa ultrapassar o marco registrado.
5. Valide regras de negócio antes de reservar número fiscal.
6. Teste serialização, assinatura, XSD, regras SEFAZ e homologação como provas distintas.
7. Preserve XML assinado, respostas, protocolos e documento processado para rastreabilidade.

## Validação mínima

- Modelo fixo 55 e ausência de grupos do 65, salvo a exceção expressa do DANFE Simplificado Tipo 2.
- CRT 1/4 com CSOSN e CRT 2/3 com CST, conforme norma vigente.
- Operações de entrada/saída, destinos e finalidades suportadas.
- ICMS, PIS e COFINS do perfil já montado. ICMS-ST e IPI não estão implementados. IBS, CBS e IS só saem no XML quando a política está em vigor e o bloco está completo para o schema. Isso é montagem estrutural, não o cálculo desses tributos. Pelas regras W34-10 e W34-20 da NT 2025.002-RTC, `IBSCBSTot` sai quando ao menos um item declara `IBSCBS`, somando os campos já arredondados, inclusive zero. Sem declaração em todos os itens, o total não sai.
- Desconto, frete, seguro, outras despesas e arredondamento.
- `vProd`, valores líquidos, total fiscal, cobrança e pagamento sem dupla soma.
- Homologação e produção nas datas de vigência.
- CNPJ numérico e alfanumérico, sem conversão para tipo numérico.
- Protocolos de 15 e 17 posições e `cStat` de 3 ou 4 posições.
- DANFE tradicional separado do DANFE Simplificado Tipo 2.
- Idempotência, numeração, timeout e resposta desconhecida.
- XML real gerado pela versão adotada da Unimake.DFe.

Não trate XML válido, XML autorizado ou schema isolado como prova única de conformidade.

