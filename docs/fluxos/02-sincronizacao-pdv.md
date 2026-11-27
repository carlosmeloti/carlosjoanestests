# Fluxo 02 — Sincronização do PDV

| Campo | Valor |
| --- | --- |
| Id | `operacional.sincronizacao` |
| Nome | Ciclo entre o PDV e o banco central remoto |
| Tipo | Operacional |
| Ator | `CicloSincronizacao`, serviço de fundo do `AcaiPos.Desktop` |
| Pré-condição | Inscrição completa em `InscricoesTerminais`: endereço da API, `LojaId`, `TerminalId` e segredo. Sem isso o ciclo existe, mas não chama a rede. |
| Resultado de sucesso | O SQLite local reflete o que mudou no MySQL desde o cursor, e a fila local de venda, caixa, estoque e documento fiscal foi aceita na nuvem. |

Este documento descreve o ciclo de 30 segundos do PDV em `src/AcaiPos.Desktop`. O hub da loja não entra aqui. O login do caixa continua no SQLite e está em [01-login.md](01-login.md).

O banco local é `%LocalAppData%\AcaiPos\acai-pos.db`, aberto por `PosDbContext`. O banco remoto é o MySQL da `AcaiPos.Api`, aberto por `CentralDbContext`. A loja de cada leitura e de cada lote é a claim `store_id` do token, igual a `InscricaoTerminal.LojaId`. `Stores.Id` do SQLite é outro registro.

## As quatro pontas

| Ponta | Onde está | Papel neste ciclo |
| --- | --- | --- |
| PDV | `CicloSincronizacao`, `SincronizadorFila` e os três sincronizadores | Decide a ordem, guarda o cursor e aplica o que chegou. |
| Base do PDV | SQLite via `PosDbContext` | Cadastro operacional, fila `SyncOperations` e cursores em `InscricoesTerminais`. |
| API | Controllers em `src/AcaiPos.Api/Controllers` | Autentica o terminal e traduz HTTP em serviço. |
| Banco remoto | MySQL via `CentralDbContext` | Cadastro mestre da empresa. Preço e saldo da loja em `PrecosLoja` e `SaldosLoja`. |

Há quatro sincronizadores, e cada um cobre um grupo. Produto, categoria e forma de pagamento andam juntos em `SincronizadorCatalogo`. Cliente e vendedor andam juntos em `SincronizadorPessoas`. Usuário tem `SincronizadorUsuarios`. `SincronizadorFila` chama os três e, no fim, envia a fila de saída.

## Disparo

`CicloSincronizacao.ExecuteAsync` é um `BackgroundService`. Em laço:

1. `Task.Yield`.
2. `SincronizadorFila.ExecutarAsync`.
3. `Task.Delay` de 30 segundos.

`OperationCanceledException` com o token do processo interrompe o laço. Qualquer outra exceção de `ExecutarAsync` é engolida e o atraso de 30 segundos ainda acontece. O atraso só começa quando `ExecutarAsync` retorna. Uma fila longa de saída segura a próxima descida.

`ExecutarAsync` chama, nesta ordem, cada um dentro do próprio `try/catch`:

1. `SincronizadorCatalogo.SincronizarAsync`
2. `SincronizadorPessoas.SincronizarAsync`
3. `SincronizadorUsuarios.SincronizarAsync`
4. A montagem e o envio da fila de saída, no próprio `SincronizadorFila`

Falha de catálogo não impede pessoas. Falha de pessoas não impede usuários. Falha de usuários não impede a fila. Cancelamento do processo sobe de novo.

Cada sincronizador abre um `PosDbContext` novo com `UseSqlite` em `CaminhoBancoLocal.Caminho` e lê `InscricoesTerminais`. `InscricaoTerminal.Completa` exige endereço absoluto `http` ou `https`, `LojaId`, `TerminalId` e segredo. Inscrição ausente ou incompleta faz o método voltar sem HTTP.

O token do terminal nasce em `SyncHttpTransporte.ObterTokenAsync`: `POST /api/tokens` com `terminalId` e segredo. `TokensController.Emitir` chama `TokenService.EmitirAsync`. O valor fica em memória até `ExpiresIn - 30` segundos. `401` força uma emissão nova. As leituras e os `POST` de pessoa, preço, semeadura e lote usam esse Bearer.

