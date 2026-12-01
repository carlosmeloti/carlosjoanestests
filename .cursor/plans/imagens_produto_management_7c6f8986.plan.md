---
name: Imagens produto Management
overview: Aba de imagens no cadastro de produtos do Management, gravando até 5 fotos na central com o redutor já usado no PDV e marcando uma como vitrine. A descida do catálogo já publica essas linhas; não muda o sincronismo.
todos:
  - id: api-imagens
    content: GET/PUT /api/gestao/produtos/{id}/imagens reusando AplicarImagensAsync e teste de substituição
    status: completed
  - id: aba-imagens
    content: "Aba Imagens no cadastro: picker, redutor alinhado a ProductImage, vitrine e salvar"
    status: completed
isProject: false
---

# Imagens de produto no Management

A tabela, o teto (5 fotos, lado 800 px, base64 até 200 mil caracteres) e a descida já existem. [`CatalogoService.ImagensAlteradasAsync`](src/AcaiPos.Api/Services/CatalogoService.cs) inclui `ProductImages` em `CatalogoRemoto.Imagens`, e o PDV aplica isso em [`SincronizadorCatalogo`](src/AcaiPos.Infrastructure/Sync/SincronizadorCatalogo.cs). O Management só lista e grava o mestre em `GET/POST/PUT /api/gestao/produtos`, sem fotos.

## API de gestão

Novos endpoints em [`GestaoController`](src/AcaiPos.Api/Controllers/GestaoController.cs), sessão de pessoa, produto da empresa da loja:

- `GET /api/gestao/produtos/{id}/imagens`
- `PUT /api/gestao/produtos/{id}/imagens`

O corpo do PUT é a lista completa (id opcional, conteúdo base64, `EhVitrine`). A gravação reusa a substituição de [`CatalogoService.AplicarImagensAsync`](src/AcaiPos.Api/Services/CatalogoService.cs): no máximo 5, no máximo uma vitrine, base64 válido, ordem 1–5, imagem ausente recebe `Encerrar` para a descida enxergar a remoção. `UpdatedAt` da gravação é `DateTime.UtcNow` do servidor. Ids novos nascem na API.

DTOs em [`GestaoDtos.cs`](src/AcaiPos.Api/Dtos/GestaoDtos.cs) e espelho em [`CadastroDtos.cs`](src/AcaiPos.Management/Services/CadastroDtos.cs). Métodos em [`ApiGestao`](src/AcaiPos.Management/Services/ApiGestao.cs). Um caso em [`GestaoCadastroTests`](tests/AcaiPos.Api.Tests/GestaoCadastroTests.cs): gravar duas, marcar vitrine, substituir por uma e conferir a encerrada.

O corpo de `ProdutoGestao` permanece sem as fotos, para a listagem não carregar base64.

## Aba no cadastro

Em [`ProdutosPage.xaml`](src/AcaiPos.Management/Views/ProdutosPage.xaml) e [`ProdutosPage.xaml.cs`](src/AcaiPos.Management/Views/ProdutosPage.xaml.cs), terceira aba **Imagens**, no mesmo padrão de Cadastro e Fisco.

[`ProdutosViewModel`](src/AcaiPos.Management/ViewModels/ProdutosViewModel.cs):

- Ao abrir um produto já salvo, `GET` das imagens. Produto novo mostra que é preciso salvar o cadastro antes.
- Incluir via `FilePicker` (o mesmo de [`FiscalPage`](src/AcaiPos.Management/Views/FiscalPage.xaml.cs)), várias escolhas até o teto de `ProductImage.Maximo`.
- Cada arquivo passa por [`RedutorDeImagem.ParaJpegAsync`](src/AcaiPos.Management/Imagens/RedutorDeImagem.cs). Os literais `800` e `200_000` passam a ser `ProductImage.LadoMaximo` e `ProductImage.TetoBase64`, o mesmo teto do [`RedutorDeImagem`](src/AcaiPos.Desktop/Imagens/RedutorDeImagem.cs) do PDV.
- Prévia com `ImageSource.FromStream`, remover, e um controle de vitrine que deixa só uma marcada.
- Salvar imagens é comando próprio, depois do produto existir, com `PUT` da lista inteira. O botão Salvar produto continua só no mestre.
