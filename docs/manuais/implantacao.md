# Manual — Implantação da empresa

Uma instalação da `AcaiPos.Api` é uma empresa. Outra empresa é outra API e outro MySQL. As lojas dessa empresa moram no mesmo banco. O PDV, o hub e o Management continuam sendo de uma loja.

A linha da empresa nasce sozinha na primeira subida da API. Não há endpoint para criar ou renomear empresa, e não há script de migration para rodar. Loja e terminal nascem juntos em `POST /api/inscricoes`. O CNPJ fica na loja.

O primeiro funcionamento segue esta ordem.

```mermaid
flowchart TD
  mysql[MySQL vazio da empresa]
  api[Publicar AcaiPos.Api]
  saude["GET /api/saude"]
  empresa[Linha Empresas]
  loja1["POST /api/inscricoes loja 1 e terminal 1"]
  admin["POST /api/usuarios/inicial"]
  pdv[PDV grava endereço loja terminal e segredo]
  loja2["POST /api/inscricoes loja 2"]
  cnpj["PUT cnpj e assinatura Softaway"]
  mysql --> api --> saude --> empresa --> loja1 --> admin --> pdv --> loja2 --> cnpj
```

## O que publicar

| Peça | Projeto | Quantas vezes | Quem alcança |
| --- | --- | --- | --- |
| API da empresa | `src/AcaiPos.Api` | Uma por empresa | PDV, Management, hub e Contador |
| Diretório de assinaturas | `src/Softaway.Api` | Uma, da software house | O PC do contador |
| Caixa | `src/AcaiPos.Desktop` | Um por terminal | Esse caixa |
| Retaguarda | `src/AcaiPos.Management` | Uma cópia por pessoa de gestão | Esse PC |
| Hub da loja | `src/AcaiPos.Hub` | Um por loja, quando houver orçamento | Os caixas e a pré-venda dessa loja |

A segunda loja da mesma empresa usa a API que já está no ar. A publicação da Softaway, o restante do Contador, o hub e o terminal de cotação continuam nos manuais deles.

## 1. Publicar a API da empresa

Crie um MySQL vazio para essa empresa. No servidor, com o .NET 10:

```text
dotnet publish src/AcaiPos.Api/AcaiPos.Api.csproj -c Release -o C:\AcaiPos\Api
```

O processo precisa destas configurações antes de escutar. Troque os valores de desenvolvimento. Prefira variável de ambiente a deixar senha no arquivo copiado para o servidor.

| Configuração | Valor |
| --- | --- |
| `Central:Provider` | `MySql` |
| `ConnectionStrings:Central` | `Server=<host>;Port=3306;Database=<banco>;Uid=<usuario>;Pwd=<senha>;` |
| `Sync:ChaveAssinatura` | Pelo menos 32 caracteres. Assina o token do terminal, da pessoa e do contador |
| `Sync:ChaveAdmin` | Chave dos cadastros administrativos desta API. Não é a chave da Softaway |

Em variável de ambiente os nomes são `Central__Provider`, `ConnectionStrings__Central`, `Sync__ChaveAssinatura` e `Sync__ChaveAdmin`.

Se a connection string não tiver `CharSet=`, o programa acrescenta `;CharSet=utf8mb4`. Sem `ConnectionStrings:Central`, sem `Sync:ChaveAssinatura` ou sem `Sync:ChaveAdmin`, a API não sobe.

O site precisa de um endereço público em HTTPS, sem barra no final. Exemplo: `https://api.empresa.example`. Esse endereço é o que o PDV, o Management e a assinatura da Softaway vão usar.

## 2. Conferir se a API está no ar

```http
GET https://api.empresa.example/api/saude
X-Chave-Admin: <Sync:ChaveAdmin>
```

A resposta 200 traz `{ "online": true }`. Chave ausente ou diferente responde 401, sem corpo útil.