```mermaid
flowchart TD
  tick[CicloSincronizacao.ExecuteAsync]
  fila[SincronizadorFila.ExecutarAsync]
  cat[SincronizadorCatalogo.SincronizarAsync]
  pes[SincronizadorPessoas.SincronizarAsync]
  usu[SincronizadorUsuarios.SincronizarAsync]
  saida[MontarAsync e EnviarAsync]
  espera[Task.Delay de 30 segundos]
  sqlite[(SQLite PosDbContext)]
  api[AcaiPos.Api]
  mysql[(MySQL CentralDbContext)]
  tick --> fila
  fila --> cat
  cat --> pes
  pes --> usu
  usu --> saida
  saida --> espera
  espera --> tick
  cat --> sqlite
  pes --> sqlite
  usu --> sqlite
  saida --> sqlite
  cat --> api
  pes --> api
  usu --> api
  saida --> api
  api --> mysql
```

## Catálogo

`SincronizadorCatalogo.SincronizarAsync` cobre categoria, produto e forma de pagamento no mesmo pacote. O cursor é `InscricaoTerminal.CatalogoLidoEm`.

### Primeira leitura

`CatalogoLidoEm` nulo dispara a semeadura.

1. `MontarSemeaduraAsync` lê `Categories`, `Products` (com categorias) e `FormasPagamento` do SQLite e monta `SemeaduraRemota`, inclusive `StockQuantity`.
2. `SyncHttpTransporte.SemearCatalogoAsync` faz `POST /api/catalogo/semeadura`.
3. `CatalogoController.Semear` chama `CatalogoService.SemearAsync`.
4. `TemCadastroAsync` olha se a empresa da loja do token já tem categoria, produto ou forma no MySQL. A forma de cashback semeada pela API (`tPag` 19) não conta. Se houver outro cadastro, `SemearAsync` lança `RecusaApiException` 409, "Loja já possui cadastro." A segunda loja da mesma empresa cai nesse 409 e baixa os `Id` da empresa.
5. Empresa sem cadastro: uma transação grava categorias, formas e produtos por `UpsertCategoriaAsync`, `UpsertFormaAsync` e `UpsertProdutoAsync`, e faz `CommitAsync`. O preço e o saldo do pedido ficam na loja do token. Cada outra loja recebe, uma vez, a cópia desse preço e saldo zero. A resposta HTTP é 200.
6. `SemearCatalogoAsync` traduz 200 em `TipoSemeadura.Aceita`, 409 em `TipoSemeadura.JaExiste` e o resto em `TipoSemeadura.Falha`.

`Aceita`: `MarcarCatalogoLido(DateTime.UtcNow)` e `SaveChangesAsync`. O SQLite já é a cópia que subiu. Não há `AplicarAsync`.

`JaExiste`: `VendaAbertaAsync` consulta `Sales` com `Status == Open` e `DeletedAt == null`. Com venda aberta, o método volta e o cursor continua nulo. Sem venda aberta, `ObterCatalogoAsync` chama `GET /api/catalogo` sem `desde`. `CatalogoController.Obter` chama `CatalogoService.ObterAsync`. `desde` nulo devolve o mestre da empresa, com o preço e o saldo da loja do token. `AplicarAsync` grava no SQLite, `MarcarCatalogoLido` avança o cursor e `AvisarSeHouveLinha` chama `AvisoCatalogo.CatalogoAplicado`. A tela entra por `MainViewModel.AoCatalogoAplicado`. Esse caminho é o de uma loja nova, sem venda aberta.

`Falha`: o método volta com o cursor nulo. A passagem seguinte tenta semear de novo.

### Leituras seguintes

Com `CatalogoLidoEm` preenchido, a descida só ocorre quando `VendaAbertaAsync` é falsa.

