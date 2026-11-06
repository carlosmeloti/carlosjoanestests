---
name: Botões e cupom
overview: Deixar Cliente, Vendedor e Orçamentos mais estreitos, numa única linha do carrinho, e imprimir o nome do cliente e do vendedor no ticket e na NFC-e, tanto na prévia da tela quanto na impressora.
todos:
  - id: botoes-carrinho
    content: Colocar Cliente, Vendedor e Orçamentos em três colunas iguais e remover o diagnóstico do botão
    status: completed
  - id: nomes-cupom
    content: Levar cliente e vendedor ao TicketDto e imprimi-los no ticket e na NFC-e, com teste de 42 colunas
    status: completed
isProject: false
---

# Botões mais estreitos e nomes no cupom

## Carrinho

Em [src/AcaiPos.Desktop/MainWindow.xaml](src/AcaiPos.Desktop/MainWindow.xaml), o `UniformGrid` de duas colunas faz cada botão ocupar metade da largura do carrinho, e o Vendedor desce para a linha de baixo. Trocar por um `Grid` de três colunas iguais, na mesma linha. O conteúdo de cada botão passa a ser um `TextBlock` com quebra de linha, para o nome continuar legível quando o botão ficar mais estreito.

Ao mexer nesse botão, retirar o registro temporário do diagnóstico (`x:Name="BotaoOrcamentos"`, o handler em [MainWindow.xaml.cs](src/AcaiPos.Desktop/MainWindow.xaml.cs) e `DiagnosticoOrcamento` em [MainViewModel.cs](src/AcaiPos.Desktop/ViewModels/MainViewModel.cs)).

## Cupom

A venda já grava `ClienteNome` e `VendedorNome`. A prévia (`TicketPreviewText`) e a impressora usam o mesmo `TextTicketFormatter.Format`. Quando a venda tem NFC-e, esse método delega a [DanfeNfceFormatter.cs](src/AcaiPos.Application/Tickets/DanfeNfceFormatter.cs).

Acrescentar os dois nomes como parâmetros opcionais no fim de `TicketDto` em [Dtos.cs](src/AcaiPos.Application/Models/Dtos.cs). [TicketService.BuildTicket](src/AcaiPos.Application/Services/TicketService.cs) os copia da venda.

Imprimir só quando houver nome, em linha de no máximo 42 colunas:

- Ticket comum, depois do operador: `Cliente :` e `Vendedor:`.
- DANFE NFC-e, depois da linha do consumidor e antes de "Obrigado": `Cliente:` e `Vendedor:`. A linha legal `CONSUMIDOR` permanece.

O botão Orçamentos não tem um valor para o cupom. O XML da NFC-e não muda.

O teste em [TicketFormatterTests.cs](tests/AcaiPos.Domain.Tests/TicketFormatterTests.cs) passa a conferir os dois nomes nos dois formatos e que nenhuma linha da NFC-e passa de 42 colunas.
