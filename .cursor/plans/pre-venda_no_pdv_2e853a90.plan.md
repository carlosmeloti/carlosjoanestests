---
name: Pre-venda no PDV
overview: O terminal de orçamento não tem SQLite. Ele lê o catálogo no hub da loja e grava só o orçamento lá. O hub só recebe catálogo da AcaiPos.Api. O saldo do produto na nuvem acompanha as vendas e desce para os PDVs da mesma loja e para o hub. O PDV continua vendendo no SQLite e importa o orçamento do hub.
todos:
  - id: saldo-nuvem
    content: Na AcaiPos.Api, a primeira aceitação de um movimento soma Quantity no StockQuantity do produto da loja, atualiza a data e não soma de novo no mesmo Id.
    status: completed
  - id: saldo-pdv
    content: Na descida do catálogo, o saldo do produto que já existe vira o saldo da nuvem mais os deltas ainda não aceitos deste terminal.
    status: completed
  - id: hub
    content: Criar a API do hub com banco próprio, só leitura de produtos, categorias, formas, clientes e vendedores, sem semeadura e sem envio de pessoa.
    status: completed
  - id: orcamento
    content: Gravar no hub o orçamento, que não é venda, não baixa estoque e não sobe para o MySQL. Assumir marca o registro.
    status: completed
  - id: terminal
    content: Criar o terminal de orçamento sem SQLite, lendo catálogo e pessoas no hub e gravando só o orçamento.
    status: completed
  - id: importar
    content: No PDV, listar os orçamentos do hub e copiar os itens para a venda aberta, entregando clienteId, clienteNome, vendedorId e vendedorNome na conclusão. Não mudar caixa, cupom, NFC-e nem o ciclo com a nuvem. A loja da leitura é a da inscrição, não Stores.Id.
    status: completed
  - id: testes
    content: Cobrir dois deltas que deixam saldo 8, repetição do mesmo id, descida que não desfaz baixa pendente, hub só de leitura e orçamento como único escrito do salão.
    status: completed
isProject: false
---

# Hub local só para o salão

O terminal de orçamento trabalha ligado na rede da loja, sem banco próprio. O hub guarda a cópia de leitura do catálogo e os orçamentos. A venda continua no SQLite de cada PDV.

## Direção dos dados

O hub recebe da [AcaiPos.Api](src/AcaiPos.Api) produtos, categorias, formas de pagamento, clientes e vendedores. Não envia nada disso de volta. O terminal de orçamento lê essa cópia e grava no hub apenas o orçamento. O PDV lê o orçamento no hub e, ao assumir, copia os itens para a venda aberta no SQLite dele. Estoque, pagamento e NFC-e acontecem na conclusão dessa venda, no caixa que importou. O orçamento não sobe para a nuvem. Quem sobe é a venda, pelo ciclo que o PDV já tem.

```mermaid
flowchart LR
  subgraph loja [Rede da loja]
    PreVenda[Terminal de orcamento]
    HubApi[API do hub]
    HubDb[(Banco do hub)]
    Pdv[PDVs]
    PreVenda -->|le catalogo e pessoas| HubApi
    PreVenda -->|grava so orcamento| HubApi
    Pdv -->|le orcamento| HubApi
    HubApi --> HubDb
  end
  subgraph nuvem [VPS]
    Api[AcaiPos.Api]
    Remoto[(MySQL)]
    Api --> Remoto
  end
  Api -->|so descida| HubApi
  Pdv -->|ciclo atual intacto| Api
```

Cliente novo continua nascendo no PDV, que já sobe e desce pessoa. No salão, o orçamento aponta para uma pessoa que já desceu, e guarda o nome no próprio orçamento. Com a internet fora, o hub continua servindo a última cópia e aceitando orçamento. O que espera a rede voltar é a próxima descida.

## O que o PDV não muda

A venda, o caixa, o cupom e a NFC-e seguem gravando no SQLite do caixa e retornam quando esse arquivo confirma. O ciclo de 30 segundos em [CicloSincronizacao.cs](src/AcaiPos.Desktop/Sync/CicloSincronizacao.cs) continua falando direto com a API remota. PDV sem inscrição continua autônomo. Hub desligado não impede a venda. Impede o salão de consultar o catálogo e o caixa de importar orçamento.

O hub não monta um `SincronizadorFila`. O construtor agora exige `SincronizadorUsuarios`, e o ciclo, antes do lote, desce usuários além de semear catálogo e enviar pessoas. A primeira passagem de [SincronizadorCatalogo.cs](src/AcaiPos.Infrastructure/Sync/SincronizadorCatalogo.cs) semeia o catálogo local na nuvem, e [CatalogoService.SemearAsync](src/AcaiPos.Api/Services/CatalogoService.cs) aceita essa semeadura quando a loja ainda não tem cadastro. Um hub vazio nesse caminho gravaria catálogo vazio na nuvem. [SincronizadorPessoas.cs](src/AcaiPos.Infrastructure/Sync/SincronizadorPessoas.cs) também envia pendências antes de descer. O serviço do hub só chama a leitura (`GET` com `desde`) de catálogo, clientes e vendedores. `ISyncTransporte` já tem `ObterPessoasAsync`; um cliente HTTP novo que implemente a interface inteira precisa também de `EnviarPessoaAsync`, mas o hub não o usa.

