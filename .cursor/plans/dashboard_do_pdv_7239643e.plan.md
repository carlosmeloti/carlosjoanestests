---
name: Dashboard do PDV
overview: A tela inicial de Gerente e Administrador passa a ser um painel de desempenho do caixa autenticado, lido do SQLite local e desenhado no tema escuro atual. Operador e operador avançado não veem o painel.
todos:
  - id: consulta
    content: Criar DashboardService, DTOs e registro em AddApplication, filtrando o terminal da sessão
    status: completed
  - id: tela
    content: Criar DashboardViewModel, controle de gráficos e DashboardView no tema atual
    status: completed
  - id: navegacao
    content: Ligar o Painel no trilho, no login e no logout, só para Gerente e Administrador
    status: completed
  - id: fluxo
    content: Atualizar docs/fluxos/01-login.md com a tela inicial por papel
    status: completed
isProject: false
---

# Dashboard do PDV local

A tela inicial deixa de ser sempre a venda. Depois do login, `CurrentScreen` vira `"Dashboard"` só quando `LoginResultDto.Role` é `Manager` ou `Administrator`. Operador e operador avançado continuam caindo em `"Sale"`. O item **Painel** fica no topo de OPERAÇÃO, com o mesmo realce dos outros itens do trilho, e some (`Collapsed`) para os outros papéis. `NavigateToDashboardAsync` recusa o papel de novo, para o atalho não bastar.

O recorte dos dados é o terminal da sessão (`ICurrentSession.CurrentTerminal`), o mesmo critério de [`SaleService.GetDayReportAsync`](src/AcaiPos.Application/Services/Services.cs). Venda concluída entra no faturamento; cancelada só no contador; aberta fica de fora. Pagamento entra na rosca só com `PaymentStatus.Confirmed`. `SoldAt` é UTC; o dia “hoje” é o dia local da máquina, como o relatório do histórico já faz.

## O que a tela mostra

Faixa de período: **Hoje**, **7 dias**, **30 dias** (padrão Hoje) e um atualizar. Cinco cartões, números em Bahnschrift:

- Faturamento, com variação contra a janela anterior de igual tamanho
- Vendas concluídas
- Ticket médio
- Canceladas
- Descontos

Três gráficos ao mesmo tempo, para caber em 1366×768 com o trilho aberto:

- Série no tempo: área por hora (Hoje, 0–23, horas sem venda em zero) ou colunas por dia (7 e 30 dias)
- Rosca das formas de pagamento, com o total no centro e a legenda ao lado
- Barras horizontais dos cinco produtos de maior faturamento (`SaleItem.Subtotal`), com a quantidade ao lado

Abaixo da rosca, um ranking curto dos operadores do período (nome, vendas, total). Período vazio mostra zero nos cartões e “Sem vendas neste período” no lugar do gráfico.

```mermaid
flowchart TD
    login[LoginAsync]
    papel{Manager ou Administrator}
    painel[CurrentScreen Dashboard]
    venda[CurrentScreen Sale]
    sqlite[DashboardService no SQLite do terminal]
    login --> papel
    papel -->|sim| painel --> sqlite
    papel -->|nao| venda
```

## Onde entra no código

Consulta nova em [`DashboardService.cs`](src/AcaiPos.Application/Services/DashboardService.cs), registrada em `AddApplication`. Não reutiliza `GetDayReportAsync`: aquele método é um dia só e não devolve hora, dia nem produto. A leitura segue o padrão de materializar o intervalo e agregar em memória — o volume de um caixa em 30 dias cabe nisso, e evita `GroupBy` frágil no SQLite. `IClock` define o “agora”.

DTOs enxutos ao lado do serviço: totais, pontos da série, fatias e barras. O serviço exige sessão autenticada e papel Gerente ou Administrador.

A tela não engorda o [`MainWindow.xaml`](src/AcaiPos.Desktop/MainWindow.xaml). Entra como [`Views/DashboardView.xaml`](src/AcaiPos.Desktop/Views/DashboardView.xaml), no mesmo lugar em que `PedidosView` é encaixada, com `DataContext="{Binding Dashboard}"`. Os gráficos são um controle WPF (`OnRender`) com os pincéis de [`Themes/Colors.xaml`](src/AcaiPos.Desktop/Themes/Colors.xaml): coral `#D4583B`, verde e âmbar já existentes, cartão `BrushBgElevated`, raio 14. Sem biblioteca de chart, para o painel não destoar do PDV nem puxar Skia para a pré-venda. Estilos novos ficam nos recursos da view.

[`DashboardViewModel`](src/AcaiPos.Desktop/ViewModels/DashboardViewModel.cs) guarda o período, formata moeda em pt-BR e expõe os pontos. `MainViewModel` ganha a propriedade, o comando, `CanViewDashboard`, `DashboardScreenVisibility` e `IsDashboardScreen`, no mesmo estilo de Histórico e Caixa. O carregamento acontece no login (papel alto) e ao abrir o Painel. Falha na consulta não desfaz o login: a tela abre e a mensagem vai para `StatusMessage`. Logout zera a flag e volta `CurrentScreen` para `"Sale"`.

## Fluxo de login

[`docs/fluxos/01-login.md`](docs/fluxos/01-login.md) hoje diz que o sucesso abre a tela `Sale`. Atualizar o resultado, a linha de `CurrentScreen` e a tabela de papéis: Gerente e Administrador abrem o Painel; os demais abrem a Venda. O trilho de Venda continua disponível para todo mundo.