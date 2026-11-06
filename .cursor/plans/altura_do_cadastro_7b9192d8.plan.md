---
name: Altura do cadastro
overview: Reduzir cerca de 30% a altura dos campos e botões só na aba Produtos, para a grade de resultados ocupar o espaço liberado. As abas Produto e Fiscal e as categorias ficam como estão.
todos:
  - id: estilos-compactos
    content: Criar estilos locais de caixa, combo e botão com cerca de 70% da altura e aplicá-los só aos campos e botões da aba Produtos, exceto abas e categorias
    status: completed
isProject: false
---

# Altura menor no cadastro de produtos

Os estilos globais (`FieldTextBox`, `FieldComboBox`, `TouchButton`) continuam iguais, porque a venda, as categorias e o restante do PDV usam os mesmos recursos em [Colors.xaml](src/AcaiPos.Desktop/Themes/Colors.xaml). A redução fica em estilos locais no `Grid` da aba Produtos em [MainWindow.xaml](src/AcaiPos.Desktop/MainWindow.xaml), com `BasedOn` nos estilos atuais.

Alturas de referência e o alvo de 70%:

- Caixa de texto: padding vertical 12 e fonte 18, cerca de 51 px, passa para altura 36, padding `12,6` e fonte 15.
- Combo da busca: altura fixa 48, passa para 34.
- Botões da busca, do cabeçalho (Novo produto e SALVAR PRODUTO) e da paginação: altura 48, ou o padding `18,14` quando não há altura fixa, passa para 34, padding `14,4` e fonte 15. O botão primário fica com fonte 16 para o rótulo não apertar.

Isso devolve em torno de 90 px para a grade: três linhas de campo, a barra de busca e a faixa Anterior/Próxima.

Fora da redução, como pedido:

- `CatalogTabItem` (Produto e Fiscal) permanece com padding `18,10`.
- O `ItemsControl` de categorias e o `FieldCheckBox` de cada categoria permanecem com a margem e a fonte atuais.
- A grade mantém `RowHeight` 52 e `ColumnHeaderHeight` 44. Os botões Editar e Desativar ficam dentro da linha; encolhê-los não aumenta a área da tabela.
