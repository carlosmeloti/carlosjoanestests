---
name: Cadastros do Management
overview: Trocar o catálogo de amostra do Management por telas reais de cliente, produto e fornecedor, com endpoints novos na API central autorizados pela sessão da pessoa e pela permissão catalogo.gerir.
todos:
  - id: api-gestao
    content: Endpoints de gestão para categoria, produto, cliente e fornecedor, com pessoa + catalogo.gerir e loja do token
    status: completed
  - id: telas
    content: Páginas de Clientes, Produtos (com categoria) e Fornecedores, menu e atalho, e remoção do catálogo de amostra
    status: completed
  - id: testes-doc
    content: Testes da API (403, preço por loja, descida do cliente, CNPJ único) e a frase no fluxo de sincronização
    status: completed
isProject: false
---

# Cadastros reais no Management

O shell em [src/AcaiPos.Management/ViewModels/MainViewModel.cs](src/AcaiPos.Management/ViewModels/MainViewModel.cs) lista Clientes, Produtos e Fornecedores, mas a grade vem de [src/AcaiPos.Management/Models/SampleCatalog.cs](src/AcaiPos.Management/Models/SampleCatalog.cs). Quem entra no Management leva o token de pessoa (`acaipos-pessoa`, claim `store_id`). Os endpoints atuais de catálogo e de pessoas ou exigem o token do terminal, ou a `X-Chave-Admin`. O app não pode chamá-los.

A permissão `catalogo.gerir` já existe para administrador e gerente. O mesmo critério de [src/AcaiPos.Api/Controllers/EntradasNFeController.cs](src/AcaiPos.Api/Controllers/EntradasNFeController.cs) passa a valer nestes cadastros: política `Pessoa` e 403 sem a claim.

```mermaid
flowchart LR
  tela[Management]
  api[API central]
  empresa[Mestre da empresa]
  loja[Preco e saldo da loja da sessao]
  pdv[Descida do PDV]
  tela -->|Bearer pessoa| api
  api --> empresa
  api --> loja
  empresa --> pdv
  loja --> pdv
```

## API

Novos endpoints, loja sempre do token, empresa resolvida no servidor. O corpo não manda `empresa_id` nem `lojaId`.

- `GET/POST /api/gestao/categorias` e `PUT /api/gestao/categorias/{id}`. Nome, descrição, ordem, ativa e padrão. O produto precisa delas e a lista vazia de categorias hoje é válida no domínio.
- `GET /api/gestao/produtos`, `POST /api/gestao/produtos`, `PUT /api/gestao/produtos/{id}`. O `Id` nasce no servidor. Grava o mestre da empresa (nome, SKU, código de barras, unidade, categorias, ativo e o fisco que o PDV trava depois da central: NCM, CFOP, origem, CSOSN, CEST, PIS, COFINS, IBS/CBS). Preço de venda e custo vão só em `PrecosLoja` da loja da sessão. Produto novo copia esse preço para as outras lojas e abre saldo zero onde ainda não houver linha, reusando [CatalogoPosicao.GarantirInicialAsync](src/AcaiPos.Api/Services/EmpresaConsulta.cs). Alterar produto não chama `DefinirSaldoAsync`: o saldo que a nota e o caixa já gravaram permanece, e a tela só o mostra.
- `GET/POST /api/gestao/clientes` e `PUT /api/gestao/clientes/{id}`. Nome, documento, telefone e telefone secundário. Reusa as regras de [PessoasService](src/AcaiPos.Api/Services/PessoasService.cs) (documento único na empresa, `UpdatedAt` agora) para a próxima descida do PDV levar a linha. Endereço e foto ficam de fora deste corte.
- `GET/POST /api/gestao/fornecedores` e `PUT /api/gestao/fornecedores/{id}`. Campos que [Fornecedor.Criar](src/AcaiPos.Domain/Entities/Fornecedor.cs) já guarda. CNPJ único na empresa e imutável na edição. O domínio ganha um método de atualização dos demais campos. Fornecedor não desce para o SQLite do caixa.

Não reutilizar `UpsertProdutoAsync`: ele exige `Id` do cliente e sempre regrava o saldo da loja.

## Telas

Três páginas no padrão de [UsuariosPage.xaml](src/AcaiPos.Management/Views/UsuariosPage.xaml): lista à esquerda, editor à direita, Atualizar, Novo, Salvar e Voltar. Chamadas em [ApiGestao.cs](src/AcaiPos.Management/Services/ApiGestao.cs), navegação em [NavigationService.cs](src/AcaiPos.Management/Services/NavigationService.cs).

- Menu e atalho de Clientes, Produtos e Fornecedores só navegam com `PodeGerirCatalogo`.
- A página de produto inclui o cadastro curto de categoria no mesmo lugar, porque o produto aponta para ela. Não entra item novo no menu.
- Preço com vírgula, no hábito do PDV. Saldo somente leitura.
- Fisco no editor do produto, com os defaults do domínio (`CFOP 5102`, `CSOSN 102`, CST `49`).
- A grade, a pesquisa e [SampleCatalog.cs](src/AcaiPos.Management/Models/SampleCatalog.cs) saem. A página inicial fica com menu, usuário e atalhos.

## Fora deste corte

Foto de produto e de cliente, endereços do cliente, vendedor, forma de pagamento, ajuste de estoque e troca de loja na sessão.

## Documentação e testes

Uma frase em [docs/fluxos/02-sincronizacao-pdv.md](docs/fluxos/02-sincronizacao-pdv.md): o PDV continua sem subir o mestre; o Management grava categoria, produto e cliente pela sessão da pessoa, e o caixa recebe na descida. Preço e saldo seguem a regra que já está na regra `acai-pos`.

Testes da API, no estilo dos que já existem: pessoa sem `catalogo.gerir` recebe 403; gravar produto muda o preço da loja da sessão e não o saldo da outra; cliente gravado aparece em `GET /api/clientes` do terminal; segundo fornecedor com o mesmo CNPJ recebe 409.