1. `SyncHttpTransporte.ObterCatalogoAsync` monta `GET /api/catalogo?desde=` com `FormatarDesde` (`o` em UTC).
2. `CatalogoController.Obter` chama `CatalogoService.ObterAsync`.
3. A consulta do mestre é pela empresa da loja do token: `UpdatedAt > desde` ou `DeletedAt > desde` em `Categories`, `Products` (com `Include` de categorias) e `FormasPagamento`. O produto também entra quando `PrecosLoja` ou `SaldosLoja` daquela loja mudou depois do cursor. O DTO continua com `SalePrice` e `StockQuantity` da loja do token. Tudo vem num `ToListAsync`, num JSON só.
4. Resposta nula (rede, timeout de 20 segundos, HTTP sem sucesso) deixa o cursor onde está.
5. Resposta presente segue para `AplicarAsync`, mesmo com as três listas vazias. O JSON sempre traz `Fiscal`: CRT e as alíquotas de PIS e COFINS da empresa. `AplicarFiscalAsync` grava esses três valores na configuração fiscal local. O cursor avança para `DateTime.UtcNow` do PDV, não para o maior `UpdatedAt` do pacote.
6. Se alguma lista tiver linha, `AvisoCatalogo.CatalogoAplicado` avisa a tela.

Quem faz o registro aparecer na descida seguinte é quem grava `UpdatedAt` no MySQL. O ciclo do PDV não chama os `POST` de cadastro mestre. O Management grava categoria, produto e cliente pela sessão da pessoa, e o caixa recebe essa linha na descida. No caixa inscrito, a tela de produto trava nome, preço de tabela, fisco e imagens. A foto só muda quando a central desce o conjunto. O preço de venda e o estoque continuam no caixa. Esses `POST` existem à parte, com `X-Chave-Admin`: `CatalogoController.Categoria`, `Produto` e `Forma`, indo a `UpsertCategoriaAsync`, `UpsertProdutoAsync` e `UpsertFormaAsync`. Uma venda aceita também atualiza a data do produto, pelo caminho do estoque descrito mais abaixo.

### Gravação no SQLite

`AplicarAsync` é quem faz o upsert local do catálogo.

Categorias, uma a uma: `Categories.FirstOrDefaultAsync` pelo `Id`. Ausente: `Category.Create`, `AdotarId`, `db.Add`. Presente ou recém-criada: `Update`, `DefinirPadrao`, `AplicarTrilhaCentral`.

Formas, uma a uma: `FormasPagamento.FirstOrDefaultAsync` pelo `Id`. Ausente: `FormaPagamento.Criar` e `db.Add`. Depois `AplicarCentral`.

`SaveChangesAsync` persiste categorias e formas antes dos produtos.

Produtos, um a um:

1. `Products.FirstOrDefaultAsync` pelo `Id`.
2. Ausente: `Product.Create` com o `StockQuantity` recebido, `AdotarId`, `RedefinirCategorias`, `db.Add`, `AplicarTrilhaCentral`.
3. Presente: `Collection.Load` das categorias, `PrecoLocalMaisRecenteAsync`, `Update` (nome, SKU, categorias, preço escolhido, código, custo, unidade, ativo e dados fiscais) e `AplicarTrilhaCentral`.
4. Nos dois casos, `AplicarSaldoRecebido(recebido.StockQuantity + DeltasNaoAceitosAsync)`.
5. Se o preço da nuvem venceu, `EncerrarPrecoPendenteAsync` marca a `SyncOperation` de `ProductPrice` como sincronizada.

`DeltasNaoAceitosAsync` lê todas as `SyncOperations` de `StockMovement` com status diferente de `Synced`, depois soma `Quantity` dos `StockMovements` daquele produto cujo `Id` está nessa lista e `DeletedAt` é nulo. O saldo local vira o saldo do MySQL mais os deltas que este terminal ainda não teve aceitos.

`PrecoLocalMaisRecenteAsync` devolve verdadeiro quando existe `SyncOperation` de `ProductPrice` pendente para o produto e `UpdatedAt` local tem ticks maiores que a trilha recebida. Nesse caso o `Update` mantém `SalePrice` local.

O `SaveChangesAsync` dos produtos acontece em `SincronizarAsync`, junto com `MarcarCatalogoLido`.

### Preço de venda que sobe

`EnviarPrecosAsync` roda no fim de `SincronizarAsync`, também quando a descida foi pulada por venda aberta. Com `CatalogoLidoEm` nulo, volta sem enviar.

Para cada `SyncOperation` pendente de `ProductPrice`:

