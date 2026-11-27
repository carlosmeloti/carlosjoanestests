# Manual — Terminal de cotação

Este manual instala o terminal de cotação numa loja cujo AcaiPos.Hub já está no ar. O programa é o `AcaiPos.PreVenda`. A janela se chama **DinnamuS Cotações**.

O terminal fala só com o Hub da loja. Ele não se inscreve, não guarda segredo de terminal e não tem banco local. Catálogo, clientes, vendedores, usuários e orçamentos ficam no Hub. A publicação do Hub e a instalação do caixa ficam de fora daqui.

## O que conferir antes

No PC do terminal, o navegador precisa abrir o Swagger do Hub. Use o endereço que a loja já usa para o Hub e acrescente `/swagger`.

```text
http://192.168.0.20/swagger
```

A mesma origem, sem `/swagger`, precisa responder o catálogo:

```text
http://192.168.0.20/api/catalogo
```

Uma página JSON, mesmo com listas vazias, mostra que o Hub está alcançável. Se o navegador desse PC não abre essas duas páginas, pare aqui e acerte rede, firewall ou o site no IIS. O terminal vai falhar do mesmo jeito.

O Hub desce usuários, catálogo, clientes e vendedores da API a cada 30 segundos. Espere um ciclo depois que o Hub subiu antes de testar o login.

## 1. Preparar o Windows

O terminal é um programa Windows em .NET 10 (`net10.0-windows`).

Se a pasta publicada trouxer só o `AcaiPos.PreVenda.exe` e as dlls da aplicação, instale o **Windows Desktop Runtime 10** nesse PC. Se a pasta já for uma publicação autossuficiente, o runtime separado não entra.

Copie a pasta publicada para um lugar fixo, por exemplo:

```text
C:\AcaiPos\Cotacao\
```

O executável é `AcaiPos.PreVenda.exe`.

## 2. Preencher o endereço do Hub

O único parâmetro obrigatório é o endereço do Hub. A tela **Configurações** só aparece depois do login, e o programa nasce apontando para `http://localhost:5080`. Nesse PC do salão esse padrão aponta para ele mesmo, não para o servidor da loja. Grave o arquivo antes da primeira abertura.

Caminho, no usuário do Windows que vai operar o terminal:

```text
%LocalAppData%\AcaiPos\prevenda.json
```

Num PC de exemplo, com o usuário `caixa`:

```text
C:\Users\caixa\AppData\Local\AcaiPos\prevenda.json
```

Crie a pasta `AcaiPos` se ela não existir. O arquivo mínimo, com o Hub no IIS na porta 80 do servidor `192.168.0.20`:

```json
{
  "Endereco": "http://192.168.0.20"
}
```

O valor é a mesma origem que abriu o Swagger, sem `/swagger` e sem `/api`. Os nomes dos campos são esses, com a inicial maiúscula.

Hub publicado numa porta explícita:

```json
{
  "Endereco": "http://192.168.0.20:8080"
}
```

Hub como aplicativo do IIS, num caminho:

```json
{
  "Endereco": "http://192.168.0.20/hub"
}
```

Hub neste mesmo PC, escutando a porta padrão do programa:

```json
{
  "Endereco": "http://localhost:5080"
}
```

Use `https://` só quando o site do IIS estiver em HTTPS. Uma barra no final pode ficar; o programa a remove. Um texto sem `http://` ou `https://` não serve: o login responde `Informe o endereço do hub nas configurações.`

## 3. Parâmetros opcionais

Estes campos podem entrar no mesmo arquivo. Se faltarem, valem os padrões. Depois do primeiro login, a tela **Configurações** grava cada mudança na hora, no mesmo `prevenda.json`.

| Campo | Padrão | Efeito |
| --- | --- | --- |
| `ExibirBlocosProdutos` | ligado | Desligado lista os produtos em linhas. A busca e o código de barras continuam. |
| `ExibirCategorias` | ligado | Desligado esconde o carrossel e a busca percorre o catálogo inteiro. |
| `ExibirPessoasEmLinhas` | desligado | Cliente e vendedor em linhas, em vez de cartões. |
| `ExibirFormaPagamento` | desligado | Ligado, o fechamento exige uma forma habilitada da loja. O caixa pode trocá-la depois. |
| `Touchscreen` | ligado | Desligado, a interface usa teclado e mouse. No arquivo, `false` equivale a **Dispositivos padrão**. |

