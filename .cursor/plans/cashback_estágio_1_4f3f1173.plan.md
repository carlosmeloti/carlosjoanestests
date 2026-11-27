---
name: Cashback estágio 1
overview: Implantar o cashback próprio com a API central como única autoridade da carteira, concessão idempotente quando a venda sobe no lote, e resgate somente com reserva online antes de gravar a venda no caixa.
todos:
  - id: dominio-schema
    content: Entidades, modo fiscal do programa, colunas da venda, forma tPag 19, CashbackSchema e permissões
    status: completed
  - id: concessao-lote
    content: ConciliarVenda idempotente no upsert do lote, com pendência que não recusa a venda
    status: completed
  - id: resgate-expiracao
    content: Consulta, simulação, reserva, confirmação, cancelamento e worker de vencimento
    status: completed
  - id: estorno
    content: "Cancelamento integral: estorno do crédito, restauração do resgate e devedor"
    status: completed
  - id: pdv
    content: Saldo, reserva e aplicação do cashback no caixa conforme o modo fiscal, com confirmação após gravar
    status: completed
  - id: gestao
    content: Telas de programa, carteira, ajuste e indicadores no Management
    status: completed
  - id: testes-docs
    content: Testes de domínio e API, fluxo 04-cashback e invariante na regra do repositório
    status: completed
isProject: false
---

# Fidelização por cashback

O caixa continua offline-first: a venda nasce e conclui no SQLite. A carteira não mora no caixa. A API é a autoridade do saldo, da regra e do resgate. Hub, pré-venda, Contador e Softaway.Api ficam de fora. Pedido e orçamento não geram crédito; o crédito nasce quando a venda concluída chega na central.

## O que o documento assume e o código não é

- O PDV é WPF em [src/AcaiPos.Desktop](src/AcaiPos.Desktop), não MAUI. O administrativo é o MAUI [src/AcaiPos.Management](src/AcaiPos.Management), hoje com login, menu de amostra e a única tela real de Usuários.
- Não existe devolução parcial. O único estorno de venda é o cancelamento integral (`Sale.Cancel`), reenviado no mesmo `Id` por `POST /api/lotes`.
- Não há worker na API. Expiração e reserva vencida serão o primeiro `BackgroundService`.
- Não há notificação a cliente. Isso fica fora do núcleo.
- Uma instalação da API é uma empresa. `Cliente.EmpresaId` é coluna sombra. O `StoreId` da venda no lote já é o `InscricoesTerminais.LojaId`, não o `Stores.Id` do SQLite ([MontadorLote.DeVenda](src/AcaiPos.Application/Sync/MontadorLote.cs)).
- `CpfConsumidor` é dado da NFC-e. Não identifica o participante. Sem `ClienteId` não há crédito e não há cadastro automático.
- `AuditEntry` é trilha local do caixa. Na central, a trilha é o próprio lançamento.

## Decisões recomendadas

1. **Carteira por cliente e empresa**, compartilhada entre as lojas. Cada lançamento guarda a loja da inscrição. Sem seletor de escopo neste estágio.
2. **Uma regra vigente.** Trocar a regra encerra a anterior. O crédito guarda o percentual, a base e o vencimento daquele momento. Regra nova não reescreve crédito antigo.
3. **Base elegível** = `max(0, Subtotal - DiscountAmount - valor de cashback da venda)`. `DiscountAmount` continua sendo só o desconto comercial de cabeçalho. Desconto de item já está no `Subtotal`. Não há frete. Acréscimo fica de fora. A fórmula vale nos dois modos fiscais: no pagamento o cashback ainda está no `Total`; no desconto ele já saiu do `Total`, e por isso não se subtrai de novo. Arredondamento comercial: `MidpointRounding.AwayFromZero` em 2 casas, alinhado ao XML da NFC-e. Abaixo de R$ 0,01 não gera crédito.
4. **O programa escolhe o tratamento fiscal do resgate**, um por empresa. O operador não escolhe no caixa. O padrão é compor o total. A venda guarda o modo vigente na reserva; mudar a configuração depois não reescreve nota nem crédito já emitidos. A carteira é a mesma nos dois modos.
   - **Compõe o total da nota.** Forma fixa `FormaPagamento.IdCashback` (`…0005`), `CodigoTpag` `19` (programa de fidelidade, cashback, crédito virtual), sem troco. O `Total` não diminui. O `detPag` leva esse valor junto com o restante. A comissão segue sobre `Sale.Total`. A reserva vai em `Payment.ExternalReference` (já cabe 120). O PIX continua usando o mesmo campo em outra linha.
   - **Abate como desconto.** O valor não vira pagamento. `Sale.CashbackValor` entra no total (`Subtotal - DiscountAmount - CashbackValor + SurchargeAmount`) e a NFC-e soma esse valor ao desconto rateado por [NfceService.Ratear](src/AcaiPos.Application/Services/NfceService.cs), junto com o desconto comercial, no `vDesc`. `Sale.CashbackReservaId` guarda a reserva, porque não há linha de pagamento. Esse abatimento não passa por `venda.desconto` nem se mistura ao desconto digitado pelo operador. `vNF`, imposto e comissão ficam sobre o total já abatido.
