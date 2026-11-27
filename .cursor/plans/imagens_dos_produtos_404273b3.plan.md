---
name: Imagens dos produtos
overview: Aba Imagens no cadastro, com até cinco fotos por produto e uma marcada para os blocos do PDV e da pré-venda. A foto vai em base64 numa tabela filha, no SQLite local e, se o terminal estiver inscrito, no MySQL no mesmo ciclo do catálogo. O formato e a quantidade de blocos por linha ficam na configuração de cada tela.
todos:
  - id: tabela-imagens
    content: Tabela filha ProductImages no SQLite, no MySQL e no espelho do hub, com redução da foto antes do base64
    status: completed
  - id: aba-imagens
    content: "Aba Imagens no cadastro: até cinco fotos, uma marcada para a venda, editável mesmo com cadastro mestre travado"
    status: completed
  - id: blocos-venda
    content: Blocos do PDV e da pré-venda com a foto marcada, orientação vertical ou horizontal e quantidade por linha
    status: completed
  - id: sync-imagens
    content: Subida e descida das fotos no SincronizadorCatalogo e cópia da foto da venda para o hub
    status: completed
isProject: false
---

# Imagens dos produtos

## O que o esquema proposto não segura

Guardar a foto crua em base64 dentro do mesmo pacote do produto quebra o ciclo que já existe.

- Uma foto de celular tem alguns MB. Base64 aumenta cerca de um terço. Cinco fotos por produto, em dezenas de produtos, viram centenas de MB. A semeadura e o `GET /api/catalogo` em [SincronizadorCatalogo](src/AcaiPos.Infrastructure/Sync/SincronizadorCatalogo.cs) mandam o catálogo inteiro num JSON só. O ciclo espera 30 segundos e só então repete. Um pacote desse tamanho estoura memória, tempo e o limite de pacote do MySQL.
- A grade de venda carrega todos os produtos vendáveis de uma vez (`GetSellableProductsAsync` no PDV, catálogo inteiro no hub para a pré-venda). Se cada item trouxer as cinco strings, a tela de blocos decodifica tudo mesmo mostrando uma foto.
- O ciclo atual não sobe cadastro mestre. Com inscrição completa, [CatalogService](src/AcaiPos.Application/Services/Services.cs) recusa criar ou alterar produto (`RecusarCadastroMestre`). Só preço e estoque sobem. Gravar a foto no PDV e esperar o ciclo atual levá-la ao MySQL não acontece: a descida sobrescreveria o SQLite com o que a central tem, e a central continuaria sem foto.
- A pré-venda não lê o SQLite do caixa (`acai-pos.db`). Ela lê o espelho do hub (`EspelhoProduto` em [HubDbContext](src/AcaiPos.Hub/Persistence/HubDbContext.cs)), e o hub desce o mesmo `CatalogoRecebido`. Sem a foto nesse espelho, o bloco da pré-venda continua só com nome e preço, mesmo com a imagem salva no PDV. Terminal sem inscrição não publica foto para a pré-venda.

O plano mantém base64 e tabela filha, com estes limites: redimensionar antes de gravar, sincronizar só as fotos do produto que mudou, e a grade de venda receber apenas a foto escolhida.

```mermaid
flowchart LR
  aba[Aba Imagens no PDV]
  sqlite[(SQLite ProductImages)]
  ciclo[SincronizadorCatalogo]
  mysql[(MySQL ProductImages)]
  hub[(Espelho no hub)]
  blocos[Blocos PDV e pre-venda]
  aba --> sqlite
  sqlite --> ciclo
  ciclo --> mysql
  mysql --> ciclo
  ciclo --> hub
  sqlite --> blocos
  hub --> blocos
```

## Cadastro

Nova aba **Imagens** no formulário de produto em [MainWindow.xaml](src/AcaiPos.Desktop/MainWindow.xaml), ao lado de Produto e Fiscal. Até cinco fotos. Cada uma pode ser removida. Uma, e só uma, fica marcada como a imagem da venda. Sem marcação, o bloco segue como hoje: nome e preço, sem foto.

Antes de virar base64, a imagem é reduzida (lado maior em 800 px, JPEG). Acima de um teto curto, cerca de 200 KB já em base64, a inclusão é recusada. Isso vale para o SQLite, o MySQL e o JSON do ciclo.

Tabela filha `ProductImages`: `ProductId`, ordem de 1 a 5, conteúdo base64, indicador de imagem da venda. Mesma entidade no SQLite do PDV ([PosDbContext](src/AcaiPos.Infrastructure/Persistence/PosDbContext.cs)) e no MySQL ([CatalogoSchema](src/AcaiPos.Api/Persistence/CatalogoSchema.cs)). A lista de produtos do cadastro não carrega essas strings.

No terminal inscrito, nome, preço de tabela e fisco continuam travados. A aba Imagens continua editável. Salvar foto não passa por `RecusarCadastroMestre`. A alteração entra numa operação de saída do catálogo, no mesmo `SincronizadorCatalogo`, e a API grava a filha no MySQL com o token do terminal. A descida devolve as fotos aos outros caixas. A `UpdatedAt` mais nova vence a linha, no mesmo critério já usado para pessoas. Sem inscrição, gravar para no SQLite e não há HTTP.

## Blocos da venda

A configuração é local de cada programa, não vai no sincronismo.

- PDV: dois campos em [Configuracao](src/AcaiPos.Domain/Entities/Configuracao.cs), na seção Tela de venda. Orientação vertical (retângulo, foto em cima e texto embaixo) ou horizontal (faixa, foto ao lado do texto). Quantidade de blocos por linha, de 2 a 8. Hoje os dois estão fixos em `UniformGrid Columns="4"` em [MainWindow.xaml](src/AcaiPos.Desktop/MainWindow.xaml).
- Pré-venda: os mesmos dois campos em [AjustesLocais](src/AcaiPos.PreVenda/AjustesLocais.cs) e na tela de configurações. O `UniformGrid` de [MainWindow.xaml](src/AcaiPos.PreVenda/MainWindow.xaml) deixa de ter quatro colunas fixas.

`ProductDto` e `ProdutoHub` ganham só a string da foto marcada. O hub passa a ter essa coluna no espelho e a [DescidaNuvem](src/AcaiPos.Hub/Services/DescidaNuvem.cs) a copia do catálogo remoto. Um conversor compartilhado monta a imagem do WPF. Sem foto marcada, o bloco não reserva um quadro vazio.