1. Carrega o `Product`. Ausente: `RegistrarRecusa("Produto não encontrado.")`, grava `SyncError` e segue.
2. `SyncHttpTransporte.EnviarPrecoAsync` faz `POST /api/catalogo/precos` com `Id`, `SalePrice` e `UpdatedAt`.
3. `CatalogoController.Preco` chama `CatalogoService.AplicarPrecoAsync`.
4. Produto ausente ou removido: `RecusaApiException`, HTTP 400.
5. `pedido.UpdatedAt <= produto.UpdatedAt`: a API devolve o preço que já está no MySQL e não grava.
6. Preço mais novo: `DefinirPrecoVenda`, `AplicarTrilhaCentral`, `SaveChangesAsync` no MySQL.
7. No PDV, aceito com preço ou data diferentes atualiza o produto local com `DefinirPrecoVenda` e `AplicarTrilhaCentral`. A operação é marcada sincronizada.
8. HTTP 400: `RegistrarRecusa` e `MarcarFalhaSincronizacao` no produto.
9. Outra falha: `RegistrarFalha`. Se o status da operação virou `Error`, o produto também marca falha.

Cada preço faz o próprio `SaveChangesAsync` no SQLite.

```mermaid
flowchart TD
  inicio[SincronizarAsync]
  completa{"Inscricao completa?"}
  fim[Volta sem HTTP]
  cursor{"CatalogoLidoEm vazio?"}
  semear[MontarSemeaduraAsync e SemearCatalogoAsync]
  tipo{"Tipo da semeadura"}
  marca[MarcarCatalogoLido]
  abertaCheia{"Venda aberta?"}
  cheio["GET /api/catalogo sem desde"]
  aplicar[AplicarAsync]
  abertaDelta{"Venda aberta?"}
  delta["GET /api/catalogo?desde"]
  preco[EnviarPrecosAsync]
  inicio --> completa
  completa -->|nao| fim
  completa -->|sim| cursor
  cursor -->|sim| semear
  semear --> tipo
  tipo -->|Aceita| marca
  tipo -->|JaExiste| abertaCheia
  tipo -->|Falha| fim
  abertaCheia -->|sim| fim
  abertaCheia -->|nao| cheio
  cheio --> aplicar
  aplicar --> marca
  cursor -->|nao| abertaDelta
  abertaDelta -->|sim| preco
  abertaDelta -->|nao| delta
  delta --> aplicar
  marca --> preco
```

## Pessoas

`SincronizadorPessoas.SincronizarAsync` sobe o que nasceu no PDV e depois desce clientes e vendedores. Os cursores são `ClientesLidoEm` e `VendedoresLidoEm`. Venda aberta não segura esta fase.

### Subida

`EnviarPendentesAsync` lista `SyncOperations` pendentes de `Cliente` ou `Vendedor`, ordenadas por `UpdatedAt`.

Para cada uma:

1. `MontarAsync` lê `Clientes` ou `Vendedores` e monta `PessoaRemota`, inclusive `Foto`.
2. Pessoa ausente: `RegistrarRecusa("Pessoa não encontrada.")` e segue.
3. `SyncHttpTransporte.EnviarPessoaAsync` faz `POST /api/clientes` ou `POST /api/vendedores`, um pedido por pessoa.
4. `PessoasController.GravarCliente` ou `GravarVendedor` entra em `GravarAsync`. `ResolverLoja` aceita `X-Chave-Admin` ou a claim de terminal e usa a loja do token.
5. `PessoasService.UpsertClienteAsync` ou `UpsertVendedorAsync` chamam `UpsertAsync`.
6. No MySQL, `FirstOrDefaultAsync` pelo `Id`. Outra empresa recusa. Documento de cliente já usado na empresa responde 409 e a subida permanece pendente. `UpdatedAt` local já maior ou igual ao pedido devolve a linha sem gravar. Ausente: `Cliente.Criar` ou `Vendedor.Criar`, `AdotarId`. `AplicarCentral` e `SaveChangesAsync`.
7. Resposta nula no PDV: `RegistrarFalha("Falha ao enviar a pessoa.")` e a operação continua pendente.
8. Resposta presente: `Aplicar` grava o espelho no SQLite e `MarcarSincronizada`.

