---
name: Desconto e campo
overview: O desconto do item passa a aceitar reais ou percentual do valor da linha, no PDV e na cotação. Os campos de preço e desconto deixam de cortar o número durante a edição.
todos:
  - id: modo-desconto
    content: Aceitar desconto do item em reais ou em percentual da linha, no PDV e na cotação
    status: completed
  - id: campo-visivel
    content: Corrigir o corte do número nos campos de preço e desconto dos dois carrinhos
    status: completed
isProject: false
---

# Desconto em reais ou percentual

O valor gravado continua em reais (`DiscountAmount`). Percentual é só a forma de digitar, nos dois carrinhos. 5% vale sobre quantidade vezes preço da linha. Acima de 100% vira 100%. Enquanto a linha está no carrinho e o modo é percentual, mudar quantidade ou preço recalcula o valor em reais. Venda, cotação, cupom e NFC-e seguem gravando e mostrando o valor em reais.

## Formato do desconto

Em [CartLineViewModel](src/AcaiPos.Desktop/ViewModels/MainViewModel.cs) e [LinhaCarrinho](src/AcaiPos.PreVenda/PessoaPainel.cs), a linha guarda se o desconto está em reais ou em percentual, e o percentual digitado.

- Modo reais: o campo usa a máscara de dinheiro, como hoje. O rótulo fica `Desconto R$ 5,00`.
- Modo percentual: o campo aceita número decimal. O rótulo fica `Desconto 5% · R$ 1,50`.
- Trocar o modo converte o que está na linha: reais viram o percentual equivalente, e o percentual vira o valor em reais.

No PDV e na cotação, ao lado do desconto, dois botões `R$` e `%`. A confirmação em `CommitDiscount` / `ConfirmarDesconto` interpreta o texto conforme o modo. Linhas com percentual diferente não se juntam.

## Número cortado na edição

Os campos de preço e desconto estão com `Height="40"` dentro do `FieldTextBox`, cujo modelo reserva padding e um `ScrollViewer`. A quantidade, que já exibe o número inteiro, usa `Height="48"`. Nos dois [MainWindow.xaml](src/AcaiPos.Desktop/MainWindow.xaml) (PDV e cotação), preço e desconto passam a ter a mesma altura, fonte 14 e padding `4,6` da quantidade, com o texto centralizado na vertical e a rolagem vertical desligada, para o glifo não ficar pela metade enquanto se digita.