Exemplo completo para um terminal de balcão, com forma de pagamento no fechamento e sem touch:

```json
{
  "Endereco": "http://192.168.0.20",
  "ExibirBlocosProdutos": true,
  "ExibirCategorias": true,
  "ExibirPessoasEmLinhas": false,
  "ExibirFormaPagamento": true,
  "Touchscreen": false
}
```

## 4. Liberar a porta no servidor do Hub

No PC onde o Hub roda, o firewall do Windows precisa aceitar entrada TCP na porta do site, vinda da rede da loja. Para o exemplo da porta 80, a regra cobre a porta 80. Para `http://192.168.0.20:8080`, a regra cobre a 8080. Não é preciso abrir porta no PC do terminal: ele só sai em direção ao Hub.

## 5. Entrar

Abra `AcaiPos.PreVenda.exe`. A tela pede o mesmo usuário e o mesmo PIN do caixa. O usuário é comparado em minúsculas: `Operador` e `operador` são o mesmo. O PIN é o do caixa, com até 8 dígitos. A senha do Management não entra nesta tela.

Preenchimento de exemplo, com o PIN que esse operador já usa no PDV:

| Campo | Valor |
| --- | --- |
| Usuário | `operador` |
| PIN | `2580` |

`2580` aqui é só ilustração. Digite o PIN real desse usuário.

O Hub confere o par em `POST /api/sessao`. Se o usuário ainda não desceu, está inativo ou o PIN não confere, a faixa de status mostra `Usuário ou PIN inválido.` Espere o ciclo de 30 segundos do Hub e tente de novo. Usuário e PIN não ficam gravados no `prevenda.json`.

Quando entra, a faixa mostra `Catálogo pronto.` e abre a tela de venda.

## 6. Conferir o salão

Na venda, o catálogo, as categorias, os clientes e os vendedores são os que o Hub já desceu. O terminal cadastra cliente. Não cadastra vendedor.

Feche um orçamento pelo botão **FINALIZAR VENDA**. Ele segue para o Hub e aparece em **Cotações** enquanto o caixa não o assumir. No PDV, **Orçamentos** abre os abertos do dia. **De** e **Até** ampliam o período. Importado no PDV, some desta lista. Se o caixa limpar a tela sem concluir a venda, o orçamento volta e pode ser resgatado.

Para imprimir, defina antes a impressora padrão do Windows neste PC. Pode ser uma impressora local ou uma compartilhada na rede e instalada aqui. O trabalho se chama `Orcamento`. Sem impressora padrão, a mensagem é `Nenhuma impressora padrão configurada no Windows.` O terminal não manda o cupom para a impressora do caixa por conta própria.

## 7. Atalho

Crie um atalho de `C:\AcaiPos\Cotacao\AcaiPos.PreVenda.exe` na área de trabalho do operador. O `prevenda.json` é por usuário do Windows: o atalho tem de abrir na mesma conta em que o arquivo foi gravado.

## Quando algo falha

A faixa no rodapé, e na tela de login o texto abaixo do PIN, mostra o motivo.

| O que aparece | O que verificar |
| --- | --- |
| `Informe o endereço do hub nas configurações.` | `Endereco` sem `http://` ou `https://`, ou arquivo vazio. |
| Falha de conexão, tempo esgotado ou nome que não resolve | Do navegador deste PC, abra de novo `/swagger` e `/api/catalogo`. Confira o IP, a porta e a regra de firewall no servidor do Hub. |
| `Usuário ou PIN inválido.` | Usuário ativo no caixa, PIN do caixa, e pelo menos um ciclo de descida do Hub já concluído. |
| Catálogo vazio depois do login | O Hub ainda não recebeu o catálogo da API. Espere o ciclo e saia e entre de novo. |
| `Nenhuma impressora padrão configurada no Windows.` | Impressora instalada neste PC e marcada como padrão. |