### Descida

`DescerAsync` roda duas vezes: `clientes: true` (`GET /api/clientes`) e `clientes: false` (`GET /api/vendedores`).

1. `ObterPessoasAsync` manda `desde` quando o cursor existe. A primeira leitura omite o parâmetro.
2. `PessoasController.ObterClientes` ou `ObterVendedores` chama `ObterClientesAsync` ou `ObterVendedoresAsync`, ambos em `ObterAsync`.
3. O filtro é o da empresa da loja do token: `EmpresaId` e `UpdatedAt > desde` ou `DeletedAt > desde`. A descida manda o cadastro da empresa para cada loja. Um `ToListAsync` devolve o intervalo inteiro.
4. Exceção de rede ou corpo nulo: `DescerAsync` volta falso e o cursor daquele lado não anda.
5. Para cada pessoa, `LocalMaisRecente` consulta o `UpdatedAt` local e se há `SyncOperation` pendente daquele `Id`. Pendente e local mais novo: a linha é pulada.
6. Caso contrário, `Aplicar` faz upsert por `Id` (`Cliente.Criar` ou `Vendedor.Criar`, `AdotarId`, `AplicarCentral`).
7. O cursor daquele lado vai para `DateTime.UtcNow` do PDV, mesmo se a lista veio vazia.
8. `SaveChangesAsync` único no fim de `SincronizarAsync`. Se houve subida aplicada ou descida aplicada, `AvisoCatalogo.AvisarPessoas`.

## Usuários

`SincronizadorUsuarios.SincronizarAsync` só desce. O PDV não envia usuário neste ciclo. O cursor é `UsuariosLidoEm`. Venda aberta não segura esta fase.

1. `SyncHttpTransporte.ObterUsuariosAsync` faz `GET /api/usuarios`, com `desde` quando o cursor existe.
2. `UsuariosController.Obter`, com a claim de terminal, chama `UsuariosService.DescerAsync`. A claim de pessoa cai em `ListarAsync` e não é o caminho do caixa.
3. `CarregarAsync` junta `VinculosLoja` e `Users` da loja do token. Criar usuário ou mudar o papel grava o mesmo vínculo em todas as lojas da empresa. Uma loja nova recebe os vínculos de quem já existia. Com cursor, filtra `UpdatedAt > cursor` ou `DeletedAt > cursor`. Sem `soVivos`, a descida inclui excluídos.
4. Corpo nulo ou exceção de rede: o método volta e o cursor fica.
5. Cada `UsuarioRecebido` entra em `AplicarAsync`, numa transação própria.
6. Login igual a um usuário local de outro `Id`: `User.DeslocarLogin` no antigo.
7. `Users.FirstOrDefaultAsync` pelo `Id` remoto. Ausente: `User.Create`, `AdotarId`, `db.Add`.
8. `AplicarDescida` grava nome, login, `pinHash`, papel, permissões, ativo, `UpdatedAt` e `DeletedAt`.
9. Se houve usuário antigo, `ReapontarAsync` reescreve `OperatorId` (e os ids de cancelamento e fechamento) em `Sales`, `CashRegisters`, `CashMovements`, `StockMovements` e `AuditEntries`, e a linha antiga é removida.
10. `CommitAsync` por usuário. Exceção numa linha: log "Usuário {id} não desceu.", `ChangeTracker.Clear`, e `falhou` fica verdadeiro. As linhas já commitadas permanecem.
11. `MarcarUsuariosLido(DateTime.UtcNow)` só ocorre quando `falhou` é falso. Uma falha repete a janela inteira na passagem seguinte.
12. Se alguma linha aplicou, `AvisoCatalogo.AvisarUsuarios`.