A loja dessa leitura é `InscricoesTerminais.LojaId`, a mesma do `store_id` no token. `Stores.Id` do SQLite do caixa é outro registro, nascido com `Guid.NewGuid()`. Cruzar os dois não encontra a loja.

## Orçamento

Não é `Sale`. [Sale.Create](src/AcaiPos.Domain/Entities/Sale.cs) exige caixa, operador, loja, terminal e ticket. A venda ainda nasce na conclusão, em `PrepararVendaAsync`. O orçamento não baixa estoque e não ocupa cupom. Dois PDVs enxergam a mesma lista porque ela está no hub, não no arquivo de um caixa. O caixa que importa marca o orçamento como assumido.

Comprador e atendente, se o orçamento os tiver, entram na conclusão pelos parâmetros que `PrepararVendaAsync`, `CompleteSaleAsync` e `NfceService.ConcluirVendaAsync` já recebem: `clienteId`, `clienteNome`, `vendedorId` e `vendedorNome`. Copiar só os itens deixa a venda sem esses vínculos. O atendente do salão é `Vendedor`. Não é o `User` operador e não é o `Cliente`. O orçamento não guarda o `OperatorId` do caixa: a descida de usuário com o mesmo login reescreve esse id e pode apagar o usuário local.

## Saldo da loja

O saldo compartilhado é o `StockQuantity` do produto na AcaiPos.Api, por loja. Hoje [LoteService.UpsertEstoqueAsync](src/AcaiPos.Api/Services/LoteService.cs) só guarda o movimento. A descida do catálogo já inclui essa coluna, mas [SincronizadorCatalogo.AplicarAsync](src/AcaiPos.Infrastructure/Sync/SincronizadorCatalogo.cs) só a usa quando o produto é novo. No produto que já existe, o `Update` não mexe no saldo. Cada PDV fica com o número que ele mesmo baixou na venda.

A nuvem passa a somar a `Quantity` do movimento no produto na primeira vez que aceita aquele `Id`, e atualiza a data do produto para o `GET ?desde=` devolvê-lo. Repetir o mesmo movimento não soma de novo. O valor aplicado é o delta (`Quantity`), não o `ResultingQuantity` que o caixa calculou no snapshot dele. Dois caixas que vendem 1 a partir do mesmo saldo 10 enviam os dois um resultado 9. Somar os deltas deixa 8. Copiar o 9 de um deles apagaria a venda do outro.

No PDV, a venda continua baixando o saldo local na hora. Na descida, o saldo local vira o saldo da nuvem mais os deltas dos movimentos daquele produto que este terminal ainda não teve aceitos. Sem isso, uma descida que ainda traz o saldo antigo desfaz a venda recém-gravada. O preço já tem guarda parecida para alteração pendente. O saldo é soma, então o pendente entra na conta em vez de descartar o número da nuvem.

O hub não vende, então não tem delta pendente. No próximo `GET`, ele mostra o saldo da nuvem e o terminal de orçamento lê esse número. O atraso é o ciclo do caixa que vendeu, e mais a leitura do hub. Venda ainda não enviada não aparece no salão.

## O que o código atual já fixou

Estas ponderações vêm de [contexto_para_prevenda.md](.cursor/plans/contexto_para_prevenda.md). O desenho do hub e do orçamento continua o deste plano. Saldo na nuvem, hub, orçamento e terminal sem SQLite continuam por fazer.

- A ordem do ciclo no PDV é catálogo, pessoas, usuários e só então o lote. A descida de usuários traz `pinHash`, papel e permissões, sem senha. O login do caixa continua no SQLite. O terminal de orçamento não faz essa descida. O hub só leria usuários se o salão fosse escolher o operador do caixa.
- Login central igual a um login local desloca o username local, grava a pessoa com o id remoto e reescreve `OperatorId` em venda, caixa, movimento e auditoria. Por isso o orçamento não persiste o id do operador do caixa.
- Cliente novo continua nascendo no PDV. No salão, o orçamento aponta para uma pessoa que já desceu.

## Volta atrás

Desligar o hub tira o salão e a importação do orçamento. A venda continua concluindo no SQLite do caixa. A mudança de saldo é outra: a nuvem passa a aplicar o delta, e o PDV passa a aceitar esse saldo na descida. Ela fica mesmo com o hub desligado.
