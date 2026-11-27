---
name: Charts do dashboard
overview: "O faturamento por dia passa a linha, as formas de pagamento ganham o percentual ao lado do nome, e o painel recebe um gráfico de vendedores. Comissão ainda não existe no banco: a taxa fica em Vendedores e o valor em dinheiro é gravado na venda no momento da conclusão."
todos:
  - id: linha-percentual
    content: Formato linha no faturamento por dia e percentual ao lado do nome em Formas de pagamento
    status: completed
  - id: comissao
    content: Colunas Vendedores.Comissao e Sales.Comissao, snapshot na conclusão, sync e campo no cadastro do vendedor
    status: completed
  - id: chart-vendedores
    content: Chart de barras verticais com os quatro índices, ordenação e vendas canceladas fora da soma
    status: completed
  - id: olho
    content: Botão de olho "Mais detalhes" no canto inferior direito de cada chart
    status: completed
isProject: false
---

# Ajustes dos charts do dashboard

## O que já existe

O painel está em [DashboardView.xaml](src/AcaiPos.Desktop/Views/DashboardView.xaml), [DashboardViewModel.cs](src/AcaiPos.Desktop/ViewModels/DashboardViewModel.cs) e [DashboardService.cs](src/AcaiPos.Application/Services/DashboardService.cs). O desenho fica em [GraficoDesempenho.cs](src/AcaiPos.Desktop/Controls/GraficoDesempenho.cs): `Area` (hoje, por hora), `Colunas` (7 e 30 dias), `Barras` (produtos, horizontais) e `Rosca` (pagamentos).

Para o gráfico de vendedores, três índices já saem das vendas concluídas deste terminal:

- valor: `Sale.Total`, agrupado por `Sale.VendedorId` (o nome já está em `Sale.VendedorNome`)
- quantidade: soma de `SaleItem.Quantity`
- ticket médio: valor dividido pelo número de vendas daquele vendedor

Venda sem atendente fica de fora. Venda cancelada também fica de fora dos quatro índices, no mesmo critério do faturamento (`SaleStatus.Completed`). O valor gravado na venda cancelada permanece na linha, só não entra na soma.

## Comissão: colunas novas

Não há taxa nem valor de comissão em lugar nenhum. Sem as colunas, o quarto índice seria sempre zero.

- `Vendedores.Comissao`: percentual de 0 a 100, duas casas. É a taxa vigente do atendente.
- `Sales.Comissao`: valor em dinheiro congelado na conclusão, `Total * taxa / 100`, arredondado em duas casas. Mudar a taxa depois não reescreve venda antiga. Venda anterior à coluna nasce com 0. Venda sem vendedor fica com 0.

A taxa entra no cadastro de vendedor do caixa (o formulário compartilhado com cliente; o campo só aparece para vendedor), com vírgula via `EntradaDecimal`. A pré-venda não cadastra vendedor (`PodeCadastrar` só vale para cliente), então o formulário dela não muda.

O snapshot acontece em `PrepararVendaAsync`, único ponto que chama `Sale.Complete()`, lendo a taxa atual do `Vendedor` antes de concluir.

Como pessoa e venda sincronizam a linha inteira, a taxa vai em `PessoaRemota` / `PessoaPedido` e o valor vai em `VendaLote` (application e API), com `Migrate*` no SQLite do caixa e `ColunaAsync` no MySQL. O hub só baixa vendedor e não o reenvia; campo a mais no JSON não apaga a taxa.

## Charts

- **Faturamento por dia:** novo `FormatoGrafico.Linha` (traço e pontos, sem o preenchimento da área). 7 e 30 dias usam linha. Hoje continua área.
- **Formas de pagamento:** ao lado do nome, o percentual sobre o total recebido, uma casa, pt-BR (`PIX  42,5%`). O valor em reais continua na linha de baixo.
- **Vendedores:** card novo ao lado de Produtos, na mesma faixa de baixo, para caber em 1366×768. Barras verticais (`Colunas`) no índice escolhido. Quatro botões ordenam, do maior para o menor: Comissão, Vendas, Produtos, Ticket. Abaixo das barras, uma lista na mesma ordem mostra os quatro números de cada vendedor. Estado vazio: sem venda com atendente no período.
- **Olho:** em cada chart (faturamento, formas, produtos, vendedores), botão no canto inferior direito, glifo `Segoe MDL2` `E7B3`, tooltip "Mais detalhes", sem comando.

Teste de domínio cobre o congelamento do valor na conclusão e a taxa rejeitada fora de 0–100.