O Swagger em `https://api.empresa.example/swagger` mostra os mesmos caminhos. A consulta de saúde é a prova de que o processo escuta e aceita a chave desta API.

Nessa subida a API cria o que falta no MySQL, inclusive a tabela `Empresas` e uma linha. Com o banco ainda sem loja, o nome dessa linha é `Empresa`. Guarde o endereço. O passo seguinte usa a mesma chave.

## 3. Inscrever a primeira loja e o primeiro terminal

Loja e terminal nascem na mesma chamada. O código da loja é gravado em maiúsculas.

```http
POST https://api.empresa.example/api/inscricoes
X-Chave-Admin: <Sync:ChaveAdmin>

{
  "codigoLoja": "LOJA-01",
  "nomeLoja": "Açaí Prime Centro",
  "codigoTerminal": "PDV-01",
  "nomeTerminal": "Caixa 1"
}
```

A resposta 200 traz três valores:

| Campo | O que guardar |
| --- | --- |
| `lojaId` | Identificador da loja na central. É o que o PDV grava no campo Loja |
| `terminalId` | Identificador deste terminal. É o que o PDV grava no campo Terminal |
| `segredo` | Segredo deste terminal. Sai uma vez. O PDV grava com DPAPI |

A loja fica ligada à empresa que a subida criou. Nenhum corpo envia o id da empresa. O token do terminal, pedido depois pelo PDV, carrega `store_id` e `empresa_id` lidos da loja no servidor.

Chave errada responde 401. Código de loja, nome, código de terminal ou nome de terminal vazio responde 400.

## 4. Criar o administrador da empresa

Uma vez, com o `lojaId` do passo 3. A senha tem no mínimo 8 caracteres. O PIN é o do caixa.

```http
POST https://api.empresa.example/api/usuarios/inicial
X-Chave-Admin: <Sync:ChaveAdmin>

{
  "lojaId": "<lojaId da inscrição>",
  "nome": "Administrador",
  "username": "admin",
  "senha": "senha-admin",
  "pin": "1234"
}
```

A resposta traz o usuário, o papel `Administrator` e as permissões. Não traz hash. O login é único na API, guardado em minúsculas.

Esse usuário recebe vínculo em toda loja que já existir. Na primeira produção só existe a loja do passo 3. A segunda chamada para a mesma loja responde 409, `A loja já tem usuários.` Gerente e operador nascem depois, no Management, em `POST /api/usuarios`. O mapa de papéis está em [identidade.md](identidade.md).

Troque a senha e o PIN de exemplo antes de abrir o caixa para a loja.

## 5. Gravar a inscrição no PDV

No caixa, em **Configurações**, seção **Sincronização**, preencha e use **Gravar inscrição**:

| Campo na tela | Valor |
| --- | --- |
| Endereço da API | `https://api.empresa.example`, sem barra no final |
| Loja | `lojaId` do passo 3 |
| Terminal | `terminalId` do passo 3 |
| Segredo | `segredo` do passo 3 |

O segredo não volta para a tela. Numa gravação seguinte, deixe o campo vazio para mantê-lo. O aviso diz `Segredo já gravado neste PDV. Deixe o campo vazio para mantê-lo.`

Com a inscrição completa, o ciclo de 30 segundos desce o cadastro e sobe a fila. O login do operador continua sendo o PIN local. O primeiro caixa, com a empresa ainda sem categoria, produto ou forma de pagamento, semeia o mestre que está no SQLite dele. O preço e o saldo desse pedido ficam nesta loja. Cada outra loja que já existir recebe uma cópia desse preço e saldo zero.

Espere um ciclo e entre no caixa com o PIN do administrador. A tela **Usuários** do PDV inscrito fica só leitura.

## 6. Entrar no Management

No **Endereço da API**, use o mesmo `https://api.empresa.example`. Entre com o usuário e a senha do passo 4. O PIN não entra aqui.

