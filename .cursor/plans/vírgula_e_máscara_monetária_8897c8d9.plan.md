---
name: Vírgula e máscara monetária
overview: Os campos numéricos do PDV passam a usar vírgula decimal no padrão brasileiro. Os campos de dinheiro preenchem da direita para a esquerda e se formatam sozinhos, com ponto nos milhares.
todos:
  - id: cultura-ptbr
    content: Fixar cultura e Language do WPF em pt-BR na inicialização do Desktop
    status: completed
  - id: mascara-dinheiro
    content: Criar a máscara de centavos e o behavior EntradaMonetaria, integrado ao teclado numérico
    status: completed
  - id: campos-xaml
    content: Aplicar a máscara nos TextBoxes monetários e a vírgula livre em quantidade e estoque
    status: completed
  - id: testes
    content: Testar a formatação de centavos e conferir pagamento, quantidade e preço na tela
    status: completed
isProject: false
---

# Vírgula decimal e máscara monetária

O WPF formata `StringFormat` com `xml:lang` padrão `en-US`. Por isso preço, abertura de caixa, sangria e estoque aparecem e gravam com ponto (`10.50`), mesmo com o Windows em pt-BR. O teclado da tela já manda vírgula em [NumericKeypad.cs](src/AcaiPos.Desktop/Behaviors/NumericKeypad.cs), e o binding em inglês não entende esse caractere. Os valores de pagamento em [MainViewModel.cs](src/AcaiPos.Desktop/ViewModels/MainViewModel.cs) usam `ToString("N2")` da cultura da máquina, então a tela mistura os dois separadores.

A formatação de NFC-e continua em cultura invariante. Isso não muda.

## Cultura da tela

No construtor estático de [App.xaml.cs](src/AcaiPos.Desktop/App.xaml.cs), antes de qualquer janela:

- `CurrentCulture` e `DefaultThreadCurrentCulture` em `pt-BR`
- `FrameworkElement.Language` sobrescrito para `pt-BR`

Com isso, rótulos `StringFormat=C` e `N2` passam a exibir `1.234,56` e `R$`. O parse do binding no `LostFocus` também passa a aceitar vírgula.

## Dinheiro: direita para a esquerda

Novo attached behavior `EntradaMonetaria` em `src/AcaiPos.Desktop/Behaviors/`. A regra fica numa função pura, testável sem WPF:

- só entram dígitos; ponto e vírgula digitados são ignorados
- o texto visível é sempre os centavos em `N2` pt-BR
- `1` vira `0,01`; outro `5` vira `0,15`; a sequência `1 5 0 0 0 0` vira `1.500,00`
- backspace tira o último dígito (`1.500,00` volta para `150,00`)
- o cursor fica no fim; o campo alinha à direita
- ao receber o foco, o texto inteiro fica selecionado. O valor sugerido (saldo do pagamento, preço já gravado) some no primeiro dígito. Os dígitos seguintes continuam empurrando da direita
- colar `1.234,56` ou `1234.56` entra como valor; colar só dígitos entra como centavos
- teto de 13 dígitos (`99.999.999.999,99`); o que passar é descartado

```mermaid
flowchart LR
  digito[Digito] --> centavos[Centavos]
  centavos --> texto["N2 pt-BR"]
  texto --> binding[Binding]
```

Custo do produto (`ProductCostPrice`, `decimal?`) usa `PermiteVazio`: campo em branco significa sem custo. Apagar até zerar volta a ficar em branco. Os demais campos de dinheiro mostram `0,00`.

Campos em [MainWindow.xaml](src/AcaiPos.Desktop/MainWindow.xaml):

- preço de venda e custo
- desconto e acréscimo
- valor do pagamento e valor recebido
- fundo de abertura e valor contado no fechamento
- sangria, suprimento e valor de movimentação de caixa

Desconto, acréscimo, valor do pagamento e valor recebido passam a `UpdateSourceTrigger=PropertyChanged`, para o troco e o saldo acompanharem cada dígito. O behavior recoloca o cursor no fim quando o binding devolve o mesmo texto formatado. `TryParseMoney` passa a interpretar primeiro pt-BR, para `1.234,56` não virar outro número na cultura invariante.

No teclado numérico, esses campos ficam com `AllowDecimal=False` (a vírgula da máscara não é uma tecla). Dígito e backspace do teclado chamam o behavior, em vez de [KeypadPopup.Insert](src/AcaiPos.Desktop/Behaviors/KeypadPopup.cs), senão o `5` entraria no meio de `0,00`.

## Quantidade e estoque: vírgula, sem máscara de dinheiro

`QuantityText` e `ProductStock` não deslocam centavos. Um behavior `EntradaDecimal` só normaliza a digitação:

- dígitos e uma única vírgula
- ponto do teclado físico vira vírgula
- estoque continua com até 3 casas (`0.###`); quantidade também, como hoje no `CommitQuantity`

## Verificação

Subir o PDV e conferir, no teclado físico e no teclado da tela:

- pagamento: digitar `150000` mostra `1.500,00`; o valor recebido atualiza o troco a cada dígito
- quantidade `1,5` e estoque `0,250` gravam com vírgula
- custo vazio permanece vazio; preço de venda não aceita texto solto
- um rótulo de total continua em `R$` com vírgula, e a NFC-e segue com ponto no XML
