---
name: Descida com login igual
overview: O login central igual ao do admin local entra na troca de id, a falha dessa troca é engolida e o restante dos usuários da resposta não grava. A descida passa a concluir essa troca e a seguir com os outros usuários.
todos:
  - id: troca-login
    content: Reapontar operador por ExecuteUpdate e só então apagar o usuário local de mesmo login.
    status: completed
  - id: lote
    content: Seguir com os outros usuários da resposta e só avançar UsuariosLidoEm se todos aplicarem.
    status: completed
  - id: teste
    content: Cobrir admin local com o mesmo login, venda reapontada e um segundo usuário no mesmo lote.
    status: completed
isProject: false
---

# Descida com login igual

O nome igual não participa da decisão. O índice único é `Users.Username`. O admin semeado no SQLite nasce com login `admin` em [DependencyInjection.cs](src/AcaiPos.Infrastructure/DependencyInjection.cs). Quando o administrador central chega com o mesmo login e outro `Id`, [SincronizadorUsuarios.AplicarAsync](src/AcaiPos.Infrastructure/Sync/SincronizadorUsuarios.cs) desloca o login local, grava a pessoa central, reaponteia venda, caixa, estoque e auditoria e apaga a linha local.

Essa exclusão ocorre com a venda e o caixa rastreados e com `Operator` apontando para o usuário antigo. O `Remove` bate na chave estrangeira do SQLite, a transação desfaz a troca e a exceção sobe. O `catch` vazio de [SincronizadorFila.ExecutarAsync](src/AcaiPos.Infrastructure/Sync/SincronizadorFila.cs) a descarta. `UsuariosLidoEm` não avança e o `foreach` não chega no segundo usuário. Por isso alterar o login central fez os dois descerem: o caminho da troca deixou de ser usado.

## Correção

Em `AplicarAsync`, depois de gravar o usuário central, atualizar `OperatorId` e `CancelledByOperatorId` / `ClosedByOperatorId` com `ExecuteUpdate`, sem carregar o grafo de `Operator`. Só então remover o usuário local. A transação continua por pessoa.

No `foreach` de `SincronizarAsync`, uma pessoa que falhar não interrompe as seguintes. `UsuariosLidoEm` só avança quando todas as linhas da resposta foram aplicadas, para a pessoa que falhou voltar no próximo ciclo. A mensagem da falha fica registrada no log do sincronizador.

## Teste

Um teste com SQLite temporário, referenciando [AcaiPos.Infrastructure](src/AcaiPos.Infrastructure/AcaiPos.Infrastructure.csproj) a partir de [AcaiPos.Api.Tests](tests/AcaiPos.Api.Tests/AcaiPos.Api.Tests.csproj), sobe um transporte falso com dois usuários: um `admin` com id diferente do local, dono de uma venda, e outro login novo. Ao final, a venda aponta para o id central, a linha local some, o segundo usuário existe e o cursor avança.
