---
name: Fase 2 XML NF-e
overview: Montar o XML não assinado da NF-e 55 tradicional a partir de um comando estável, usando a Unimake.DFe no módulo central, sem validar XSD, assinar ou chamar a SEFAZ.
todos:
  - id: comando-montador
    content: Criar o comando da NF-e 55 e o montador Unimake no módulo AcaiPos.NFe55, sem referência ao NfeCliente
    status: completed
  - id: chave-rascunho
    content: Gerar cNF e chave e gravar o XML não assinado na emissão já numerada
    status: completed
  - id: tradutor-cadastro
    content: Traduzir empresa, loja, cliente e produto para o comando, recusando dado fiscal ausente
    status: completed
  - id: testes-xml
    content: Provar o XML real nos CRT 1 e 3, a chave estável e a ausência de grupos do modelo 65
    status: completed
isProject: false
---

# Fase 2 — montagem do XML

A fase autorizada é só a montagem. Validação XSD, assinatura e persistência do XML assinado continuam na fase 3. Não há endpoint, tela, certificado nem chamada à SEFAZ.

## Corte

O montador vive em [src/AcaiPos.NFe55](src/AcaiPos.NFe55) e referencia `Unimake.DFe` `20261119.1651.11` diretamente. Não há referência a `NfeCliente`. A serialização sai da biblioteca; o XML não é concatenado.

A serialização desta fase foi provada no Windows, com XML real. A prova Linux da assinatura ocorreu depois, no Ubuntu 24.04, com o certificado gerado pelo teste.

O documento desta fase é a NF-e 55 tradicional:

- `mod` fixo 55, `tpImp` 1, `tpEmis` 1, `finNFe` 1;
- sem `infNFeSupl`, QR Code, CSC ou `tpEmis` 9;
- coleção de itens, cada um com o próprio grupo fiscal, entrada ou saída, com destinatário;
- o tradutor escolhe o grupo de ICMS, PIS e COFINS. O montador só escreve o grupo recebido. Alíquota não é inventada;
- CRT 4 passa por `RegrasCrt4NFe55` antes dessa escolha. CRT 1 e 4 recebem CSOSN; CRT 2 e 3 recebem CST;
- PIS e COFINS usam o CST do cadastro e a alíquota já gravada na empresa;
- IBS, CBS e IS não estão implementados como tributos completos. A política `PoliticaVigenciaReforma.Atual` nasce desligada. Fora de vigor, o grupo não sai no XML. Em vigor, IBS/CBS e IS só são escritos se o bloco estiver completo para o schema; incompleto falha. Não há `IBSCBSTot` nem escolha de schema pela data de emissão. `vProd` não recebe esses tributos. `vProdLiq` fica de fora enquanto a regra I11c-10 não tiver vigência.

Ficam para uma fatia posterior, com o mesmo montador: ICMS-ST, IPI, finalidades de crédito e débito, DANFE Simplificado Tipo 2, documentos referenciados e a matriz completa de CFOP.

## Contrato pensado para a tela

O comando é o contrato que a interface futura enviará. Ele traz natureza da operação, tipo, destino, presença, emitente, destinatário, a coleção de itens, os pagamentos e o transporte mínimo. CNPJ, chave e códigos fiscais permanecem texto.

O montador não lê cadastro nem aplica regra de NFC-e. `TradutorComandoNFe55` recebe `CadastroEmissaoNFe55` já montado e escolhe os grupos fiscais. Não lê `Empresa`, loja, cliente nem produto. Dado fiscal ausente interrompe a montagem.

Não há controller nesta fase. A fase 10 consome esse comando quando for autorizada.

## Ligação com a Fase 1

A montagem só ocorre para uma [EmissaoNFe55](src/AcaiPos.NFe55/EmissaoNFe55.cs) que já tenha número reservado. O `cNF` de 8 dígitos nasce de `RandomNumberGenerator`, recusa `00000000`, oito dígitos iguais e o número da nota completado com zeros. A chave de 44 posições, com DV módulo 11 e CNPJ alfanumérico, nasce aqui e não muda o número fiscal.

O XML não assinado, a chave, o `cNF`, o texto completo de `dhEmi` com offset e a identificação SHA-256 do comando mais o contexto de montagem são gravados na emissão como rascunho. Repetir o mesmo comando devolve esse rascunho. Outro comando na montagem comum é recusado. A substituição explícita, só enquanto a tentativa não foi transmitida, atualiza XML e identificação na mesma transação e conserva chave, `cNF` e `dhEmi`. Falha antes do commit não grava alteração parcial. A fase 3 assina esses bytes. O rascunho não é o artefato transmitido e não substitui o XML assinado.

Em homologação, o nome do destinatário usa o literal exigido pela regra vigente.

## Prova

Testes do módulo comparam o XML serializado: namespace, ordem de `ide`, `emit`, `dest`, `det`, `total`, `transp` e `pag`, modelo 55, CSOSN no CRT 1, CST no CRT 3, um, dois e cinco itens, e chave estável entre duas leituras do mesmo rascunho. A identificação muda quando muda dado fiscal, offset, vigência ou versão do contexto. O tradutor recusa NCM vazio e as combinações de CRT 4 fora da NT. A API prova a chave estável, a substituição e o rollback.

## Fora deste corte

XSD, assinatura, certificado, SEFAZ, DANFE, eventos, contingência e tela do Management.
