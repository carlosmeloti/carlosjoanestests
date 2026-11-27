# Manual — Implantação do Contador

O Contador consulta vendas com NFC-e e baixa o XML. São três peças: a API da Softaway, uma só para a software house; a API do cliente, a mesma `AcaiPos.Api` que o PDV já usa; e o executável `AcaiPos.Contador.exe` no PC do contador.

O certificado A1 não sai da máquina do contador. A Softaway recebe o CNPJ e devolve o endereço da API daquele cliente. A API do cliente só atende depois que a loja tem esse CNPJ gravado.

Não há migration do EF para rodar. Cada API cria o que falta ao subir.

## O que publicar

| Peça | Projeto | Quantas vezes | Quem alcança |
| --- | --- | --- | --- |
| Diretório de assinaturas | `src/Softaway.Api` | Uma, da software house | O PC do contador |
| API da empresa | `src/AcaiPos.Api` | Uma por empresa, a que o PDV já sincroniza | O PDV e o PC do contador |
| Aplicativo | `src/AcaiPos.Contador` | Uma cópia da pasta publicada em cada PC de contador | Só esse PC |

O Management não entra neste caminho. O acesso é o A1.

## 1. Publicar a API da Softaway

No servidor da software house, com o .NET 10:

```text
dotnet publish src/Softaway.Api/Softaway.Api.csproj -c Release -o C:\AcaiPos\Softaway
```

O processo precisa destas configurações. Troque os valores de desenvolvimento antes de publicar. Prefira variável de ambiente a deixar senha no arquivo copiado para o servidor.

| Configuração | Valor |
| --- | --- |
| `Softaway:Provider` | `MySql` |
| `ConnectionStrings:SoftawayDB` | `Server=<host>;Port=3306;Database=SoftDB;Uid=<usuario>;Pwd=<senha>;` |
| `Softaway:ChaveAdmin` | Segredo que só a software house usa no `POST /api/assinaturas` |

Em variável de ambiente os nomes são `Softaway__Provider`, `ConnectionStrings__SoftawayDB` e `Softaway__ChaveAdmin`.

Se a connection string não tiver `CharSet=`, o programa acrescenta `;CharSet=utf8mb4`. Sem `ConnectionStrings:SoftawayDB` ou sem `Softaway:ChaveAdmin`, a API não sobe.

Ao subir, `EnsureCreated` cria o banco vazio e `AssinaturaSchema` cria a tabela `Assinaturas` se ela ainda não existir. Não rode script à parte para criar a tabela.

O site precisa de um endereço público em HTTP ou HTTPS, o mesmo que o contador vai digitar. Confira no navegador:

```text
https://softaway.example/swagger
```

Um CNPJ que ainda não está no diretório responde 404:

```text
GET https://softaway.example/api/assinaturas/11444777000161
```

O corpo é `{ "mensagem": "Assinatura não encontrada." }`. Isso confirma que a API está no ar.

## 2. Publicar a API do cliente

É a API que o caixa já usa. Uma instalação é uma empresa. A ordem de publicar, inscrever lojas e terminais e gravar o CNPJ está em [implantacao.md](implantacao.md). A segunda loja é outra inscrição nessa mesma API, com o próprio CNPJ. Cada CNPJ tem a própria assinatura na Softaway e o mesmo `enderecoApi`. Não publique uma segunda API para o contador nem para a segunda loja. Se a API já está no ar, siga para o passo 3 e use o endereço que o PDV sincroniza.

```text
dotnet publish src/AcaiPos.Api/AcaiPos.Api.csproj -c Release -o C:\AcaiPos\Api
```

| Configuração | Valor |
| --- | --- |
| `Central:Provider` | `MySql` |
| `ConnectionStrings:Central` | Banco MySQL dessa empresa |
| `Sync:ChaveAssinatura` | Pelo menos 32 caracteres. Assina o token do contador |
| `Sync:ChaveAdmin` | Chave dos cadastros administrativos desta API. Não é a chave da Softaway |

Ao subir, a API acrescenta a coluna `Stores.Cnpj` se o banco já existia sem ela.

O endereço público desta API, sem `/swagger` e sem barra no final, é o `enderecoApi` do passo 4. Exemplo: `https://api.loja.example`.

Do PC do contador, o navegador precisa abrir `https://api.loja.example/swagger`. Se não abre, o Contador também não entra.

