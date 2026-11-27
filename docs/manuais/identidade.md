# Manual — Identidade da loja

Este manual descreve o que passou a existir neste build: diretório central de pessoas, token de pessoa, descida de usuários para o PDV e login real do Management.

O login do operador na tela do caixa continua o de [docs/fluxos/01-login.md](../fluxos/01-login.md). O que muda nesse caminho é a origem do cadastro, quando o terminal está inscrito, e a checagem de permissão.

Não há migration para rodar. A API cria `Users` e `VinculosLoja` ao subir, se essas tabelas ainda não existirem. O PDV acrescenta `Users.Permissoes` e `InscricoesTerminais.UsuariosLidoEm` ao abrir.

## Duas credenciais

| Credencial | Quem apresenta | Onde vale | O que carrega |
| --- | --- | --- | --- |
| Terminal | Segredo de inscrição, guardado com DPAPI no PDV | `POST /api/tokens` troca o segredo por um JWT de audiência `acaipos-terminal` | `sub` = terminal, `store_id` = loja. Vida curta (`Sync:TokenMinutos`, 15 por omissão). Serve para sincronizar. |
| Pessoa | Usuário e senha | `POST /api/sessoes` devolve um JWT de audiência `acaipos-pessoa` | `sub` = pessoa, `store_id`, `papel` e um claim `permissao` por código. Vida de 8 horas. Serve para o Management. |

O PIN do caixa não sobe para a API. A sessão da pessoa recusa um corpo que só tenha PIN: o campo é `senha`.

O login do usuário é único em toda a central, guardado em minúsculas. A loja da pessoa está no vínculo `VinculosLoja`, com o papel `Operator`, `Manager` ou `Administrator`.

## O que cada papel pode

O mapa está em `AcaiPos.Domain`, classe `PermissoesDoPapel`. Mudar o que um gerente pode fazer é alteração desse mapa, não de tela.

| Permissão | Operador | Gerente | Administrador | Onde aparece |
| --- | --- | --- | --- | --- |
| `venda.desconto` | | sim | sim | Desconto no PDV, direto ou com PIN de supervisor |
| `venda.cancelar` | | sim | sim | Cancelar venda no PDV |
| `catalogo.gerir` | | sim | sim | Catálogo no PDV |
| `usuarios.gerir` | | | sim | Tela de usuários no PDV e no Management |
| `gestao.entrar` | | sim | sim | Entrar no Management |

Qualquer usuário ativo abre o caixa. Isso não é uma permissão à parte.

No PDV, se a coluna `Permissoes` estiver vazia, a checagem deriva do papel. É o caso do caixa que ainda não recebeu a descida, inclusive o seed `operador` / `gerente` / `admin` com PIN `1234`. Quando a descida grava os códigos, a coluna passa a valer.

## Possibilidades de uso

1. **Caixa sem API.** O terminal não está inscrito. O administrador local continua criando usuários no PDV. O login é o PIN local. Nada deste manual central entra nesse caixa.
2. **Primeiro administrador da empresa.** A loja já foi inscrita e a empresa ainda não tem ninguém na central. A chave `X-Chave-Admin` cria esse administrador, com senha e PIN. O vínculo vale para todas as lojas. A ordem está em [implantacao.md](implantacao.md).
3. **Retaguarda.** Gerente ou administrador entra no Management com a senha. O administrador cadastra as outras pessoas da loja. O gerente entra e vê o shell; o menu **Usuários** não aparece, e a API recusa o cadastro.
4. **Caixa inscrito.** O ciclo de sincronização desce os usuários da loja. O operador entra com o PIN local, com ou sem rede. A tela de usuários do PDV fica só leitura.
5. **Supervisor no caixa.** Quem não tem `venda.desconto` ou `venda.cancelar` pede o usuário e o PIN de alguém que tenha. A conferência é local, no SQLite, contra o hash descido.
6. **Lote de vendas.** O terminal envia o lote com o id do operador. A API aceita um id que ainda só existe naquele caixa. Recusa um id que já está vinculado a outra loja.

Vários CNPJs são várias lojas da mesma API. Cada loja guarda o seu em `PUT /api/contador/lojas/{id}/cnpj`. Ficam de fora deste build: terminal de cotação, renovação do token de pessoa sem novo login, rotação do segredo do terminal e editor de permissão na tela.

## Direção 1 — Inscrever a loja e criar o primeiro administrador

A inscrição já existia. Ela devolve `lojaId`, `terminalId` e o segredo, uma vez. O bootstrap usa esse `lojaId`.

```http
POST /api/inscricoes
X-Chave-Admin: <Sync:ChaveAdmin>

{
  "codigoLoja": "LOJA-01",
  "nomeLoja": "Açaí Prime Centro",
  "codigoTerminal": "PDV-01",
  "nomeTerminal": "Caixa 1"
}
```

```http
POST /api/usuarios/inicial
X-Chave-Admin: <Sync:ChaveAdmin>

{
  "lojaId": "<lojaId da inscrição>",
  "nome": "Administrador",
  "username": "admin",
  "senha": "senha-admin",
  "pin": "1234"
}
```