```mermaid
flowchart TD
  pessoas[SincronizadorPessoas.SincronizarAsync]
  sobe[EnviarPendentesAsync um POST por pessoa]
  desceCli["DescerAsync GET /api/clientes"]
  guardaCli{"LocalMaisRecente?"}
  aplicaCli[Aplicar cliente]
  cursorCli[MarcarClientesLido]
  desceVen["DescerAsync GET /api/vendedores"]
  guardaVen{"LocalMaisRecente?"}
  aplicaVen[Aplicar vendedor]
  cursorVen[MarcarVendedoresLido]
  usuarios[SincronizadorUsuarios.SincronizarAsync]
  desceUsu["GET /api/usuarios"]
  aplicaUsu[AplicarAsync por usuario]
  falhou{"Alguma linha falhou?"}
  cursorUsu[MarcarUsuariosLido]
  repete[Cursor fica e a janela repete]
  pessoas --> sobe
  sobe --> desceCli
  desceCli --> guardaCli
  guardaCli -->|sim| cursorCli
  guardaCli -->|nao| aplicaCli
  aplicaCli --> cursorCli
  cursorCli --> desceVen
  desceVen --> guardaVen
  guardaVen -->|sim| cursorVen
  guardaVen -->|nao| aplicaVen
  aplicaVen --> cursorVen
  cursorVen --> usuarios
  usuarios --> desceUsu
  desceUsu --> aplicaUsu
  aplicaUsu --> falhou
  falhou -->|nao| cursorUsu
  falhou -->|sim| repete
```

## Fila de saída

Depois dos três sincronizadores, `ExecutarAsync` lê de novo a inscrição. Incompleta: volta, e o que já desceu nas fases anteriores permanece.

Pendências: `SyncOperations` com `Status == Pending`, fora `ProductPrice`, `Cliente` e `Vendedor`, ordenadas por `UpdatedAt`. Preço e pessoa já foram tratados nas fases anteriores. O que resta é venda, caixa, movimento de caixa, movimento de estoque e documento fiscal.

`MontarAsync` monta um `CorpoLote` por operação:

| `AggregateType` | Leitura no SQLite | Montagem |
| --- | --- | --- |
| `Sale` | `Sales`, `SaleItems`, `Payments` | `MontadorLote.DeVenda` |
| `CashRegister` | `CashRegisters` | `MontadorLote.DeCaixa` |
| `CashMovement` | `CashMovements` | `MontadorLote.DeMovimentoCaixa` |
| `StockMovement` | `StockMovements` | `MontadorLote.DeMovimentoEstoque` |
| `DocumentoFiscal` | `DocumentosFiscais` | `MontadorLote.DeDocumento` |

O corpo da venda não leva XML. O documento vai sozinho, com a loja e o terminal da inscrição. Documento rejeitado ou sem XML não gera HTTP: a operação é marcada sincronizada e o documento local recebe `MarkSynced`. Autorizada, contingência e o evento de cancelamento sobem. A confirmação da contingência e o cancelamento enfileiram o mesmo `Id` de novo, e o MySQL substitui a linha.

Agregado ausente: `RegistrarRecusa("Agregado não encontrado.")`, `SyncError` e `MarcarAgregadoAsync` com falha. O corpo entra na lista `Envio` em memória. `SaveChangesAsync` grava as recusas antes dos HTTP.

Cada `Envio` é um pedido, em série:

1. `SyncHttpTransporte.EnviarAsync`.
2. `ObterTokenAsync` e `PostarLoteAsync`: `POST /api/lotes`.
3. `InterpretarAsync`: 200 aceita, 400 recusa com a `mensagem` do JSON, outro status é transitório.
4. `HttpRequestException` ou `TaskCanceledException` (inclui o timeout de 20 segundos) viram `ResultadoEnvio.Transitorio`.
5. Um `PosDbContext` novo relê a `SyncOperation`. Se o status já não é pendente, ou se `UpdatedAt.Ticks` mudou desde a montagem, o resultado é ignorado.

Aceito: `MarcarSincronizada` e `MarcarAgregadoAsync` com `MarkSynced` na venda, no caixa, no movimento de caixa, no movimento de estoque ou no documento fiscal.

Recusado: `RegistrarRecusa`, `SyncError` com o HTTP, `MarcarFalhaSincronizacao` no agregado.

Transitório: `RegistrarFalha` e `SyncError`. `MarcarFalhaSincronizacao` no agregado só quando o status da operação chegou a `Error`.

### O que o MySQL grava

`LotesController.Receber` lê `sub` e `store_id` do token e chama `LoteService.ReceberAsync`.

