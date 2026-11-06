---
name: Cadastro em duas áreas
overview: A aba Produtos deixa de ser duas colunas e passa a ser formulário em cima e resultados embaixo. A lista começa vazia, a busca atual continua valendo, e a grade mostra uma página por vez.
todos:
  - id: layout-formulario
    content: Reorganizar a aba Produtos em duas linhas e colocar o cadastro em abas Produto e Fiscal, com estilo de TabControl no tema
    status: completed
  - id: lista-paginada
    content: Lista vazia na abertura, Filtrar com a busca atual, Listar todos, Limpar e paginação de 8 no CatalogManagementViewModel
    status: completed
isProject: false
---

# Cadastro de produtos em duas áreas

Viável sem mudar banco, contrato da API nem a busca. A consulta já filtra por texto (nome, SKU ou código de barras), categoria e inativos em [`GetManagedProductsAsync`](src/AcaiPos.Application/Services/Services.cs). O que muda é quando essa consulta roda e como o resultado aparece. A aba Categorias permanece em duas colunas.

Hoje a aba Produtos em [`MainWindow.xaml`](src/AcaiPos.Desktop/MainWindow.xaml) é um grid de duas colunas: grade à esquerda, formulário longo à direita. [`LoadAsync`](src/AcaiPos.Desktop/ViewModels/CatalogManagementViewModel.cs) chama `LoadProductsAsync` na abertura e enche a grade com o catálogo inteiro. Não há paginação.

```mermaid
flowchart TB
  abrir[Abrir Produtos] --> vazio[Lista vazia]
  filtrar[Filtrar] --> consulta["GetManagedProductsAsync com texto, categoria e inativos"]
  todos[Listar todos] --> consultaTudo["GetManagedProductsAsync sem filtros"]
  consulta --> buffer[Lista completa em memória]
  consultaTudo --> buffer
  buffer --> pagina[Página de 8 linhas na grade]
  limpar[Limpar] --> vazio
```

## Formulário em cima

A aba Produtos vira duas linhas. A de cima leva o cadastro, com altura automática. Título, aviso de cadastro mestre, **Novo produto** e **SALVAR PRODUTO** ficam fora das abas, para salvar de qualquer aba. Os mesmos bindings, teclados e travas (`CadastroMestreTravado` / `CadastroMestreLivre`) continuam.

`TabControl` com duas abas, porque o bloco fiscal é o que torna o formulário alto demais para a faixa de cima em 1366×768:

- **Produto:** nome em linha inteira; SKU, código de barras e unidade; preço de venda, custo e estoque; checkbox de ativo; categorias em `WrapPanel` na largura toda, no lugar da lista vertical de 180 px.
- **Fiscal:** NCM, CFOP, origem, CSOSN, CEST, CST PIS, CST COFINS, CST IBS/CBS e cClassTrib, em duas linhas.

Um estilo curto em [`Colors.xaml`](src/AcaiPos.Desktop/Themes/Colors.xaml) pinta aba e conteúdo com `BrushBgPanel`, `BrushTextPrimary` e `BrushAccentSoft`, para o `TabControl` padrão do WPF não destoar do tema escuro.

## Lista embaixo

A linha de baixo ocupa o restante da altura. A barra de busca permanece: texto, combo de categoria, **Inativos** e **Filtrar**, com o mesmo comando e a mesma consulta.

- Ao abrir a tela, e no **Atualizar** do cabeçalho, a grade fica vazia. Categorias do filtro e do formulário continuam carregando.
- **Filtrar** executa a consulta atual e mostra a página 1. Texto vazio com categoria "Todas" continua devolvendo o conjunto que os filtros permitem; a diferença é que isso só acontece quando o botão é pressionado.
- **Listar todos** ignora texto, categoria e inativos e carrega os produtos não excluídos.
- **Limpar** esvazia a grade e a paginação. Não mexe no formulário nem nos campos de busca.

A consulta inteira fica numa lista privada do [`CatalogManagementViewModel`](src/AcaiPos.Desktop/ViewModels/CatalogManagementViewModel.cs). A grade recebe só a página corrente, 8 itens, com **Anterior**, **Próxima** e o texto "página X de Y". Catálogo local e já materializado pela consulta atual: paginar na viewmodel evita alterar `CatalogService`. Salvar, desativar e atualizar o catálogo repetem a última consulta (filtro ou todos). Se a lista estiver limpa, continuam sem preenchê-la. `AtualizarListasAsync` procura o produto em edição na lista completa, não só na página visível.