## 3. Vincular o CNPJ na loja

O CNPJ é o do e-CNPJ do contador, 14 dígitos, com o dígito verificador. Ele não está no cadastro do caixa e não sobe no sincronismo.

Se a loja ainda não foi inscrita, inscreva e guarde o `lojaId`:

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

A resposta traz `lojaId`, `terminalId` e o segredo do terminal, uma vez. O segredo continua sendo o do PDV. O Contador não usa esse segredo.

Loja que o PDV já usa: use o `lojaId` daquela inscrição. Não inscreva a loja de novo.

Grave o CNPJ nessa loja:

```http
PUT /api/contador/lojas/<lojaId>/cnpj
X-Chave-Admin: <Sync:ChaveAdmin>

{
  "cnpj": "11444777000161"
}
```

`11444777000161` aqui é ilustração. Use o CNPJ do certificado que o contador vai apresentar. A resposta vazia com status 200 confirma. `CNPJ já vinculado a outra loja.` significa que outro `lojaId` deste banco já tem esse número. `Loja não encontrada.` significa que o `lojaId` não é desta API.

## 4. Cadastrar a assinatura na Softaway

O cadastro é uma linha em `Assinaturas`, no banco `SoftDB`. O caminho normal é a API da Softaway: o `POST` grava ou atualiza essa linha. O `INSERT` abaixo é o mesmo cadastro feito direto na tabela. Faça um dos dois. Os dois com o mesmo CNPJ não criam duas linhas; o `POST` substitui a linha existente.

Pela API, no endereço publicado no passo 1:

```http
POST /api/assinaturas
X-Chave-Admin: <Softaway:ChaveAdmin>

{
  "cnpj": "11444777000161",
  "nome": "Açaí Prime Centro",
  "enderecoApi": "https://api.loja.example",
  "ativa": true
}
```

`enderecoApi` é o endereço do passo 2, absoluto, `http` ou `https`. A API recusa corpo com arquivo ou senha de certificado. Chave errada responde 401. CNPJ inválido, nome vazio ou endereço sem `http://` ou `https://` respondem 400 com `mensagem`.

Direto na tabela, no MySQL da Softaway:

```sql
INSERT INTO Assinaturas (Cnpj, Nome, EnderecoApi, Ativa, ValidaAte)
VALUES ('11444777000161', 'Açaí Prime Centro', 'https://api.loja.example', 1, NULL);
```

| Coluna | O que guardar |
| --- | --- |
| `Cnpj` | 14 dígitos, chave da linha. O mesmo CNPJ do passo 3 e do A1 |
| `Nome` | Nome que o Contador mostra no combo. Até 160 caracteres |
| `EnderecoApi` | Endereço da API do cliente, sem barra no final. Até 300 caracteres |
| `Ativa` | `1` para valer. `0` some da consulta |
| `ValidaAte` | `NULL` não vence. Uma data no passado também some da consulta |

Confira a consulta que o aplicativo vai fazer. Sem cabeçalho de admin:

```text
GET https://softaway.example/api/assinaturas/11444777000161
```

A resposta 200 traz `cnpj`, `nome` e `enderecoApi`. 404 indica CNPJ ausente, assinatura inativa ou `ValidaAte` vencida.

## 5. Instalar o executável

O Contador é MAUI Windows solto (`WindowsPackageType` None), `net10.0-windows10.0.19041.0`. O PC do contador precisa de Windows 10, compilação 17763 ou mais nova.

Publique uma pasta autossuficiente, para esse PC não depender de runtime instalado à parte:

```text
dotnet publish src/AcaiPos.Contador/AcaiPos.Contador.csproj -c Release -f net10.0-windows10.0.19041.0 -r win-x64 -p:SelfContained=true -p:WindowsAppSDKSelfContained=true
```

A pasta de saída é:

```text
src\AcaiPos.Contador\bin\Release\net10.0-windows10.0.19041.0\win-x64\publish\
```

Copie a pasta inteira, não só o exe. Destino de exemplo:

```text
C:\AcaiPos\Contador\
```

O executável é `AcaiPos.Contador.exe`. Crie um atalho na área de trabalho da conta do Windows que vai operar o programa. O certificado guardado vale só para essa conta.

Na primeira inscrição o programa grava:

```text
%LocalAppData%\AcaiPos\Contador\inscricoes.json
```

