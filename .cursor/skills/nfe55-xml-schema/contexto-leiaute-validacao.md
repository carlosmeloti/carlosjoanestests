# Contexto do MOC — leiaute e validação

Fonte: `docs/ext/NFe/manuais/ANEXO I - Leiaute e Regra de Validação - NF-e e NFC-e.pdf`.

Documento histórico: MOC 7.0, Anexo I, capa “Versão 7.00 – Novembro de 2020”; o controle interno registra revisão 7.03, outubro de 2020. Sempre confronte com NTs posteriores.

## Recorte do modelo 55

- `mod=55`.
- Admite entrada e saída, destino interno, interestadual e exterior.
- Finalidades históricas: normal, complementar, ajuste e devolução. A NT 2025.002 acrescenta crédito e débito.
- Destinatário, documentos referenciados, transporte, cobrança, duplicatas e tributos próprios do 55 não devem herdar restrições do 65.
- Na NF-e 55 tradicional, não gere QR Code, CSC, `infNFeSupl` nem `tpEmis=9`.
- A NT 2026.002 cria uma exceção fechada para NF-e 55 com DANFE Simplificado Tipo 2 (`tpImp=6`), em operação que normalmente seria NFC-e. Só esse fluxo admite as estruturas suplementares e `tpEmis=9`.

## Formação e preenchimento

- `infNFe/@Id` é `NFe` seguido da chave.
- A chave possui 44 posições e DV módulo 11. O trecho do CNPJ pode ser alfanumérico.
- Use UTF-8 e o namespace oficial, sem tags opcionais vazias.
- Valores não usam separador de milhar e usam ponto decimal.
- `cNF` deve respeitar tamanho e regras de aleatoriedade vigentes.
- Numeração e série compõem a unicidade fiscal; mudar `cNF` não evita duplicidade.
- Em homologação, aplique o literal de destinatário exigido pela regra vigente.

## Validações semânticas

Valide antes da numeração:

- emitente, destinatário, endereços, IE e municípios;
- ambiente, UF, modelo, finalidade e presença;
- coerência entre `tpNF`, `idDest` e CFOP;
- NCM, GTIN/`SEM GTIN`, CEST e benefício fiscal;
- CRT versus CST/CSOSN;
- documentos referenciados;
- tributos e arredondamento por item;
- totais, cobrança, parcelas, pagamentos e troco;
- transporte, retirada e entrega.

A fórmula histórica de `vNF` do manual não contempla a RTC atual. Não a copie sem confrontar as NTs e o schema fornecido.

## Divergências conhecidas

- O manual histórico menciona até 500 documentos referenciados; o XSD fornecido permite 999. Registre a divergência e consulte a regra vigente antes de definir o limite de negócio.
- O manual de 2020 não cobre CRT 4 nem os grupos RTC presentes no PL_010h v1.03.
- O manual de 2020 não cobre CNPJ alfanumérico, finalidades crédito/débito nem DANFE Simplificado Tipo 2.
- Comentários desatualizados do schema/manual não substituem cardinalidade estrutural nem regras atuais.

## Provas

Um erro XSD pode rejeitar o lote inteiro. Ainda assim, XSD válido não comprova tabelas externas, fórmulas, coerência fiscal, vigência ou autorização. Mantenha testes distintos para:

1. domínio;
2. serialização;
3. XSD;
4. regras de validação;
5. assinatura;
6. homologação.
