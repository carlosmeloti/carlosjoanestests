---
name: Ajuste manual de estoque
overview: O ajuste manual de estoque passa a ser uma movimentação de Entrada ou Saída, com motivo e observação, num produto pela tela de cadastro ou em vários numa tela própria. A zeragem de saldo negativo vira outra linha de StockMovements, ligada à manual por colunas da própria tabela, no PDV sozinho e no PDV inscrito.
todos:
  - id: dominio-movimento
    content: Acrescentar Observacao, OperacaoId e MovimentoManualId em StockMovement, no lote e nas migrações SQLite e MySQL.
    status: completed
  - id: servico-ajuste
    content: Gravar a operação (zeragem opcional + entrada ou saída) numa transação e enfileirar cada linha. Tirar o ajuste silencioso do salvar produto.
    status: completed
  - id: telas
    content: Painel flutuante no cadastro de um produto e tela de vários produtos, com botões de tipo e de zeragem, motivo de 30 e observação.
    status: completed
  - id: testes
    content: Testar zeragem ligada à manual, saída recusada e os dois deltas aceitos uma vez na nuvem.
    status: completed
isProject: false
---

# Ajuste manual de estoque

O saldo continua nascendo no SQLite do caixa. PDV inscrito enfileira cada `StockMovement` e a nuvem soma o delta, como hoje. O hub não grava movimento: na próxima descida de catálogo ele só copia o `StockQuantity` novo.

## O que o operador faz

- No cadastro do produto, o campo de estoque deixa de ser editável. Um botão **Ajustar estoque** abre um painel flutuante, no mesmo desenho do painel de pagamento em [MainWindow.xaml](src/AcaiPos.Desktop/MainWindow.xaml) (borda com `ZIndex` e fundo escurecido). O produto é o que está aberto e já tem `Id`. Produto ainda não gravado não abre o painel.
- Uma tela nova, `CurrentScreen = "Stock"`, entra no menu Administração ao lado de Cadastros, com a mesma permissão de quem gerencia o catálogo. Nela o operador monta várias linhas, cada uma com produto e quantidade, e confirma tudo numa operação.
- Tipo, motivo, detalhes e a zeragem valem para a operação inteira. A quantidade é de cada produto. Entrada e Saída são dois botões, sem `ComboBox`. **Zerar saldos negativos antes da operação** também é um par de botões, ligado ou desligado.
- Motivo é texto livre de até 30 caracteres e grava em `StockMovement.Reason`, que já é obrigatório. A coluna continua com 250 no banco; o limite de 30 vale só neste fluxo. Detalhes/Observações é um `TextBox` (o `TextBlock` do WPF não recebe digitação), opcional, até 250 caracteres, numa coluna nova `Observacao`.

## Zeragem sem tabela filha

Se o interruptor estiver ligado e o saldo do produto for negativo, a mesma transação grava duas linhas, nesta ordem:

1. Zeragem: `StockMovementType.Adjustment`, quantidade igual ao módulo do saldo, motivo fixo `Zeragem de saldo negativo`. O saldo local fica 0.
2. Movimento manual: `Entry` ou `Exit` com a quantidade digitada, o motivo e a observação.

As duas linhas, e todas as linhas da mesma confirmação, recebem o mesmo `OperacaoId`. A zeragem guarda em `MovimentoManualId` o `Id` da linha manual daquele produto. São colunas de [StockMovement.cs](src/AcaiPos.Domain/Entities/StockMovement.cs), não uma tabela filha. Saldo já zero ou positivo não gera zeragem. Saída que deixaria o saldo local negativo continua recusada por `Product.AdjustStock`. A transação inteira volta atrás.

O caminho antigo de [Services.cs](src/AcaiPos.Application/Services/Services.cs) (`Ajuste manual no cadastro` dentro de `UpdateProductAsync` e `AtualizarPrecoOuEstoqueAsync`) deixa de alterar quantidade. Preço e o restante do cadastro seguem como estão.

## Nuvem e PDV sem inscrição

Cada linha entra na fila com `SyncOutbox.Enqueue` de `StockMovement`, como a venda já faz. Sem inscrição, a fila fica no SQLite e o caixa usa o saldo local. Com inscrição, `MontadorLote.DeMovimentoEstoque` passa `Observacao`, `OperacaoId` e `MovimentoManualId` em `MovimentoEstoqueLote`. `LoteService.UpsertEstoqueAsync` grava esses campos e continua somando `Quantity` uma vez por `Id`.

Colunas novas entram por `ALTER` no SQLite, no estilo de [DependencyInjection.cs](src/AcaiPos.Infrastructure/DependencyInjection.cs), e no MySQL por `CatalogoSchema.ColunaAsync`, porque `EnsureCreated` não altera tabela que já existe.

## Testes

Cobrir, em teste de serviço ou de domínio: entrada depois de zeragem (saldo -5 e entrada 2 terminam em 2, com `MovimentoManualId` apontando a manual); saída sem zeragem quando o saldo já é positivo; saída recusada quando o resultado ficaria negativo; lote que sobe as duas linhas e a nuvem soma os dois deltas uma única vez.