O arquivo guarda o CNPJ, o nome, o endereço da API do cliente e o endereço da Softaway. O PFX e a senha ficam protegidos nessa conta do Windows. Não copie esse arquivo para outro usuário nem para outro PC.

## 6. Primeiro acesso

Abra `AcaiPos.Contador.exe`. Em **Nova empresa**:

1. Solte o `.pfx` ou o `.p12` na área, ou use **Escolher certificado**.
2. Digite a senha do certificado.
3. Digite o endereço da API da Softaway, o mesmo do Swagger do passo 1, sem `/swagger`. Exemplo: `https://softaway.example`.
4. Clique em **Inscrever e entrar**.

O programa lê o CNPJ no certificado, consulta a Softaway e entra na API do cliente assinando um desafio. O arquivo e a senha não trafegam.

Se já existe empresa inscrita, **Nova empresa** fica recolhida. O botão abre o certificado, a senha e o endereço da Softaway.

Nos acessos seguintes, o combo já traz a empresa da sessão. Clique em **Entrar**. Esse caminho abre direto a API do cliente com o A1 já guardado. A Softaway só é consultada de novo se essa API recusar o acesso.

Minimizar, maximizar, restaurar e fechar ficam na barra do topo, na entrada e na consulta. Os três ícones são claros no fundo escuro. O Fechar fica vermelho com o mouse em cima.

## 7. Conferir a consulta

Na tela de vendas, o combo da empresa permanece visível e já seleciona a loja da sessão. Informe o período, a situação (**Todas**, **Autorizadas**, **Canceladas** ou **Inutilizadas**) e clique em **Consultar**. O padrão é **Todas**. O dia final entra na consulta. A lista mostra só venda que já tem NFC-e com XML sincronizado. Venda sem nota não aparece. Lista vazia com `Nenhuma NFC-e no período.` é a consulta certa quando ainda não subiu documento fiscal.

Os cartões do topo contam quantidade e valor do que a lista está mostrando. Em Todas, cada cartão separa a situação. Em Canceladas, Autorizadas ou Inutilizadas, os outros cartões ficam em zero. Lista vazia zera os quatro.

A linha selecionada fica destacada. As setas e as teclas para cima e para baixo mudam o documento. A divisória entre a lista e o detalhe se arrasta pelo centro. A palavra Cancelada aparece em vermelho. Inutilizada, em cinza.

**Baixar XML** grava o XML da nota. **Evento** aparece quando há XML de cancelamento. **PDF** e **Imprimir** geram o relatório A4 da lista filtrada. **Zip do período** grava o pacote do intervalo. Sem nenhuma NFC-e com XML, a faixa mostra `Nenhuma NFC-e com XML neste período.` e a janela de salvar não abre.

O período pedido à API não passa de 93 dias. Acima disso a faixa mostra `O período máximo é de 93 dias.`

## Quando algo falha

A faixa em destaque na tela mostra o motivo.

| O que aparece | O que verificar |
| --- | --- |
| `Senha do certificado não confere.` | Senha do PFX. O arquivo não foi enviado a lugar nenhum. |
| `O certificado não tem CNPJ.` | O arquivo precisa ser e-CNPJ. CPF não serve. |
| `Informe o endereço da API da Softaway.` | O campo precisa começar com `http://` ou `https://`. |
| `Assinatura não encontrada.` | O `GET /api/assinaturas/{cnpj}` do passo 4. CNPJ, `Ativa` e `ValidaAte`. |
| `A API do cliente não reconhece este CNPJ.` | O `PUT` do passo 3 nesta API, com o mesmo CNPJ do certificado. Confira também se `enderecoApi` aponta para esta API. |
| `O CNPJ do certificado não confere.` | O CNPJ do A1 e o CNPJ enviado no login divergem. |
| `Certificado fora da validade.` | Datas do A1. |
| `CNPJ já vinculado a outra loja.` | Outra loja deste banco já usa o CNPJ. Vale a primeira. |
| `O período máximo é de 93 dias.` | Encurte o intervalo na tela. |
| `Nenhuma NFC-e com XML neste período.` | O intervalo não tem documento fiscal sincronizado. O zip não pede pasta. |
| `Nenhuma NFC-e para o relatório.` | A lista filtrada está vazia. PDF e impressão não geram arquivo. |
| Falha de conexão ou tempo esgotado | Do navegador deste PC, abra o Swagger da Softaway e o da API do cliente. |
