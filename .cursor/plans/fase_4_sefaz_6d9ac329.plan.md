---
name: Fase 4 SEFAZ
overview: Transmitir a NF-e 55 já assinada em homologação com indSinc=1, aceitando retorno assíncrono por recibo e usando a consulta pela chave só quando a comunicação falhar sem comprovante de recepção. A prova automática usa um canal falso; a chamada TLS real continua dependendo do A1 da ICP-Brasil.
todos:
  - id: canal
    content: Criar o canal com autorização, consulta de recibo e consulta pela chave, incluindo nRec e tMed
    status: completed
  - id: estados
    content: Gravar autorização, rejeição, denegação, aguardo com recibo e resultado desconhecido
    status: completed
  - id: transmissao
    content: Encaminhar 103 e 105 ao recibo, 104 ao protocolo interno, e a falha sem nRec à consulta pela chave
    status: completed
  - id: provas
    content: Provar 103, 105 e 104, o intervalo do recibo, a consulta 217 sem reenvio, e a recusa de produção
    status: completed
  - id: doc
    content: Registrar o corte da Fase 4 na arquitetura e na skill
    status: completed
isProject: false
---

# Fase 4 — transmissão em homologação

A API central transmite o XML assinado que já está na tentativa. O envio pede `indSinc=1`, com uma NF-e. A autorizadora pode mesmo assim responder em duas etapas. Não há controller, worker hospedado, DANFE, evento nem contingência. `NfeCliente` não é referenciado. Produção é recusada neste corte. A chamada TLS real continua fora desta execução e espera o A1 da ICP-Brasil.

Há dois serviços de consulta, com motivos diferentes:

- `NFeRetAutorizacao` consulta o recibo (`nRec`) enquanto o lote foi recebido e ainda não tem resultado definitivo.
- `NFeConsultaProtocolo` consulta a chave somente quando a comunicação falhou e não há recibo. Serve para descobrir se a SEFAZ chegou a receber o XML.

## Fluxo

1. A tentativa precisa estar assinada. `Assumir` grava `EmProcessamento` e confirma a transação antes de qualquer chamada.
2. O certificado abre em memória e segue em `Configuracao.CertificadoDigital`. Nada de PFX em disco.
3. O canal envia o `XmlAssinado` já gravado por `Unimake.Business.DFe.Servicos.NFe.Autorizacao`.
4. A resposta e o estado são gravados na mesma transação. `cStat`, `nProt` e `nRec` ficam como texto.
5. Se o envelope vier `103`, persiste o `nRec` e o `tMed` e a tentativa fica `AguardandoConfirmacao`. Não consulta a chave.
6. A consulta seguinte usa `Unimake.Business.DFe.Servicos.NFe.RetAutorizacao` com esse `nRec`. Ela só ocorre depois do intervalo. `105` mantém o aguardo e o mesmo recibo. `104` é lido pelo protocolo interno.
7. Falha de comunicação sem `nRec` marca `Desconhecida`. A recuperação dessa situação é `ConsultaProtocolo` pela chave. Se já existir `nRec`, a falha de uma consulta de recibo não troca o caminho: continua `AguardandoConfirmacao` e a próxima consulta continua sendo pelo recibo.
8. `217` é registrado e não dispara autorização de novo.

```mermaid
flowchart TD
    assinada[XmlAssinado] --> posse[Assumir e commit]
    posse --> envio[Autorizacao indSinc 1]
    envio --> definitivo[Resultado definitivo]
    envio --> recibo103[cStat 103 com nRec]
    envio --> falha[Falha sem nRec]
    recibo103 --> espera[Aguarda tMed]
    espera --> retAut[NFeRetAutorizacao]
    retAut --> recibo105[cStat 105]
    retAut --> definitivo
    recibo105 --> espera
    falha --> chave[NFeConsultaProtocolo]
    chave --> definitivo
    chave --> c217[cStat 217 sem reenvio]
```

## Retornos