A senha tem no mínimo 8 caracteres. O PIN é o do caixa. A resposta traz o usuário, o papel `Administrator` e as permissões. Não traz hash.

Grave o segredo do terminal na tela de sincronização do PDV, junto com o endereço da API, a loja e o terminal. Sem isso o caixa não desce usuários.

```mermaid
flowchart TD
    insc[POST /api/inscricoes]
    segredo[Resposta com lojaId e segredo]
    boot[POST /api/usuarios/inicial]
    admin[Administrador da loja]
    pdv[PDV grava a inscrição]
    insc --> segredo --> boot --> admin
    segredo --> pdv
```

## Direção 2 — Entrar no Management e cadastrar pessoas

Abra o AcaiPos Management. A tela pede endereço da API, usuário e senha. O endereço fica nas preferências (`acaipos.management.api`) e reaparece na próxima abertura.

O botão **Entrar** chama `POST /api/sessoes`. Com sucesso, o shell abre no nome da pessoa. Quem tem `usuarios.gerir` vê **Cadastros → Usuários**.

Na tela de usuários: lista da loja, **Novo usuário** ou **Editar**, depois **Salvar**. **Voltar** retorna ao shell de amostra. O catálogo de amostra desse shell não é o cadastro real.

Campos: nome, login, papel (`Operador`, `Gerente`, `Administrador`), PIN, senha do retaguarda e ativo. Na criação o PIN é obrigatório. A senha é opcional: sem ela a pessoa opera o caixa e não entra no Management. Na edição, PIN ou senha em branco mantêm o valor atual.

O mesmo efeito pela API, com o token de pessoa no header `Authorization: Bearer`:

```http
POST /api/usuarios

{
  "nome": "Operador",
  "username": "operador",
  "papel": "Operator",
  "pin": "1234",
  "senha": null,
  "isActive": true
}
```

`PUT /api/usuarios/{id}` atualiza. `GET /api/usuarios` com o token de pessoa lista a loja do token, sem hash de PIN e sem senha. Papéis no JSON: `Operator`, `Manager`, `Administrator`.

O token de pessoa dura 8 horas. Não há refresh: ao expirar, entre de novo. `POST /api/sessoes` e `POST /api/tokens` compartilham o limite de 10 pedidos por minuto por IP.

```mermaid
flowchart TD
    tela[Login do Management]
    sessoes[POST /api/sessoes]
    shell[Shell]
    menu[Cadastros, Usuários]
    gravar[POST ou PUT /api/usuarios]
    tela --> sessoes
    sessoes -->|200 e gestao.entrar| shell
    shell -->|usuarios.gerir| menu --> gravar
```

## Direção 3 — Descer os usuários e entrar no caixa

Com a inscrição completa, o ciclo em background do PDV chama `GET /api/usuarios` com o token do terminal, usando o cursor `UsuariosLidoEm`. A resposta traz `pinHash`, papel, permissões, ativo e as datas. Não traz senha.

O caixa grava essas linhas no SQLite. Se o mesmo login já existia com outro id, as vendas, o caixa, o estoque e a auditoria que apontavam o id antigo passam a apontar o id central, e a linha antiga sai. Usuário que só existe naquele PDV permanece.

O operador entra como antes: usuário e PIN na grade do caixa. A conferência é no SQLite. A rede pode estar fora.

Se o terminal está inscrito, a tela **Usuários** do PDV lista e avisa que o cadastro vem da central. Salvar, novo e desativar ficam ocultos. Sem inscrição, essa tela continua criando e editando no arquivo local.

```mermaid
flowchart TD
    ciclo[Ciclo do PDV]
    tokens[POST /api/tokens]
    get[GET /api/usuarios]
    sqlite[SQLite local]
    pin[Login com PIN]
    ciclo --> tokens --> get --> sqlite --> pin
```

## Direção 4 — Desconto e cancelamento no caixa

Quem tem a permissão aplica o desconto ou cancela direto. Quem não tem informa usuário e PIN de alguém ativo, não excluído, cujo PIN confere e que tenha `venda.desconto` ou `venda.cancelar`. O PIN do supervisor fica na tela até a venda terminar e não é enviado à API.

## Desvios da sessão

`POST /api/sessoes`. Corpo `{ "username", "senha" }`.

| Condição | HTTP | Mensagem |
| --- | --- | --- |
| Usuário vazio, senha vazia, usuário inexistente, excluído, inativo, sem senha gravada, senha errada, ou papel sem `gestao.entrar` | 401 | `Usuário ou senha inválidos.` |
| Quinta senha errada, ou tentativa enquanto o bloqueio vale | 401 | `Usuário bloqueado. Tente mais tarde.` |
| Mais de 10 trocas de credencial por minuto no mesmo IP | 429 | Sem corpo útil. O Management mostra `Muitas tentativas. Espere um minuto.` |
| API fora ou endereço inválido | | Management: `Não foi possível falar com a API.` |