`Validar` recusa lote vazio, `Id` repetido, venda ou caixa de outra loja ou outro terminal, movimento de caixa de outro terminal, venda que não está concluída ou cancelada, venda sem itens, documento de outra loja ou outro terminal, documento sem XML e documento rejeitado. `RecusarOperadorDeOutraLojaAsync` recusa operador cujo vínculo não é desta loja. Recusa volta `LoteRecusado` e o controller responde 400. Nada é gravado.

Lote válido entra numa transação de `IUnitOfWork.ExecutarAsync`:

1. `UpsertVendaAsync` para cada venda.
2. `UpsertCaixaAsync` para cada caixa.
3. `UpsertMovimentoCaixaAsync` para cada movimento de caixa.
4. `UpsertEstoqueAsync` para cada movimento de estoque.
5. `UpsertDocumentoAsync` para cada documento fiscal. O `Id` faz upsert. Não há chave estrangeira para `Sales`: o documento pode chegar antes da venda. `StoreId` e `TerminalId` ficam na linha. O segundo envio do mesmo `Id` substitui `Xml` e `XmlEvento`.

`DomainException` no meio vira `LoteRecusado` e 400.

### Estoque da loja

`UpsertEstoqueAsync` procura o movimento pelo `Id`.

Primeira vez e `DeletedAt` nulo: `StockMovement.Restaurar`, `Adicionar`, e `SomarDeltaDoProdutoAsync` com `movimento.Quantity`. O valor somado é o delta, não o `ResultingQuantity` que o caixa calculou.

`SomarDeltaDoProdutoAsync` ignora delta zero ou `ProductId` vazio. Soma em `SaldosLoja` da loja do token, mesmo se o saldo ficar negativo, e atualiza o `UpdatedAt` dessa linha. O saldo da outra loja não se move. Esse `UpdatedAt` faz o produto voltar no próximo `GET /api/catalogo?desde=` da mesma loja.

Movimento que já existe: `AplicarEspelho` atualiza a linha e não soma de novo.

No PDV, a venda já baixou o saldo local na hora. A descida do catálogo recompõe esse saldo com `AplicarSaldoRecebido`, somando os deltas ainda não aceitos deste terminal. Dois caixas da mesma loja que vendem 1 a partir de 10 deixam o saldo dessa loja em 8, porque cada delta entra uma vez.

```mermaid
flowchart TD
  pendente[SyncOperations pendentes]
  monta[MontarAsync um CorpoLote por operacao]
  http["POST /api/lotes"]
  receber[LotesController.Receber]
  validar{"Validar e operador da loja"}
  recusa[HTTP 400 e RegistrarRecusa]
  transacao[UnitOfWork.ExecutarAsync]
  venda[UpsertVendaAsync]
  caixa[UpsertCaixaAsync]
  movCaixa[UpsertMovimentoCaixaAsync]
  estoque[UpsertEstoqueAsync]
  doc[UpsertDocumentoAsync]
  novo{"Movimento novo e vivo?"}
  soma[SomarDeltaDoProdutoAsync]
  espelho[Soma em SaldosLoja da loja]
  repete[AplicarEspelho sem somar]
  aceito[MarcarSincronizada e MarkSynced]
  pendente --> monta
  monta --> http
  http --> receber
  receber --> validar
  validar -->|recusado| recusa
  validar -->|aceito| transacao
  transacao --> venda
  venda --> caixa
  caixa --> movCaixa
  movCaixa --> estoque
  estoque --> novo
  novo -->|sim| soma
  soma --> espelho
  novo -->|nao| repete
  espelho --> doc
  repete --> doc
  doc --> aceito
```

## Desvios

