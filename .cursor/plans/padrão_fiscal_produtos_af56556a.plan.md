---
name: Padrão fiscal produtos
overview: Uma seção em Configurações grava os nove campos fiscais do produto. O formulário de produto novo passa a abrir com esses valores; a edição de um produto já cadastrado e a trava do PDV inscrito permanecem como estão.
todos:
  - id: persistir-padrao
    content: Colunas, validação compartilhada e ConfiguracaoService para os nove campos
    status: completed
  - id: tela-configuracoes
    content: Expander em Configurações com os campos e Gravar padrão
    status: completed
  - id: aplicar-produto-novo
    content: ResetProductForm e aviso pós-gravação só no produto novo, sem mexer na trava do PDV inscrito
    status: completed
isProject: false
---

# Padrão fiscal no cadastro de produtos

Os nove campos da aba Fiscal — NCM, CFOP, origem, CSOSN, CEST, CST PIS, CST COFINS, CST IBS/CBS e cClassTrib — hoje nascem com valores fixos em [`ResetProductForm`](src/AcaiPos.Desktop/ViewModels/CatalogManagementViewModel.cs) (NCM e CEST vazios, CFOP `5102`, origem `0`, CSOSN `102`, PIS/COFINS `49`, IBS/CBS `000`, cClassTrib `000001`). Esses valores passam a ser lidos da configuração local do PDV.

A seção nova fica na tela **Configurações**, ao lado de Interface, Tela de venda, Cupom fiscal e Sincronização. A tela **Configuração fiscal** continua só com emitente, certificado e NFC-e. O padrão não sobe para a central: é preferência deste terminal, como o restante de [`Configuracao`](src/AcaiPos.Domain/Entities/Configuracao.cs).

```mermaid
flowchart LR
  secao[Configuracoes: Padrao fiscal] --> gravar[Configuracao no SQLite]
  gravar --> novo[Formulario de produto novo]
  editar[Produto ja cadastrado] --> campos[Campos do proprio produto]
  inscrito[PDV inscrito] --> trava[Fiscal somente leitura]
```

## O que o formulário faz

- **Produto novo** (`_editingProductId` nulo): ao abrir a aba, em **Novo produto**, depois de salvar e ao desativar o produto que estava no formulário, os nove campos recebem o padrão gravado. Se o padrão for salvo com o formulário já nesse estado, os nove campos são atualizados na hora.
- **Produto já cadastrado**: **Editar** continua preenchendo os valores daquele produto. Salvar o padrão não mexe nesse formulário nem regrava produtos existentes.
- **PDV inscrito** (`CadastroMestreTravado`): nada muda. Nome, fiscal, categorias e o botão de salvar seguem bloqueados; preço de venda e estoque continuam editáveis.

Enquanto o terminal não está inscrito, o usuário ainda pode alterar os nove campos naquele produto antes de salvar. O padrão só evita redigitar o caso comum.

## Persistência

Novas propriedades em [`Configuracao`](src/AcaiPos.Domain/Entities/Configuracao.cs), com os mesmos valores iniciais de hoje, e um `DefinirPadraoFiscalProduto` que normaliza com as regras já usadas em [`Product.DefinirDadosFiscais`](src/AcaiPos.Domain/Entities/Product.cs): NCM vazio ou 8 dígitos, CFOP 4, origem 0–8, CSOSN 3, CEST vazio ou 7, CST PIS/COFINS 2, IBS/CBS 3, cClassTrib 6. A normalização sai para um método compartilhado, para o padrão inválido não ser gravado e o produto novo não falhar depois com a mesma mensagem.

[`ConfiguracaoService`](src/AcaiPos.Application/Services/ConfiguracaoService.cs) ganha obter e definir. [`MigrateConfiguracoesAsync`](src/AcaiPos.Infrastructure/DependencyInjection.cs) acrescenta as colunas com `AddColumnIfMissingAsync` e os mesmos `DEFAULT`, no padrão das colunas que já existem nessa tabela. O mapeamento em [`EntityConfigurations.cs`](src/AcaiPos.Infrastructure/Persistence/Configurations/EntityConfigurations.cs) acompanha os tamanhos.

## Tela

Em [`MainWindow.xaml`](src/AcaiPos.Desktop/MainWindow.xaml), um expander **Padrão fiscal dos produtos** com as duas linhas da aba Fiscal, teclado numérico e botão **Gravar padrão**. A gravação é no botão, não a cada tecla, para um NCM pela metade não disparar validação. O `MaxWidth` de 720 dessa tela sobe o suficiente para as cinco colunas. Texto curto: vale para produto novo; produto em edição não muda.

[`ConfiguracoesViewModel`](src/AcaiPos.Desktop/ViewModels/ConfiguracoesViewModel.cs) carrega e grava. [`MainViewModel`](src/AcaiPos.Desktop/ViewModels/MainViewModel.cs) avisa o cadastro depois da gravação. [`CatalogManagementViewModel`](src/AcaiPos.Desktop/ViewModels/CatalogManagementViewModel.cs) recebe `ConfiguracaoService`, guarda o padrão ao carregar e aplica em `ResetProductForm` e no aviso, só se nenhum produto cadastrado estiver no formulário.