A senha errada soma uma falha. Na quinta, o bloqueio dura 15 minutos. Senha certa depois do prazo zera o contador e entra. Usuário inexistente, inativo ou sem senha não soma falha. Operador com senha gravada também não entra: falta `gestao.entrar`, e a mensagem é a de credencial inválida.

Quem tem `gestao.entrar` em mais de uma loja entra na loja de `CreatedAt` mais antigo. A sessão continua sendo de uma loja.

```mermaid
flowchart TD
    pedido[POST /api/sessoes]
    invalido[401 Usuário ou senha inválidos.]
    bloqueado[401 Usuário bloqueado.]
    ok[200 JWT da loja mais antiga]
    pedido -->|sem conta utilizável ou senha errada antes da quinta| invalido
    pedido -->|quinta falha ou prazo vigente| bloqueado
    pedido -->|senha certa e gestao.entrar| ok
```

## Desvios do primeiro administrador

`POST /api/usuarios/inicial`, header `X-Chave-Admin`.

| Condição | HTTP | Mensagem |
| --- | --- | --- |
| Chave ausente ou diferente de `Sync:ChaveAdmin` | 401 | Sem mensagem |
| `lojaId` vazio ou loja inexistente | 400 | `Loja não encontrada.` |
| A loja já tem algum vínculo | 409 | `A loja já tem usuários.` |
| Login já usado em qualquer loja | 409 | `Login já cadastrado.` |
| Senha com menos de 8 caracteres | 400 | `Senha deve ter pelo menos 8 caracteres.` |
| PIN vazio | 400 | `PIN é obrigatório.` |
| Login vazio | 400 | `Login é obrigatório.` |

O segundo administrador, o gerente e o operador nascem em `POST /api/usuarios`, não num segundo bootstrap.

## Desvios do cadastro com token de pessoa

`GET`, `POST /api/usuarios` e `PUT /api/usuarios/{id}`. A loja é a do token. O corpo não escolhe loja.

| Condição | HTTP | Mensagem |
| --- | --- | --- |
| Token ausente, expirado ou de terminal no POST/PUT | 401 | |
| Token de pessoa sem `usuarios.gerir` | 403 | `Sem permissão para gerenciar usuários.` |
| PUT de id que não está na loja do token | 404 | `Usuário não encontrado.` |
| Login repetido | 409 | `Login já cadastrado.` |
| Criação sem PIN, senha curta ou login vazio | 400 | As mesmas mensagens do bootstrap |

`GET /api/usuarios` com token de terminal devolve a descida da `store_id` do token, inclusive inativos e excluídos alterados desde `desde`. Com token de gerente, a lista de gestão responde 403. Com token de administrador, a lista não inclui excluídos e não inclui `pinHash`.

## Desvios do caixa

| Condição | O que o PDV faz |
| --- | --- |
| Terminal sem inscrição | Cadastro local segue valendo. A descida não roda. |
| Inscrição completa e rede fora | O ciclo não avança `UsuariosLidoEm`. O PIN dos usuários já gravados continua entrando. |
| Terminal inscrito e alguém tenta salvar usuário | `Usuários desta loja vêm da central. O cadastro no PDV é só leitura.` |
| Usuário inativo ou excluído na descida | O login local recusa. Inativo: `Usuário inativo.` Excluído ou PIN errado: `Usuário ou PIN inválido.` |
| Mesmo login local com outro id | Ids de venda, caixa, estoque e auditoria são reapontados para o id central. |
| Usuário só local, sem par na central | Permanece no SQLite e ainda entra com o PIN. |

O lote sobe com o token do terminal. Se o `operatorId` da venda, do caixa ou do estoque já tem vínculo e nenhum vínculo é desta loja, a API responde 400 com `Operador de outra loja.` Um id desconhecido na central segue aceito.

```mermaid
flowchart TD
    aberto[PDV aberto]
    insc{Inscrição completa?}
    local[Cadastro de usuários no próprio caixa]
    rede{API alcançável?}
    desce[Desce usuários da loja]
    login[PIN no SQLite]
    aberto --> insc
    insc -->|não| local --> login
    insc -->|sim| rede
    rede -->|não| login
    rede -->|sim| desce --> login
```

## O que conferir depois de subir

A ordem de primeira produção está em [implantacao.md](implantacao.md). O administrador inicial é um só para a empresa. A segunda loja herda esse usuário. Não repita o bootstrap.

1. Reinicie a API. As tabelas centrais aparecem sem comando de migration.
2. Abra o PDV uma vez, para as colunas novas do SQLite.
3. Inscreva a loja, se ainda não houver `lojaId`.
4. Crie o primeiro administrador com a chave admin, uma vez para a empresa.
5. Entre no Management com essa senha e cadastre o operador, só com PIN.
6. Com o PDV inscrito e a rede no ar, espere o ciclo e entre no caixa com o PIN desse operador.
7. Confira que a tela de usuários do PDV inscrito não oferece salvar.
