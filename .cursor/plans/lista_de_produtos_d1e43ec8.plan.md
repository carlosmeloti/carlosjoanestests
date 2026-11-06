---
name: Lista de produtos
overview: Alinhar nome e preço na lista da cotação, deixar a lista completa opcional como no PDV e mostrar o estoque que o Hub já envia.
todos:
  - id: alinhar-lista
    content: Esticar a linha da lista para nome à esquerda e preço à direita
    status: completed
  - id: opcao-busca
    content: Adicionar ExibirListaCompleta e esconder a lista em linhas até 3 caracteres de busca
    status: completed
  - id: estoque
    content: Exibir StockQuantity na lista e nos blocos
    status: completed
isProject: false
---

# Lista de produtos na cotação

## Alinhamento

Em [src/AcaiPos.PreVenda/MainWindow.xaml](src/AcaiPos.PreVenda/MainWindow.xaml), a linha da lista usa `TouchButton`. O template desse estilo centraliza o conteúdo e ignora `HorizontalContentAlignment="Stretch"`, então nome e preço ficam juntos no meio.

A linha passa a usar um template que estica o conteúdo. Nome e SKU à esquerda, preço à direita, os dois na mesma linha vertical.

## Lista só com a busca

Novo campo `ExibirListaCompleta` em [AjustesLocais.cs](src/AcaiPos.PreVenda/AjustesLocais.cs), padrão ligado, para o comportamento atual permanecer. Checkbox em Configurações: "Exibir a lista completa de produtos", com o texto de que, desmarcada, a lista em linhas só mostra o que a busca encontrar.

Em [PreVendaViewModel.cs](src/AcaiPos.PreVenda/PreVendaViewModel.cs), `AplicarLista` com a opção desligada e busca com menos de 3 caracteres deixa `Products` vazio. A partir de 3 caracteres, vale o filtro que já existe (nome, SKU, código de barras), o mesmo limite do PDV. O botão Buscar e o código de barras exato continuam incluindo o item. Blocos não mudam: a grade segue visível quando "Exibir produtos em blocos" está ligada.

## Estoque

`ProdutoHub.StockQuantity` já vem no catálogo do Hub. Mostrar `Estoque 0.###` na linha da lista, entre o nome e o preço, e no bloco, abaixo do valor, em texto secundário.
