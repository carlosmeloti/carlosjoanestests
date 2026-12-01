---
name: nfe55-danfe
description: Orienta geração, revisão e testes do DANFE tradicional e Simplificado Tipo 2 da NF-e modelo 55, incluindo RTC, impressão, chave, código de barras, QR Code excepcional e contingência. Use ao trabalhar com PDF, impressão ou documento auxiliar da NF-e 55.
---

# DANFE da NF-e 55

## Leitura obrigatória

1. Leia a skill `nfe-modelo-55`.
2. Leia [contexto-danfe.md](contexto-danfe.md).
3. Para impressão em contingência, leia também a skill `nfe55-sefaz-operacao`.

## Regras

- Gere o DANFE somente a partir do XML persistido e do protocolo aplicável.
- Não invente campo ausente no XML.
- DANFE não substitui XML autorizado.
- No DANFE tradicional, não use QR Code, CSC nem `infNFeSupl`.
- No DANFE Simplificado Tipo 2, aplique somente as condições da NT 2026.002/2026.003; esse recorte admite QR Code e `tpEmis=9`.
- Para CNPJ alfanumérico, aplique a alternância CODE-128C/CODE-128A definida pela NT Conjunta 2025.001.
- Use biblioteca de código de barras testada; não transcreva a tabela visual do PDF.
- Separe leiaute normal, homologação e contingência.
- Aplique a NT 2026.010 ao DANFE RTC a partir de sua vigência e revalide versões posteriores.

## Testes

- retrato, paisagem e múltiplas páginas;
- chave em blocos e leitura real do código;
- dados longos, muitos itens e informações complementares;
- impressão física nas dimensões mínimas;
- chave com CNPJ numérico e alfanumérico;
- DANFE tradicional e Tipo 2 como templates e regras separados;
- homologação e contingências suportadas;
- correspondência integral entre DANFE e XML.