| Situação | O que fica para trás |
| --- | --- |
| Inscrição ausente ou incompleta | Nenhum HTTP. SQLite segue autônomo. Cursores continuam nulos. |
| Semeadura aceita | Cursor de catálogo anda. O SQLite não é reescrito: ele é a origem do que subiu. |
| Semeadura 409 com venda aberta | Cursor continua nulo. A próxima passagem tenta semear de novo e, ainda em 409, espera a venda fechar para baixar a loja inteira. |
| Semeadura com falha de rede | Cursor nulo. Nada do pacote remoto entra. |
| Venda `Open` com cursor de catálogo já preenchido | O `GET` de catálogo não sai. Preço pendente ainda sobe em `EnviarPrecosAsync`. Pessoas, usuários e fila seguem. |
| Timeout de 20 segundos ou rede na descida | O método de transporte devolve nulo ou a fase cai no `catch`. O cursor daquela leitura não anda. A passagem seguinte pede o mesmo intervalo. |
| `GET` de catálogo ou de pessoas com listas vazias | O cursor anda para o `UtcNow` do PDV. |
| Preço local pendente mais novo que a nuvem | `PrecoLocalMaisRecenteAsync` mantém `SalePrice` local. O restante do produto recebe o pacote, inclusive o saldo. |
| `POST /api/catalogo/precos` com data velha | MySQL devolve o preço atual. O PDV alinha o produto local a essa resposta e marca a operação sincronizada. |
| `POST` de preço com HTTP 400 | Operação recusada, `SyncError`, produto em falha de sincronização. |
| Pessoa com pendência local mais nova | `LocalMaisRecente` pula a linha. O cursor de pessoas ainda avança. |
| Usuário com o mesmo login e outro `Id` | `DeslocarLogin` e `ReapontarAsync` passam venda, caixa, movimento, estoque e auditoria para o id central. A linha local antiga sai. |
| Falha ao aplicar um usuário | Linhas já commitadas ficam. `UsuariosLidoEm` não anda, então a janela inteira volta. |
| Lote HTTP 400 | `RegistrarRecusa` e agregado em falha. O MySQL não grava aquele pedido. A venda aceita noutro `POST` permanece. |
| Documento rejeitado ou sem XML | A fila não chama a rede. A operação local fica sincronizada. |
| Mesmo `Id` de documento de novo | `AplicarEspelho` substitui o XML. A venda não é regravada por isso. |
| Lote com rede ou 5xx | `RegistrarFalha`. O agregado só marca falha se a operação chegou a `Error`. Continua elegível enquanto estiver `Pending`. |
| Mesmo `Id` de movimento de estoque de novo | `AplicarEspelho` sem `SomarDeltaDoProdutoAsync`. O saldo do MySQL não soma duas vezes. |
| `ProductId` vazio ou delta zero | `SomarDeltaDoProdutoAsync` volta sem mexer no produto. |
| Operação de saída cujo `UpdatedAt` mudou durante o HTTP | O resultado é descartado. A operação continua pendente para a passagem seguinte. |

## Capacidade

O ciclo foi feito para o incremental de uma loja: dezenas ou centenas de mudanças a cada 30 segundos. Uma leva de milhares no mesmo `desde` não converge.

A descida não é paginada. `CatalogoService.ObterAsync`, `PessoasService.ObterAsync` e `UsuariosService.CarregarAsync` materializam o intervalo inteiro. O `HttpClient` de `SyncHttpTransporte` espera 20 segundos. Estourar esse prazo devolve falha, o cursor não anda e a passagem seguinte pede os mesmos registros.

A gravação local acompanha linha a linha, num `DbContext` só:

- Catálogo: por produto, busca do `Id`, carga das categorias, `PrecoLocalMaisRecenteAsync` e `DeltasNaoAceitosAsync`. Esta última relê todas as operações de estoque ainda não sincronizadas a cada produto. Categorias e formas têm um `SaveChangesAsync`. Os produtos esperam o `SaveChangesAsync` do fim, com o SQLite ocupado para a venda.
- Pessoas: o JSON inteiro desce de uma vez, e `Foto` entra no corpo. A subida é um `POST` e um `SaveChangesAsync` no MySQL por pessoa.
- Usuários: uma transação por linha, e o cursor só anda se nenhuma falhou.
- Fila: um `POST /api/lotes` por operação, em série, cada um com `PosDbContext` novo. A espera de 30 segundos não começa enquanto essa série não termina.

Paginar o `GET` reduz o prazo e a memória da descida quando cada página é aplicada e o cursor avança até a última linha gravada, pelo par `UpdatedAt` + `Id`. Várias linhas de uma importação nascem com o mesmo `UpdatedAt`; avançar só pelo relógio corta o resto. A página ainda precisa ser gravada em lote. A subida continua um `POST` por operação: paginar a descida não muda a fila.