5. **Resgate só online, antes de `Sale.Complete`.** Sem API, a venda segue sem cashback. A API não confirma saldo local.
6. **Reserva de 2 horas**, não 15 minutos. O ciclo de sync é de 30 s, mas a venda pode ficar na fila se a rede cair depois de gravada. O caixa cancela a reserva ao remover o cashback. Depois de `PersistirVendaAsync`, chama `confirmar` na hora. O lote confirma de novo, pela mesma chave, se o POST direto falhou.
7. **Lote nunca é recusado por falha de cashback.** `ConciliarVenda` roda na mesma transação de [LoteService.UpsertVendaAsync](src/AcaiPos.Api/Services/LoteService.cs). Inelegível é silêncio. Erro inesperado grava pendência e a venda segue. Reenvio do mesmo `Id` não gera segundo crédito: a chave `concessao:{vendaId}` é única.
8. **Cancelamento com saldo já gasto não fica negativo.** Estorna o que ainda está aberto no crédito daquela venda. O que o cliente já usou vira `Devedor` na carteira. Com devedor, não há resgate novo. A próxima concessão quita o devedor antes de liberar saldo. O cancelamento da venda, que já ocorreu no caixa, não é desfeito.
9. **Cancelamento de venda que usou cashback devolve o valor às parcelas originais**, com o vencimento original. Parcela já vencida entra e expira no mesmo passo, sem prazo novo.
10. **Devolução parcial não entra.** Não há documento de devolução. A fórmula fica registrada para o dia em que existir: `min(saldo do crédito, round(base devolvida × percentual gravado / 100, 2))`.
11. **Programa desligado** para novas concessões e mantém resgate do saldo já disponível. Um bloqueio explícito (`BloquearResgate`), só de administrador, corta também o resgate.
12. **Prazo de liberação** em dias, padrão 0. Validade em dias a partir da liberação, obrigatória na regra (sugestão de tela: 90). Crédito pendente não resgata.
13. **Expiração** na leitura da carteira e no resgate, e também no worker. Fora do ambiente `Testing`, para o teste chamar o método direto. Chave `expira:{creditoId}` e `libera:{creditoId}`.
14. **Produtos e categorias** ficam todos elegíveis. Sem filtro neste estágio.
15. **Os dois tratamentos fiscais entram neste estágio.** As telas dizem "compõe o total da nota" e "abate como desconto". A consequência tributária de cada um fica para a assessoria; o sistema não apresenta o desconto como garantia de ausência de imposto. O `tPag` `05` (crédito loja) não é usado.

## Concorrência e saldos

Saldos da carteira (`Pendente`, `Disponivel`, `Reservado`, `Devedor`) só mudam no mesmo commit dos lançamentos. O resgate faz um `UPDATE` condicional: `Disponivel >= valor` e `Devedor = 0`. Zero linhas é recusa. Em MySQL isso trava a linha. O consumo é FIFO pelo vencimento, gravado em alocações da reserva, para a liberação devolver à mesma parcela.

O crédito operacional (`CashbackCredito`) guarda o saldo em aberto. O histórico (`CashbackLancamento`) é só insert. Estorno não edita o lançamento original.

