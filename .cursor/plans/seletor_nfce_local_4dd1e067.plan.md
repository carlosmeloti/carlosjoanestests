---
name: Seletor NFCe local
overview: Adicionar na tela de Configurações do PDV um controle local que decide se o botão Ligado/Desligado do cupom fiscal aparece na efetivação. Quando ficar oculto, a emissão segue um valor fixo, Ligado ou Desligado.
todos:
  - id: dominio
    content: Campos, migração SQLite e métodos de Configuracao/ConfiguracaoService
    status: completed
  - id: config-ui
    content: Expander Cupom fiscal em Configurações, com subopção Ligado/Desligado
    status: completed
  - id: efetivacao
    content: Ocultar o botão na efetivação e aplicar o valor fixo ao abrir o pagamento
    status: completed
isProject: false
---

# Seletor local do cupom fiscal

Hoje o botão `Cupom fiscal: LIGADO/DESLIGADO` em [src/AcaiPos.Desktop/MainWindow.xaml](src/AcaiPos.Desktop/MainWindow.xaml) (por volta da linha 2248) sempre aparece na efetivação. Ao abrir o painel, [MainViewModel.StartPayment](src/AcaiPos.Desktop/ViewModels/MainViewModel.cs) copia o valor de `EmitirPorPadrao` da configuração fiscal e o operador pode inverter.

A nova opção entra na entidade local `Configuracao` (a mesma de interface, blocos e hub), na tela Configurações. O checkbox fiscal "Emitir cupom fiscal por padrão" permanece: ele só define o estado inicial quando o seletor continua visível.

```mermaid
flowchart TD
  abrir[Abre efetivacao] --> visivel{Exibir seletor?}
  visivel -->|sim| padrao[Usa EmitirPorPadrao e mostra o botao]
  visivel -->|nao| fixo{Predefinido}
  fixo -->|Ligado| emite[Emite NFC-e e mostra CPF]
  fixo -->|Desligado| naoEmite[Nao emite e oculta CPF]
```

## Persistência

Em [Configuracao.cs](src/AcaiPos.Domain/Entities/Configuracao.cs), dois campos com método de domínio no mesmo estilo de `DefinirExibicaoVenda`:

- `ExibirSeletorCupomFiscal`, padrão `true` (PDVs já instalados continuam com o botão).
- `CupomFiscalLigado`, padrão `false`. Só vale quando o seletor está oculto.

Espelhar em [EntityConfigurations.cs](src/AcaiPos.Infrastructure/Persistence/Configurations/EntityConfigurations.cs) e em `MigrateConfiguracoesAsync` de [DependencyInjection.cs](src/AcaiPos.Infrastructure/DependencyInjection.cs), com `AddColumnIfMissingAsync` (`INTEGER NOT NULL DEFAULT 1` e `DEFAULT 0`) e as mesmas colunas no `CREATE TABLE`.

Em [ConfiguracaoService.cs](src/AcaiPos.Application/Services/ConfiguracaoService.cs), `ObterSeletorCupomFiscalAsync` devolve os dois bools e `DefinirSeletorCupomFiscalAsync` grava os dois.

## Tela de configurações

Novo expander "Cupom fiscal" em [MainWindow.xaml](src/AcaiPos.Desktop/MainWindow.xaml), depois de "Tela de venda", no mesmo padrão dos checkboxes atuais:

- Checkbox "Exibir seletor de cupom fiscal na efetivação".
- Texto curto: desmarcado, a NFC-e sai no estado escolhido abaixo, sem o botão na venda.
- Radios "Ligado" e "Desligado", visíveis só com o checkbox desmarcado. Gravação imediata, como interface e exibição da venda, em [ConfiguracoesViewModel.cs](src/AcaiPos.Desktop/ViewModels/ConfiguracoesViewModel.cs).

## Efetivação

Em `StartPayment`:

- Se `ExibirSeletorCupomFiscal`, `EmitirCupomFiscal` continua vindo de `EmitirPorPadraoAsync`.
- Se não, `EmitirCupomFiscal` recebe `CupomFiscalLigado`.

`CupomFiscalSeletorVisibility` no `MainViewModel` controla o botão. O campo de CPF já depende de `EmitirCupomFiscal`, então acompanha o valor fixo: aparece quando a predefinição está Ligada e some quando está Desligada. `CompleteSaleAsync` segue lendo `EmitirCupomFiscal`, sem mudança no fluxo de emissão.