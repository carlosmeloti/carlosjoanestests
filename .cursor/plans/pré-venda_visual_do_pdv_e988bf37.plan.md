---
name: Pré-venda visual do PDV
overview: O AcaiPos.PreVenda passa a seguir o fluxo visual da tela de venda do PDV (login, catálogo, carrinho e fechamento), gravando orçamento no hub. A cotação trava ao ser importada e só volta à lista se o PDV a liberar sem concluir a venda.
todos:
  - id: hub-catalogo-login
    content: Descer categorias, código de barras e usuários; login por usuário e PIN no hub
    status: completed
  - id: hub-cliente
    content: Espelhar telefone e foto; POST de cliente no hub com envio à API, sem tirar o cadastro de cliente do PDV; vendedor continua só leitura
    status: completed
  - id: hub-orcamento
    content: Atualizar cotação aberta, liberar, efetivar e gravar forma de pagamento opcional
    status: completed
  - id: pdv-ciclo
    content: No PDV, liberar ao limpar/sair/reiniciar sem venda, efetivar ao concluir, e pré-carregar a forma da cotação sem impedir troca total no pagamento
    status: completed
  - id: prevenda-ui
    content: "Reconstruir o Pré-Venda: login, venda em blocos ou lista, categorias, carrinho, cliente com cadastro, vendedor sem cadastro, fechamento, impressão, cotações e configurações"
    status: completed
isProject: false
---

# Pré-venda com a cara da venda do PDV

O [AcaiPos.PreVenda](src/AcaiPos.PreVenda/MainWindow.xaml) deixa de ser a tela solta de combos e passa a repetir o fluxo da venda em [MainWindow.xaml](src/AcaiPos.Desktop/MainWindow.xaml): login com usuário e PIN, catálogo, carrinho e o botão **FINALIZAR VENDA**. Continua sem SQLite e sem ser uma `Sale`. Não entra caixa, NFC-e, histórico, fiscal, cadastro de produto nem usuários.

O tema e os comportamentos de toque saem do PDV por link de arquivo (`Themes/Colors.xaml` e os behaviors da busca, do PIN e da quantidade), para a tela não divergir. O projeto Pré-Venda não referencia o Desktop.

## Telas

Nav enxuta: **Venda**, **Cotações**, **Configurações**, **Sair**. O endereço do hub sai da tela principal e vai para Configurações, no `prevenda.json` que já existe.

- **Login.** Mesma grade do PDV (usuário, PIN, teclado). O hub passa a descer `GET /api/usuarios` (`PinHash`, username, nome, ativo) e valida o PIN com o mesmo `Pbkdf2PasswordHasher`. O id do usuário não é gravado no orçamento.
- **Venda.** Colunas 2.2 / 1.1, busca com sugestão, chips de categoria (Todos, categoria padrão, some se a config desligar), blocos em grade de 4. Com **Exibir produtos em blocos** desligado, o miolo vira lista (nome, SKU, preço), no visual da sugestão do PDV, em vez da área vazia. Carrinho com cliente, cotações, vendedor, − / quantidade / +, excluir, total, **Limpar** e **FINALIZAR VENDA**. Sem exigência de caixa aberto.
- **Cliente.** Overlay no formato do PDV (blocos ou linhas, conforme a config), com Novo e Editar. O PDV mantém o cadastro que já tem: Novo e Editar de cliente em [PessoaPainelViewModel](src/AcaiPos.Desktop/ViewModels/PessoaPainelViewModel.cs) e `PessoaService.SalvarClienteAsync` não saem. Os dois caminhos gravam a mesma pessoa na API; a descida do hub e o ciclo do caixa fazem o cliente nascer num lado e aparecer no outro. **Vendedor** no salão usa o mesmo overlay, só escolha e limpar, sem Novo e sem Editar. O PDV também continua podendo cadastrar vendedor, como hoje.
- **Fechamento.** O botão abre um painel no lugar do de pagamento do PDV, sem desconto, troco, NFC-e nem várias parcelas. A forma de pagamento só aparece se a nova opção local **Exibir forma de pagamento no fechamento** estiver marcada (padrão desligada). A lista são as formas habilitadas que o hub já espelha da loja; a escolha é uma só e fica no orçamento. Em seguida, pré-visualização e impressão na impressora deste PC.
- **Cotações.** Lista e detalhe só do que ainda está `Aberto`. Resgatar carrega o mesmo id no carrinho; finalizar atualiza esse registro. Cotação nova continua sendo inclusão.
- **Configurações.** As mesmas opções de interface da venda do PDV (toque, blocos, categorias, pessoas em linhas), mais a forma de pagamento no fechamento e o endereço do hub.