O administrador cadastra gerente e operador. Cada pessoa nova, e cada troca de papel, grava o mesmo vínculo em todas as lojas da empresa. Quem tem `gestao.entrar` em mais de uma loja entra na loja de criação mais antiga. Não há tela para trocar de loja na sessão.

## 7. Inscrever a segunda loja

Outra chamada na mesma API, com outro código de loja e o terminal dessa loja.

```http
POST https://api.empresa.example/api/inscricoes
X-Chave-Admin: <Sync:ChaveAdmin>

{
  "codigoLoja": "LOJA-02",
  "nomeLoja": "Açaí Prime Shopping",
  "codigoTerminal": "PDV-01",
  "nomeTerminal": "Caixa 1"
}
```

Guarde o `lojaId`, o `terminalId` e o segredo novos. A loja entra na empresa que já existe. Os usuários que já estavam na empresa ganham vínculo nela, com o papel que já tinham. Se a empresa já tem produto, a loja recebe a cópia do preço mais antigo de cada um e saldo zero.

Não repita `POST /api/usuarios/inicial`. A loja nova já tem usuários, e a resposta é 409, `A loja já tem usuários.`

No PDV dessa loja, grave o endereço da mesma API e os três valores desta inscrição. Sem venda aberta, a primeira sincronização recebe 409, `Loja já possui cadastro.`, e baixa os ids da empresa. Preço e saldo que descem são os desta loja. Com venda aberta, o cursor de catálogo continua vazio até a venda fechar.

O mesmo código de loja com outro código de terminal não cria loja. Cria outro terminal e outro segredo. Exemplo: `LOJA-01` de novo, com `codigoTerminal` `PDV-02`. Use esse `terminalId` e esse segredo só naquele caixa.

## 8. Gravar o CNPJ de cada loja

O CNPJ é o da loja, 14 dígitos. Ele não mora no cadastro do caixa e não sobe no sincronismo. Uma empresa com duas lojas tem dois CNPJs, os dois nesta API.

```http
PUT https://api.empresa.example/api/contador/lojas/<lojaId>/cnpj
X-Chave-Admin: <Sync:ChaveAdmin>

{
  "cnpj": "11444777000161"
}
```

`11444777000161` aqui é ilustração. Use o CNPJ do certificado que o contador dessa loja vai apresentar. A resposta vazia com status 200 confirma. Repita o `PUT` com o `lojaId` da outra loja e o CNPJ dela.

Na `Softaway.Api`, cada CNPJ tem a própria assinatura e o mesmo `enderecoApi`: o endereço desta API, sem barra no final. A publicação da Softaway, a chave `Softaway:ChaveAdmin` e o aplicativo do contador estão em [contador.md](contador.md).

```http
POST https://softaway.example/api/assinaturas
X-Chave-Admin: <Softaway:ChaveAdmin>

{
  "cnpj": "11444777000161",
  "nome": "Açaí Prime Centro",
  "enderecoApi": "https://api.empresa.example",
  "ativa": true
}
```

## Hub e cotação

Quando a loja for usar orçamento, publique um `AcaiPos.Hub` para essa loja. Ele lê a vista da loja do token: o mestre da empresa e o preço e o saldo dela. No PDV, o campo **Endereço do hub da loja** aponta para esse hub. O terminal de cotação fala só com o hub e está em [terminal-cotacao.md](terminal-cotacao.md).

## O que não fazer

- Publicar uma segunda `AcaiPos.Api` para a segunda loja da mesma empresa. A segunda loja é outra inscrição.
- Inserir uma segunda linha em `Empresas`. A inscrição sempre usa a empresa que já está no banco.
- Chamar `POST /api/usuarios/inicial` de novo para a loja nova.
- Semear no caixa da segunda loja um catálogo com ids diferentes dos da empresa. A descida adota os ids que a API já tem.
- Mandar `empresa_id` no corpo de um pedido. A API lê a empresa da loja do token ou do `lojaId` da inscrição.
