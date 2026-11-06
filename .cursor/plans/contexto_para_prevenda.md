# Contexto para o plano de pré-venda

Resumo do que este trabalho gravou no código depois que o plano [Pre-venda no PDV](pre-venda_no_pdv_2e853a90.plan.md) foi escrito. Serve para decidir se aquele plano ainda vale no estágio atual. Não descreve o hub nem o orçamento: isso continua só no plano de pré-venda.

## O que não mudou e o plano de saldo pode manter

A descida do catálogo continua assim: produto que já existe no PDV não recebe o `StockQuantity` da nuvem. [LoteService.UpsertEstoqueAsync](../../src/AcaiPos.Api/Services/LoteService.cs) continua só gravando o movimento. A soma do delta na nuvem e a recomposição do saldo local com movimentos ainda não aceitos não foram feitas.

`Sale` continua não servindo de orçamento. [Sale.Create](../../src/AcaiPos.Domain/Entities/Sale.cs) ainda exige caixa, operador, loja, terminal e ticket. A venda ainda nasce na conclusão, dentro de `PrepararVendaAsync`.

O ciclo de 30 segundos continua falando direto com a API remota. O hub não deve reutilizar [SincronizadorFila](../../src/AcaiPos.Infrastructure/Sync/SincronizadorFila.cs): a primeira passagem do catálogo semeia, e a de pessoas envia pendências antes de descer.

## Identidade da loja

`Stores.Id` no SQLite do PDV e `Stores.Id` no MySQL são registros diferentes. O semeado local nasce com `Guid.NewGuid()`. A inscrição procura a loja pelo código e devolve o id da central. Esse valor fica em `InscricoesTerminais.LojaId`. O token do terminal carrega esse `store_id`. O lote sobe com esse `StoreId`, não com o id da tabela local.

Qualquer leitura do hub (`GET` com o token do terminal) tem de usar a loja da inscrição. Cruzar com `Stores.Id` do arquivo do caixa não encontra a loja.

## Cliente e vendedor na venda

São duas pessoas, papéis separados do operador logado.

| Papel | Onde vive | Na venda |
| --- | --- | --- |
| Operador | `User` do caixa, `OperatorId` | Quem abre o caixa e conclui a venda |
| Comprador | `Cliente` | `ClienteId` e `ClienteNome`, os dois opcionais |
| Atendente | `Vendedor` | `VendedorId` e `VendedorNome`, os dois opcionais |

Limpar um não mexe no outro. Escolher vendedor não preenche comprador. Os nomes ficam no cupom. Não há chave estrangeira da venda para a pessoa: a venda pode subir se a linha da pessoa ainda não chegou.

`PrepararVendaAsync`, `CompleteSaleAsync` e `NfceService.ConcluirVendaAsync` receberam `clienteId`, `clienteNome`, `vendedorId` e `vendedorNome` opcionais, depois do `CancellationToken`. A tela guarda a escolha no view model e só aplica na conclusão, com a venda ainda aberta. Depois da venda concluída, a escolha é limpa.

O plano de pré-venda diz que a importação copia os itens para a venda aberta sem mudar a conclusão. Se o orçamento tiver comprador ou atendente, essa cópia precisa entregar os quatro valores nesses parâmetros. Sem isso, a venda concluída sai sem comprador e sem atendente. O atendente do salão é `Vendedor`, não o `User` operador e não o `Cliente`.

## Pessoas no ciclo

`SincronizadorPessoas` sobe e desce `Cliente` e `Vendedor` antes do lote da venda. A descida não espera a venda fechar. A `UpdatedAt` mais nova vence a linha inteira, inclusive foto nula. Cursores separados: `ClientesLidoEm` e `VendedoresLidoEm`. `GET` e `POST` em `/api/clientes` e `/api/vendedores`, com `desde` no `GET`. O terminal usa o bearer de `/api/lotes`. O Postman ainda grava com `X-Chave-Admin` e o `LojaId` do corpo. O `POST` continua enviando a `UpdatedAt` do cliente. Foto até 256 KB. Documento só com 11 ou 14 dígitos.

`ISyncTransporte` ganhou `EnviarPessoaAsync` e `ObterPessoasAsync`. Um cliente HTTP novo que implemente a interface inteira precisa desses métodos. O plano já evita reutilizar o sincronizador do PDV no hub; a leitura do hub pode chamar os mesmos `GET`.

## Usuários da central

Isso não está no plano de pré-venda. O ciclo, ainda antes do lote da venda, chama [SincronizadorUsuarios](../../src/AcaiPos.Infrastructure/Sync/SincronizadorUsuarios.cs): `GET /api/usuarios` com o token do terminal e o cursor `UsuariosLidoEm`. A resposta traz `pinHash`, papel e permissões. Não traz senha. O login do caixa continua sendo usuário e PIN no SQLite.

O construtor de `SincronizadorFila` agora exige `SincronizadorUsuarios`. A ordem do ciclo é catálogo, pessoas, usuários e só então o lote.

Quando o login central já existe no PDV com outro id, o fluxo é:

1. O login local é deslocado para `~` mais um Guid, em [User.DeslocarLogin](../../src/AcaiPos.Domain/Entities/User.cs). O corte em 60 caracteres foi removido: a string tem 33 caracteres e o corte lançava `ArgumentOutOfRangeException`.
2. A pessoa central é gravada com o id remoto.
3. `OperatorId` e os ids opcionais de cancelamento e fechamento são atualizados com `ExecuteUpdate` em vendas, caixas, movimentos de caixa, movimentos de estoque e auditoria. O grafo `Operator` não é carregado.
4. A linha local é apagada.

Essa troca reescreve o operador de vendas já gravadas, inclusive concluídas. Um orçamento importado que grave `OperatorId` com o id local do caixa pode ver esse id trocado no ciclo seguinte, se o login central for o mesmo do usuário semeado (`admin`).

Uma pessoa que falha não interrompe as seguintes. A falha vai para o log (`Usuário {id} não desceu.`). `UsuariosLidoEm` só avança quando todas as linhas da resposta foram aplicadas. Resposta nula ou erro de rede não avança o cursor. O nome igual não dispara essa troca; o índice único é `Users.Username`.

O primeiro administrador da central nasce em `POST /api/usuarios/inicial`, com `X-Chave-Admin` e o `lojaId` da inscrição, enquanto a loja não tem usuários. A senha tem no mínimo 8 caracteres. O Management entra por `POST /api/sessoes` com essa senha. O admin semeado no PDV (`admin` / PIN) não entra no Management. Sem senha, a pessoa opera o caixa e não entra no retaguarda.

O plano de pré-venda deixa o terminal de orçamento sem SQLite e sem login de caixa. A descida de usuários é do PDV. O hub só precisa dessa leitura se o salão for escolher o operador do caixa. O atendente do orçamento, se existir, é vendedor.

## Onde o plano de pré-venda deve ser revisto

- A importação do orçamento, se carregar comprador ou atendente, tem de passar pelos parâmetros novos da conclusão. Copiar só os itens deixa a venda sem esses vínculos.
- Não tratar vendedor como operador nem como cliente.
- Não usar `Stores.Id` do SQLite como loja da API ou do hub.
- Não montar um `SincronizadorFila` no hub: a assinatura mudou e o ciclo também envia pessoas e aplica usuários.
- A troca de login igual reescreve `OperatorId` de venda e caixa. Se o orçamento ou a venda importada guardar o id do usuário local, esse id pode deixar de existir depois da descida.
- Saldo da nuvem, hub, orçamento e terminal sem SQLite continuam por fazer. Este trabalho não os implementou.