## Ciclo da cotação

```mermaid
stateDiagram-v2
  [*] --> Aberto: PreVenda grava
  Aberto --> Aberto: PreVenda edita
  Aberto --> Assumido: PDV importa
  Assumido --> Aberto: PDV libera sem vender
  Assumido --> Efetivado: PDV conclui a venda
```

`Aberto` aparece na lista do salão e na importação do caixa, e aceita edição. `Assumido` sai das duas listas e recusa alteração. `Efetivado` não volta.

No PDV, [ImportarOrcamentoAsync](src/AcaiPos.Desktop/ViewModels/MainViewModel.cs) continua chamando assumir antes de copiar as linhas. Os ids assumidos neste carrinho ficam anotados no caixa. **Limpar**, logout, fechar a janela ou abrir o PDV de novo com essa anotação e sem venda chamam `POST /api/orcamentos/{id}/liberar` (`Assumido` → `Aberto`). A conclusão da venda chama `POST /api/orcamentos/{id}/efetivar`. Se o hub falhar na conclusão, o id fica numa fila local de efetivação e nunca é liberado; a liberação pendente é outra fila. Assim um reinício não devolve uma cotação que já virou venda. O conteúdo gravado no hub não muda com o que o caixa alterou no carrinho: liberar restaura a cotação original.

`PUT /api/orcamentos/{id}` só atualiza `Aberto`. Assumido ou efetivado responde 409.

## O que o hub precisa passar a guardar

A API já manda categoria, `CategoryIds` e código de barras; [DescidaNuvem](src/AcaiPos.Hub/Services/DescidaNuvem.cs) hoje descarta isso, e o salão não consegue repetir o carrossel. A descida passa a gravar categorias, vínculo do produto, código de barras, e usuário com `PinHash`. `GET /api/catalogo` devolve categorias junto com produtos e formas.

Cliente novo pode nascer no salão ou no PDV. No salão, `POST /api/clientes` no hub grava o espelho (nome, documento, dois telefones, foto) e envia `POST /api/clientes` na AcaiPos.Api com o token do terminal, o mesmo caminho que o caixa já usa em `SincronizadorPessoas`. Sem rede, o cliente fica no hub para o orçamento usar o nome, e o ciclo reenvia. No PDV, o fluxo atual permanece: o overlay grava no SQLite e o ciclo sobe a pessoa. Não há `POST` de vendedor no hub. O espelho de pessoa, hoje só nome e documento em [HubDbContext](src/AcaiPos.Hub/Persistence/HubDbContext.cs), passa a guardar telefone e foto para o overlay.

O orçamento ganha `FormaPagamentoId` e a descrição, opcionais. Isso é um ponto de partida para o caixa, não um pagamento e não uma trava. Continua sem estoque, sem cupom e sem subir ao MySQL.

## Impressão

Cada terminal de cotação imprime no próprio Windows, na impressora padrão daquele PC. Vale impressora instalada na máquina ou compartilhada na rede e instalada nesse PC. O trabalho não sai pelo spooler do PDV, nem por um endpoint do hub, nem para a impressora de outro caixa. Só chega na impressora do PDV se alguém compartilhá-la e apontá-la neste computador. O texto é de orçamento, não cupom fiscal, reusando [SpoolerTextPrinter](src/AcaiPos.Desktop/Printing/SpoolerTextPrinter.cs) por link: ele já manda o documento à impressora padrão local, sem diálogo. Sai ao finalizar e de novo pelo detalhe da cotação: número, data, itens, total, cliente, vendedor e a forma, se houver.

## Forma de pagamento no caixa

Ao importar, se a cotação tiver forma, o PDV pré-carrega essa forma no painel de pagamento que já existe, no valor do carrinho. O operador pode apagar, trocar e lançar qualquer combinação das formas habilitadas da loja antes de gravar — inclusive várias, com valor e troco, como numa venda comum. A conclusão usa só o que ele confirmou em `PaymentLines`. A forma gravada no hub não restringe o caixa e não é reescrita com o que o caixa escolheu.

## Fora deste trabalho

Caixa, NFC-e, histórico e cadastros de produto, usuário e fiscal do PDV. O cadastro de cliente do PDV permanece. O operador logado no salão não entra como `OperatorId` da venda.
