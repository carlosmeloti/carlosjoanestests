---
name: Envio XML NFC-e
overview: Subir o XML das NFC-e novas no mesmo ciclo de saída do PDV, num item próprio da fila. A venda, o caixa e o estoque continuam no lote de hoje, sem o XML.
todos:
  - id: fila-pdv
    content: Enfileirar DocumentoFiscal na emissão, na confirmação da contingência e no cancelamento, e montar o corpo no ciclo de saída
    status: completed
  - id: api-mysql
    content: Aceitar o documento no POST /api/lotes e gravar a tabela DocumentosFiscais no MySQL
    status: completed
  - id: testes-docs
    content: Cobrir aceite, substituição e lote de venda intacto; atualizar o fluxo 02 e as regras
    status: completed
isProject: false
---

# Envio do XML da NFC-e no sincronismo

Sim. É viável e não mexe no caminho que já aceita venda, caixa e estoque, desde que o XML não entre em `VendaLote`.

O ciclo de 30 s já manda um `POST /api/lotes` por operação pendente em [`SincronizadorFila`](src/AcaiPos.Infrastructure/Sync/SincronizadorFila.cs). A NFC-e nasce em [`DocumentoFiscal`](src/AcaiPos.Domain/Entities/DocumentoFiscal.cs) no SQLite, com `Xml` e `XmlEvento`, e hoje não é enfileirada. O [`MontadorLote.DeVenda`](src/AcaiPos.Application/Sync/MontadorLote.cs) não lê esse documento.

Colocar o XML dentro da venda acoplaria o aceite da venda (e o delta de estoque) ao tamanho e à validade do XML. Contingência e cancelamento atualizam o documento depois, sem reenviar a venda. Um 400 ou um timeout de 20 s nesse corpo recusaria a venda inteira.

O corte seguro é um agregado novo, `DocumentoFiscal`, na mesma fila e no mesmo `POST /api/lotes`, com o corpo só do documento. Falha desse POST marca só essa operação. A venda já aceita permanece aceita.

```mermaid
flowchart LR
  venda[SyncOperation Sale]
  doc[SyncOperation DocumentoFiscal]
  api["POST /api/lotes"]
  mysql[(MySQL)]
  venda --> api
  doc --> api
  api --> mysql
```

Não há varredura do que já está no SQLite. Só o que for gravado depois desta função entra na fila. Rejeitada não sobe: não é documento para consulta. Sobe autorizada, contingência e o evento de cancelamento. Quando a contingência vira autorizada, o mesmo `Id` sobe de novo e substitui o XML remoto.

## PDV

- Novo valor em [`SyncAggregateType`](src/AcaiPos.Domain/Enums/SyncAggregateType.cs). A fila local já guarda o tipo como inteiro; o SQLite do caixa não precisa de migração.
- `SyncOutbox.Enqueue` nos pontos em que o XML passa a existir ou muda: [`PersistirVendaAsync`](src/AcaiPos.Application/Services/Services.cs), documento autorizado sem venda, [`TransmitirPendentesAsync`](src/AcaiPos.Application/Services/NfceService.cs) / `TransmitirDocumentoAsync` ao confirmar, e `Cancelar` / `CancelarSemTransmissao`.
- [`MontadorLote`](src/AcaiPos.Application/Sync/MontadorLote.cs) ganha o documento numa lista nova de [`CorpoLote`](src/AcaiPos.Application/Sync/CorpoLote.cs). Campos: id, `SaleId`, loja e terminal da inscrição, série, número, chave, status, protocolos, `Xml`, `XmlEvento` e as datas. Sem certificado e sem CSC.
- [`SincronizadorFila.MontarAsync`](src/AcaiPos.Infrastructure/Sync/SincronizadorFila.cs) e `MarcarAgregadoAsync` passam a tratar esse tipo. `DocumentoFiscal` já é `AuditableEntity`, então `MarkSynced` / falha seguem o padrão da venda.

## API

- A mesma lista no [`LoteRequest`](src/AcaiPos.Api/Dtos/LoteDtos.cs). [`LoteService.Validar`](src/AcaiPos.Api/Services/LoteService.cs) deixa de chamar "Lote vazio" quando só há documento, exige loja e terminal do token, e exige XML. Upsert pelo `Id`, sem chave estrangeira para `Sales`: o documento pode chegar antes da venda.
- Tabela `DocumentosFiscais` no MySQL (e no SQLite dos testes), no mesmo estilo de [`CatalogoSchema.GarantirAsync`](src/AcaiPos.Api/Persistence/CatalogoSchema.cs), chamada no startup ao lado de `EnsureCreated`. `Xml` e `XmlEvento` em texto longo. O modelo entra em [`CentralDbContext`](src/AcaiPos.Api/Persistence/CentralDbContext.cs).

A API sobe antes do PDV. Um lote só de documento, contra uma API antiga, volta 400 "Lote vazio" e a operação fica em erro, sem retry. O lote da venda não muda e continua sendo aceito.

## Fora deste corte

Consulta e download ficam para depois. Este trabalho só deixa a linha no banco remoto. Não há endpoint novo de leitura.

## Testes e docs

- Teste de API em [`LoteTests`](tests/AcaiPos.Api.Tests/LoteTests.cs): documento aceito, segundo envio substitui o XML, lote de outra loja recusado, e um lote de venda atual continua 200 sem XML.
- Montagem do corpo no teste de [`MontadorLote`](tests/AcaiPos.Domain.Tests/MontadorLoteTests.cs).
- Atualizar [`docs/fluxos/02-sincronizacao-pdv.md`](docs/fluxos/02-sincronizacao-pdv.md), [`.cursor/rules/sincronizacao.mdc`](.cursor/rules/sincronizacao.mdc) e a frase do NFC-e em [`.cursor/rules/acai-pos.mdc`](.cursor/rules/acai-pos.mdc): o emissor continua no terminal; o XML do documento sobe na fila, fora do corpo da venda.