- `104` significa lote processado. O resultado da nota é o `cStat` e o `nProt` do protocolo interno, não o `104` do envelope.
- Protocolo interno `100` ou `150`, com `nProt` de 15 ou 17 posições, autoriza a tentativa e passa a emissão a `Autorizado`.
- Protocolo interno `110`, `301`, `302` ou `303` denega. A emissão já tem `Denegado`. A tentativa ganha `Denegada = 6`.
- Os demais `cStat` do protocolo interno rejeitam. A emissão vai a `Rejeitado`. O número não volta à sequência e não há novo envio.
- Um retorno de autorização que já chegue como `100` ou `150` com `nProt` também é definitivo, sem consulta de recibo.
- `103` não é resultado da nota. Exige `nRec`. O `tMed` do `infRec`, em segundos, define a espera mínima até `NFeRetAutorizacao`. Sem `tMed`, vale uma espera mínima configurada. A consulta feita antes do prazo é recusada e não chama a SEFAZ.
- `105` também não é resultado da nota. A tentativa permanece `AguardandoConfirmacao`, conserva o `nRec` e só aceita outra consulta de recibo depois de um novo intervalo `tMed`. Não consulta a chave e não reenvia o XML.
- Timeout ou exceção de rede na autorização, antes de existir `nRec`, usam `RegistrarAusenciaDeResposta`.

## Consulta pela chave e 217

`NFeConsultaProtocolo` só é chamado quando a situação é `Desconhecida` e não há `nRec`.

- Protocolo de autorização, rejeição ou denegação encontrado segue as mesmas regras do resultado definitivo.
- `217` significa que a chave não consta na base naquele instante. A consulta é gravada e a tentativa continua `Desconhecida`.
- `217` não autoriza retransmissão. Este corte não possui reenvio automático nem operação que chame `Autorizacao` de novo por causa desse código.
- Um reenvio futuro, se a recuperação vier a ter um, será explícito e exigirá ausência de `nRec`, ausência de resultado definitivo, último `cStat` `217` e intervalo já cumprido desde a falha e desde essa consulta. Nada disso entra na Fase 4.

## Arquivos

- Novo canal em [src/AcaiPos.NFe55](src/AcaiPos.NFe55): `ICanalSefazNFe55` com autorização, consulta de recibo e consulta de chave. O retorno leva `cStat`, `xMotivo`, `nProt`, `nRec`, `tMed` e os XMLs. A implementação Unimake usa `TipoDFe.NFe`, `TipoEmissao.Normal`, sem CSC, sem QR e sem `tpEmis=9`.
- Métodos de resultado em [src/AcaiPos.NFe55/TentativaEmissaoNFe55.cs](src/AcaiPos.NFe55/TentativaEmissaoNFe55.cs) e a passagem correspondente em [src/AcaiPos.NFe55/EmissaoNFe55.cs](src/AcaiPos.NFe55/EmissaoNFe55.cs), somente a partir de `Assinado`.
- [src/AcaiPos.Api/NFe55/TransmissaoNFe55.cs](src/AcaiPos.Api/NFe55/TransmissaoNFe55.cs) orquestra posse, envio, consulta de recibo, consulta de chave e gravação. Reusa [src/AcaiPos.Api/NFe55/CustodiaCertificadoNFe55.cs](src/AcaiPos.Api/NFe55/CustodiaCertificadoNFe55.cs). O relógio é injetado para o teste do intervalo.
- Colunas da tentativa em [src/AcaiPos.Api/Persistence/NFe55Schema.cs](src/AcaiPos.Api/Persistence/NFe55Schema.cs) e no mapeamento de [src/AcaiPos.Api/Persistence/CentralDbContext.cs](src/AcaiPos.Api/Persistence/CentralDbContext.cs): `CStat`, `XMotivo`, `NProt`, `NRec`, `TMedSegundos`, `XmlRetorno`, `XmlProc`. Sem pasta `Migrations`.
- Testes em `tests/AcaiPos.Api.Tests/TransmissaoNFe55Tests.cs`, com canal falso. Além de autorização direta, rejeição, denegação, falha de rede, recusa de produção e rollback, entram dois fluxos obrigatórios: `103`, depois `105`, depois `104` com protocolo interno, sem consulta pela chave e sem consulta de recibo antes do `tMed`; e consulta pela chave retornando `217`, sem nova autorização.
- Atualizar o estado da Fase 4 em [docs/ext/NFe/ARQUITETURA_NFE55.md](docs/ext/NFe/ARQUITETURA_NFE55.md) e a linha correspondente da skill `nfe-modelo-55`.