```mermaid
sequenceDiagram
    participant Caixa
    participant Api
    participant Lote
    Caixa->>Api: Reserva com chave
    Api-->>Caixa: Valor aprovado e reserva
    Caixa->>Caixa: Aplica pagamento ou desconto e Complete local
    Caixa->>Api: Confirmar reserva com vendaId
    Caixa->>Lote: POST venda no ciclo de 30s
    Lote->>Api: ConciliarVenda idempotente
    Api->>Api: Confirma reserva se ainda aberta e concede credito
```

## Modelo na central

Entidades em [src/AcaiPos.Domain](src/AcaiPos.Domain). Mapa em [CentralDbContext](src/AcaiPos.Api/Persistence/CentralDbContext.cs). Tabela nova em banco já existente por `CashbackSchema.GarantirAsync` (SQLite e MySQL), chamado em [Program.cs](src/AcaiPos.Api/Program.cs) depois do `EnsureCreated`, no mesmo padrão de [EmpresaSchema](src/AcaiPos.Api/Persistence/EmpresaSchema.cs).

- `CashbackPrograma`: um por `EmpresaId`. Nome, ativo, `BloquearResgate`, `TratamentoFiscal` (`Pagamento` ou `Desconto`).
- `CashbackRegra`: percentual, mínimo da compra, teto por venda, dias para liberar, dias de validade, percentual máximo de resgate, mínimo para resgatar, vigência. No máximo uma vigente.
- `CashbackCarteira`: única em (`EmpresaId`, `ClienteId`).
- `CashbackCredito`: um por venda concedida. Saldo, `LiberarEm`, `VenceEm`, fotos da regra e da base, loja.
- `CashbackLancamento`: crédito, reserva, resgate, liberação de reserva, liberação de pendente, expiração, estorno de crédito, estorno de resgate, compensação de devedor, ajuste. `ChaveIdempotencia` única. Loja, venda, crédito, reserva, origem, motivo, usuário ou terminal.
- `CashbackReserva`: `Reservada`, `Confirmada`, `Liberada`, `Expirada`. Chave única, valor, cliente, loja, modo fiscal fotografado, `ExpiraEm`, `VendaId` quando confirmada.
- `CashbackPendencia`: venda ainda sem cliente na central, ou falha inesperada. O worker e o próximo lote da mesma venda reprocessam.
- `CashbackDivergencia`: lote chegou depois que a reserva expirou e o saldo não cobriu o valor. A venda permanece. A diferença vira devedor e aparece na gestão.

SQLite do caixa: a forma de pagamento, em um `Migrate*` de [DependencyInjection.cs](src/AcaiPos.Infrastructure/DependencyInjection.cs) e na semente do catálogo, mais `CashbackValor` e `CashbackReservaId` em `Sales`. O mesmo par de colunas sobe no lote e existe na central, para o modo desconto e para a conciliação ler a venda sem depender só do pagamento. Sem tabela de carteira. O catálogo já desce formas de pagamento em [SincronizadorCatalogo](src/AcaiPos.Infrastructure/Sync/SincronizadorCatalogo.cs). `MontadorLote.DeVenda`, `VendaLote` e `Sale.Restaurar` / `AplicarEspelho` passam a carregar esses dois campos.

## API

Controladores, DTO em `src/AcaiPos.Api/Dtos/CashbackDtos.cs`, validação manual, erro `{ mensagem }`, enums em string. Empresa pela loja do token (`EmpresaConsulta.DaLojaAsync`). Cliente de outra empresa é recusado.

Terminal (`token_use = terminal`):

- `GET /api/cashback/programa` — inclui `TratamentoFiscal`, lido pelo caixa antes de aplicar o resgate.
- `GET /api/cashback/carteiras/{clienteId}` — saldos, consulta em UTC, créditos a vencer em 7 dias. Aplica vencimento antes de responder.
- `POST /api/cashback/simulacoes` — prévia, sem lançamento.
- `POST /api/cashback/resgates` — corpo com `chave`, cliente, valor, total e acréscimo da venda. Devolve o valor aprovado, nunca acima do saldo nem do percentual.
- `POST /api/cashback/resgates/{id}/confirmar` — venda gravada.
- `POST /api/cashback/resgates/{id}/cancelar`

Gestão (`token_use = pessoa`):

