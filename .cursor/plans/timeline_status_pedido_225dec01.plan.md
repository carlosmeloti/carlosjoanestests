---
name: Timeline status pedido
overview: Uma faixa de ícones entre a pesquisa e a lista mostra o status do pedido selecionado. A lista alterna entre a grade atual e blocos no mesmo arranjo dos produtos da venda. As setas acompanham a seleção nos dois modos.
todos:
  - id: faixa-xaml
    content: Inserir a faixa de ícones entre a pesquisa e a lista, ajustando os spans do filtro e do detalhe
    status: completed
  - id: trilha-vm
    content: Montar a trilha do pedido em IndiceGrade, inclusive na republicação da página e no caso cancelado ou sem seleção
    status: completed
  - id: blocos-grade
    content: Seletor Grade ou Blocos na tela, gravado no operador logado, com a mesma seleção e as setas acompanhando o modo visível
    status: completed
isProject: false
---

# Timeline de status na tela de Pedidos

A imagem gerada mostra o arranjo: uma faixa horizontal, passos já cumpridos e o passo atual em `#D4583B`, os seguintes opacos em cinza. Na tela real os ícones saem da fonte já usada no PDV (Segoe MDL2), não de desenho solto. Cores, borda e texto saem de [src/AcaiPos.Desktop/Themes/Colors.xaml](src/AcaiPos.Desktop/Themes/Colors.xaml).

## Onde fica

Em [src/AcaiPos.Desktop/Views/PedidosView.xaml](src/AcaiPos.Desktop/Views/PedidosView.xaml), uma linha nova entre a faixa de pesquisa (linha 2) e a grade (hoje linha 3). A faixa ocupa só a coluna da grade. O painel de filtros continua à direita: o `RowSpan` dele e o do detalhe sobem um, para não cobrir a grade nem deixar o detalhe curto. A janela continua cabendo em 1366×768; a faixa é uma linha só, ícone e legenda.

## O que a faixa mostra

A trilha é a do pedido selecionado, a mesma de [src/AcaiPos.Domain/Entities/Pedido.cs](src/AcaiPos.Domain/Entities/Pedido.cs):

- Entrega: Recebido, Aceito, Em preparo, Pronto, Saiu para entrega, Finalizado.
- Retirada: a mesma, sem Saiu para entrega.

Cada passo tem três aparências. Anterior ao status atual: ícone e traço na cor de destaque. O passo atual: o mesmo destaque, um pouco maior, legenda clara. Posterior: ícone e traço opacos (`BrushTextMuted` / `BrushStroke`). Sem pedido selecionado, todos ficam opacos e a legenda diz para selecionar um pedido.

Pedido cancelado não guarda o passo em que parou. A faixa inteira fica opaca e a legenda mostra Cancelado na cor de aviso, com o motivo quando houver.

## Como acompanha a seleção

[src/AcaiPos.Desktop/ViewModels/PedidosViewModel.cs](src/AcaiPos.Desktop/ViewModels/PedidosViewModel.cs) já guarda `IndiceGrade`. A seta para baixo a partir da pesquisa e as setas na grade chamam `MoverGrade`, que grava esse índice. A faixa lê a linha desse índice.

Dois cuidados no mesmo view model: o setter de `IndiceGrade` passa a avisar a faixa, e `PublicarPagina` também, porque hoje ela grava o índice direto no campo e só notifica `IndiceGrade`. Sem isso, a releitura de 4 segundos deixaria a faixa para trás da linha marcada.

A faixa não muda status. Avançar, pular e cancelar continuam no detalhe do pedido.

## Grade ou blocos

Na faixa de pesquisa, um seletor com as opções Grade e Blocos, no rádio já usado nas configurações. Grade é o padrão e continua a lista atual. Blocos usa o mesmo arranjo dos produtos na venda, em [src/AcaiPos.Desktop/MainWindow.xaml](src/AcaiPos.Desktop/MainWindow.xaml): `UniformGrid` de quatro colunas e o botão `TouchButton`. Cada bloco mostra número, cliente, status e total, com a marca lateral na cor do status. A paginação de vinte linhas vale nos dois modos.

Os dois modos leem a mesma `Linhas` e o mesmo `IndiceGrade`. O bloco ou a linha marcada usa `BrushAccentSoft`. Clicar marca o pedido e abre o detalhe no lápis da grade; no bloco, o clique marca e um segundo toque no pedido já marcado abre o detalhe.

Na grade, seta para baixo e para cima continuam andando uma linha. Nos blocos, baixo e cima pulam uma fileira (quatro pedidos) e esquerda e direita andam um pedido. Na primeira posição, seta para cima devolve o cursor à pesquisa. A timeline segue o pedido marcado nos dois modos.

A escolha fica no operador logado, não na configuração do caixa. `User` ganha `PedidosEmBlocos`, padrão desligado. `MigrateUsuariosAsync` em [src/AcaiPos.Infrastructure/DependencyInjection.cs](src/AcaiPos.Infrastructure/DependencyInjection.cs) acrescenta a coluna no SQLite do caixa. O método que grava só altera esse campo: não chama `MarkUpdated`, para não mudar `UpdatedAt` nem `SyncStatus`. A descida de usuários em `AplicarDescida` não mexe nessa coluna, então a próxima sincronização não apaga a escolha. No login, a tela lê a preferência do operador da sessão. Ao marcar o seletor, grava na hora nesse usuário. Outro operador, no mesmo caixa, vê a própria escolha.
