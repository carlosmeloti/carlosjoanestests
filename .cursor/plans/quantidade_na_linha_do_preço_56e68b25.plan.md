---
name: Quantidade na linha do preço
overview: A quantidade vai para a faixa do preço, entre o preço de cadastro e o valor da linha. O botão Sair deixa de cortar a palavra, no PDV e na cotação.
todos:
  - id: qtd-pdv
    content: Mover a quantidade para a faixa do preço no carrinho do PDV
    status: completed
  - id: qtd-cotacao
    content: Mover a quantidade para a faixa do preço no carrinho da cotação
    status: completed
  - id: botao-sair
    content: Ajustar o botão Sair do PDV e da cotação para a palavra aparecer inteira
    status: completed
isProject: false
---

# Quantidade na linha do preço

Sim. Cada item do carrinho está em três faixas: nome, preço e desconto. A quantidade está na terceira, ao lado de `R$` e `%`.

Ela muda para a segunda faixa, entre o preço de cadastro e o valor da linha (`SubtotalLabel`, que já é quantidade vezes preço menos o desconto). A terceira faixa fica só com o desconto e os botões `R$` e `%`.

A alteração é só o XAML da linha, nos dois carrinhos: [MainWindow.xaml](src/AcaiPos.Desktop/MainWindow.xaml) do PDV e [MainWindow.xaml](src/AcaiPos.PreVenda/MainWindow.xaml) da cotação. Os comandos e o cálculo não mudam.

A segunda faixa fica assim, tudo centralizado na vertical:

- preço de cadastro, no espaço que sobra
- `−`, quantidade e `+`
- valor da linha, à direita

A terceira faixa continua com o texto do desconto à esquerda e `R$` e `%` à direita. Quem não pode editar o desconto segue sem esses dois botões.

## Botão Sair

A barra do topo tem 72 pixels. O botão usa fonte 18 e o preenchimento do estilo `TouchButton`.

Na cotação, [MainWindow.xaml](src/AcaiPos.PreVenda/MainWindow.xaml) fixa o Sair em `Height="44"`. O preenchimento vertical de 14 pixels de cada lado deixa cerca de 16 pixels para a palavra, e só a metade de cima aparece.

No PDV, o mesmo botão em [MainWindow.xaml](src/AcaiPos.Desktop/MainWindow.xaml) fica na barra de 72 pixels com preenchimento `14,10` e a margem do estilo. A palavra também sai cortada.

Nos dois, o Sair passa a ter altura suficiente para a fonte, preenchimento vertical menor e alinhamento ao centro da barra, sem alterar os outros botões do tema.