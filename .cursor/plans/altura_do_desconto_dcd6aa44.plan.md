---
name: Altura do desconto
overview: A faixa de desconto do item do carrinho deixa de reservar altura quando a configuração está desligada e a linha não tem desconto, no PDV e na Pré-venda.
todos:
  - id: faixa-desconto
    content: Ocultar a linha de desconto do item quando a configuração está desligada e a linha não tem desconto, no PDV e na Pré-venda
    status: completed
isProject: false
---

# Altura zero sem desconto do item

Os campos somem, mas a linha continua no layout. Em [MainWindow.xaml](src/AcaiPos.Desktop/MainWindow.xaml) e [MainWindow.xaml](src/AcaiPos.PreVenda/MainWindow.xaml) a terceira linha do item é um `Grid` com `MinHeight="48"` e `Margin="0,8,0,0"`. Os campos internos usam `Visibility` conforme `PodeEditarDesconto`, porém um filho `Collapsed` não reduz o `MinHeight` do pai. Sobram cerca de 56 px vazios em cada item.

A linha inteira passa a aparecer só quando há o que mostrar:

- edição ligada (`PodeEditarDesconto`), ou
- a linha já tem desconto e só resta o texto (`MostrarDescontoLeitura`).

Com a opção desligada e desconto zero, a linha fica `Collapsed` e sai do layout, inclusive a margem. Um desconto já aplicado continua visível como leitura.

Nas duas classes de linha, [MainViewModel.cs](src/AcaiPos.Desktop/ViewModels/MainViewModel.cs) e [PessoaPainel.cs](src/AcaiPos.PreVenda/PessoaPainel.cs):

```csharp
public bool MostrarFaixaDesconto => PodeEditarDesconto || MostrarDescontoLeitura;
```

Avisar a propriedade no setter de `PodeEditarDesconto` e em `NotificarValores`. No XAML das duas janelas, o `Grid` da linha 2 recebe `Visibility="{Binding MostrarFaixaDesconto, Converter={StaticResource BoolToVis}}"`.