- `fidelidade.consultar` para gerente e administrador: carteira, extrato, indicadores.
- `fidelidade.gerir` só administrador: programa, regra, ajuste com motivo de pelo menos 10 caracteres.
- Códigos novos em [PermissoesDoPapel](src/AcaiPos.Domain/Autorizacao/PermissoesDoPapel.cs). O token de sessão já emite a lista do papel.
- Indicadores do período: concedido, resgatado, expirado, aberto, clientes com carteira, clientes que resgataram, vendas que geraram, vendas que usaram, resgate sobre o concedido, por loja. Sem indicador de “faturamento causado pelo cashback”.
- Documento mascarado na resposta (dois últimos dígitos). Log com o `ClienteId`, sem CPF e sem dado de pagamento.
- `GET` de conciliação para o administrador: carteira cujo materializado diverge da soma dos créditos e das reservas.

## Caixa

Em [MainViewModel](src/AcaiPos.Desktop/ViewModels/MainViewModel.cs), no painel de pagamento, cliente HTTP no estilo de [SyncHttpTransporte](src/AcaiPos.Desktop/Sync/SyncHttpTransporte.cs), com o token do terminal.

- Cliente escolhido no fluxo atual (`PessoaPainelViewModel`). Com rede, mostra disponível, pendente, a hora da consulta e o modo fiscal. Sem rede, “cashback indisponível” e a venda continua.
- “Usar cashback” pede o valor com `EntradaMonetaria` e sugere o máximo devolvido pela API. No modo pagamento, cria a linha da forma `IdCashback`. No modo desconto, preenche `CashbackValor` e `CashbackReservaId` e recalcula o total; os outros pagamentos fecham o saldo restante.
- Remover o cashback cancela a reserva e, no modo desconto, zera os dois campos.
- A prévia de concessão aparece na tela como previsão. O cupom não imprime crédito ainda não concedido.
- A janela segue o limite de 1366×768.

## Gestão

Três telas no padrão de [UsuariosPage](src/AcaiPos.Management/Views/UsuariosPage.xaml): programa e regra, carteira com extrato e ajuste, indicadores. O programa tem a escolha "compõe o total da nota" ou "abate como desconto". Menu em `MainViewModel`, navegação em `NavigationService`, chamadas em `ApiGestao`. A loja da sessão resolve a empresa no servidor.

## Documentação no mesmo trabalho

- Novo [docs/fluxos/04-cashback.md](docs/fluxos/04-cashback.md) com concessão, reserva, confirmação, cancelamento e devedor.
- Invariante curto em [.cursor/rules/acai-pos.mdc](.cursor/rules/acai-pos.mdc): carteira só na central, por empresa; resgate sem reserva confirmada não entra na venda; o programa define se o resgate compõe o total (`tPag` 19) ou abate o total como desconto.

## Testes

- Domínio: percentual, mínimo, teto, base sem acréscimo e sem o próprio cashback nos dois modos, arredondamento, FIFO, devedor, validade que não muda com regra nova. No modo desconto, o total da venda cai só pelo `CashbackValor` e o desconto comercial permanece distinto.
- API com `ApiFactory`: primeira carteira, reenvio do lote, venda sem cliente, cliente que chega depois, resgate parcial, acima do saldo, acima do percentual, duas reservas concorrentes, reserva abandonada, crédito pendente, crédito vencido, expiração única, cancelamento que estorna e que restaura, saldo já gasto virando devedor, programa desligado, ajuste sem permissão ou sem motivo, loja de outra empresa, falha interna que não recusa o lote, conciliação, resgate confirmado em cada modo fiscal e venda antiga que permanece no modo fotografado depois da troca da configuração.
- O worker não sobe em `Testing`.

## Riscos

- A assessoria confirma qual modo a empresa usa. Trocar o modo não altera nota já emitida. No desconto, `vNF`, imposto e comissão ficam menores.
- Reserva liberada antes do lote, com o saldo gasto em outro caixa, gera devedor. A venda local não volta atrás.
- Dois caixas no mesmo saldo dependem do `UPDATE` condicional. O teste de concorrência no SQLite da API é mais fraco que o InnoDB.
- Gestão ainda não lista clientes de verdade; a busca da carteira é o primeiro uso do token de pessoa em clientes.
