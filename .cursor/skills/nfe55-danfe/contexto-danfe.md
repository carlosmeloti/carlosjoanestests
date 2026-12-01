# Contexto do DANFE modelo 55

Fontes:

- `docs/ext/NFe/manuais/ANEXO II -Manual EspecificaçõesTécnicas - Danfe-Código-Barras.pdf`;
- `docs/ext/NFe/normativos/NT-2026.010-v1.00-DANFE-RTC.pdf`;
- `docs/ext/NFe/normativos/NT-2026.002-v1.11-DANFE-Simplificado-Tipo-2.pdf`;
- `docs/ext/NFe/normativos/NT-2026.003-v1.00-DANFE-Simplificado-Tipo-2.pdf`;
- `docs/ext/NFe/normativos/NT-Conjunta-DFe-2025.001-v1.00-CNPJ-Alfanumerico.pdf`.

Documento: MOC 7.0, Anexo II, versão 7.00. A capa indica outubro de 2020 e o controle registra publicação em novembro de 2020.

## Natureza

- DANFE é representação auxiliar da NF-e; não substitui o XML autorizado.
- Acompanha mercadoria, auxilia consulta e pode comprovar entrega.
- Campos impressos devem derivar do XML.
- Em homologação, use a expressão sem valor fiscal exigida.

## Formato histórico

- Papel de A4 a Ofício II, retrato ou paisagem.
- Papel jornal não é permitido.
- Margens entre 0,2 e 0,8 cm.
- Fontes e tamanhos mínimos constam nas seções 3.4 e seguintes do manual.
- Folhas adicionais repetem identificação, número/série, chave e código de barras.
- A chave é impressa em 11 blocos de quatro posições.

Consulte o PDF para dimensões e posicionamentos exatos antes de implementar o template.

## Código de barras tradicional

- Chave totalmente numérica: CODE-128C.
- Chave com CNPJ alfanumérico: alternância entre CODE-128C e CODE-128A conforme a NT Conjunta 2025.001.
- Conteúdo principal: chave de acesso com 44 posições.
- Dígito da simbologia: módulo 103.
- Altura mínima histórica: 0,8 cm.
- Largura mínima histórica: 6 cm em impressão não impacto e 11,5 cm em impressão de impacto.
- Módulo mínimo histórico: 0,02 cm.

A tabela gráfica extraída do PDF pode sofrer corrupção por OCR. Use biblioteca validada e teste com leitor físico.

## Contingência

FS/FS-DA pode exigir segundo código de 36 caracteres e expressões específicas. SVC, EPEC e FS-DA possuem regras de impressão diferentes. Consulte o Anexo III e a fonte vigente antes de renderizar.

## DANFE RTC

A NT 2026.010 v1.00 foi publicada em 01/10/2026 e marca `01/12/2026` como implantação em produção. A coluna de teste não informa data e a NT não declara essa data como início de obrigatoriedade universal. Ela é exclusiva do modelo 55 e acrescenta:

- bloco totalizador de IBS, CBS e IS;
- CRT no quadro do emitente;
- classificação tributária, bases, alíquotas e valores RTC por item.

Ela altera representação gráfica, não cria tags XML, schema ou regras de autorização. A conformidade do DANFE continua exigida pelo Ajuste SINIEF 07/05, mas disponibilidade em produção e obrigatoriedade universal não são conceitos equivalentes. Revalide atos aplicáveis ao emitente e à operação.

## DANFE Simplificado Tipo 2

A NT 2026.002 permite `tpImp=6` para NF-e 55 em operação que normalmente seria acobertada por NFC-e. A NT 2026.003 define o documento auxiliar.

Esse fluxo especial:

- admite QR Code e informações suplementares;
- admite contingência offline `tpEmis=9`;
- possui restrições próprias de destinatário, referência, produtos, tributos, transporte e cobrança;
- não deve ser tratado como opção visual do DANFE tradicional.

Parte do Tipo 2 está em produção desde 03/08/2026; regras I08-180, BA02-35 e VC02-40 foram postergadas para 14/12/2026.

## Proibições do DANFE tradicional

- Não gerar QR Code.
- Não usar CSC.
- Não gerar `infNFeSupl`.
- Não aplicar leiaute DANFE NFC-e.

Essas proibições não eliminam a exceção normativa do Tipo 2. O fato de uma tag existir no XML não determina automaticamente sua posição no DANFE.
