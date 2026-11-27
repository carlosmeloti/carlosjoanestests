---
name: Empresa e cadastro mestre
overview: Introduzir Empresa como dona do cadastro mestre numa instalação da API, e separar preço e saldo por loja, sem mudar a vista que o PDV e o hub já consomem.
todos:
  - id: empresa-loja
    content: Criar Empresa, ligar Store.EmpresaId, backfill de uma empresa, inscrição na empresa existente e claim empresa_id no token.
    status: completed
  - id: mestre-empresa
    content: Trocar LojaId por EmpresaId em categoria, produto, forma, cliente e vendedor; índices únicos; leituras, semeadura e WhatsApp pela empresa; Garantir que recusa colisão de chave natural.
    status: completed
  - id: preco-saldo
    content: Criar PrecosLoja e SaldosLoja, projetar o DTO da loja, limitar preço e delta de estoque à loja do token e copiar preço inicial com saldo zero para as outras lojas.
    status: completed
  - id: usuarios-vinculo
    content: Replicar VinculoLoja para todas as lojas ao criar ou alterar usuário e ao inscrever loja nova.
    status: completed
  - id: testes-docs
    content: Testar duas lojas (mestre compartilhado, preços e saldos independentes, cliente e usuário visíveis) e atualizar a regra acai-pos e o fluxo 02.
    status: completed
isProject: false
---

# Empresa e cadastro compartilhado

Uma instalação da `AcaiPos.Api` passa a ser uma empresa. Outra empresa continua sendo outra API, como a `Softaway.Api` já faz ao apontar o CNPJ para o endereço do cliente. O CNPJ fiscal permanece na loja.

O PDV e o hub continuam sendo de uma loja. O contrato que eles já descem (`SalePrice`, `StockQuantity`, cliente, vendedor, usuário) não muda de forma. Quem muda é o MySQL central: o mestre deixa de ser filtrado por `LojaId` e o preço e o saldo deixam de morar na linha do produto.

```mermaid
flowchart TD
  empresa[Empresa]
  lojaA[Loja A]
  lojaB[Loja B]
  mestre[Produto categoria forma cliente vendedor usuario]
  precoA[Preco e saldo da loja A]
  precoB[Preco e saldo da loja B]
  pdvA[PDV e hub da loja A]
  empresa --> lojaA
  empresa --> lojaB
  empresa --> mestre
  mestre --> precoA
  mestre --> precoB
  lojaA --> precoA
  lojaB --> precoB
  precoA --> pdvA
```

## O que é de quem

Da empresa, um único `Id` em todas as lojas:

- Categoria, produto (nome, SKU, código de barras, categorias, dados fiscais, `IsActive`), forma de pagamento, cliente e endereços, vendedor.
- Usuário. O login já é único no banco. O que falta é o vínculo em todas as lojas.

Da loja, como hoje:

- Venda, pagamento, caixa, movimento de caixa, movimento de estoque, documento fiscal, terminal, pedido, WhatsApp e o CNPJ.
- Preço de venda, preço de custo e saldo de cada produto.

`IsActive` do produto e o perfil fiscal (NCM, CFOP, CSOSN) ficam no mestre neste corte. Desligar um produto esconde ele em todas as lojas. CFOP por UF não entra agora.

O SQLite do caixa não ganha tabela de empresa. `Product.SalePrice` e `Product.StockQuantity` continuam sendo a vista daquela loja. O mesmo vale para o espelho do hub em [src/AcaiPos.Hub/Persistence/HubDbContext.cs](src/AcaiPos.Hub/Persistence/HubDbContext.cs).

## Modelo central

Entidade `Empresa` (`Id`, `Nome`). Na carga inicial nasce uma linha e todas as `Stores` recebem `EmpresaId`. Inscrição nova em [src/AcaiPos.Api/Services/InscricaoService.cs](src/AcaiPos.Api/Services/InscricaoService.cs) pendura a loja nessa única empresa; não cria outra.

`Category`, `Product`, `FormaPagamento`, `Cliente` e `Vendedor` trocam a sombra `LojaId` por `EmpresaId` em [src/AcaiPos.Api/Persistence/CentralDbContext.cs](src/AcaiPos.Api/Persistence/CentralDbContext.cs). Índices únicos passam a ser por empresa: nome da categoria, SKU do produto, descrição da forma. Documento do cliente, quando preenchido, é único na empresa.

Duas tabelas novas:

- `PrecosLoja` — `ProductId`, `LojaId`, `SalePrice`, `CostPrice`, `UpdatedAt`.
- `SaldosLoja` — `ProductId`, `LojaId`, `Quantity`, `UpdatedAt`.

No contexto central, `SalePrice`, `CostPrice` e `StockQuantity` deixam de ser colunas de `Products`. O domínio local continua com esses campos. `GET /api/catalogo` preenche o DTO com o preço e o saldo da loja do token.

Regras de escrita:

- Gravar produto grava o mestre da empresa e o preço e o saldo só da loja do token.
- Cada outra loja recebe, uma vez, uma cópia desse preço e saldo zero, se ainda não tiver linha.
- Loja nova, com catálogo já existente, recebe a cópia do preço mais antigo de cada produto e saldo zero.
- `POST /api/catalogo/precos` e o upsert da loja só alteram `PrecosLoja` daquela loja.
- `LoteService.SomarDeltaDoProdutoAsync` soma em `SaldosLoja` da loja do token. O saldo da outra loja não se move.
- A descida inclui o produto se o mestre, o preço ou o saldo daquela loja mudou depois do cursor.

Semeadura: `TemCadastroAsync` olha a empresa, não a loja. A segunda loja recebe 409 e baixa o mestre, no caminho que [src/AcaiPos.Infrastructure/Sync/SincronizadorCatalogo.cs](src/AcaiPos.Infrastructure/Sync/SincronizadorCatalogo.cs) já trata como catálogo existente. Ela passa a usar os `Id` da empresa. Isso vale para uma loja nova, sem venda aberta.

Pessoas: [src/AcaiPos.Api/Services/PessoasService.cs](src/AcaiPos.Api/Services/PessoasService.cs) deixa de recusar "pessoa de outra loja" e filtra por empresa. A descida manda o cadastro inteiro da empresa para cada loja. Dois caixas offline que criarem o mesmo documento com `Id` diferente não são fundidos neste corte: a segunda subida recebe 409 e permanece pendente.

Usuários: ao criar ou alterar papel, o mesmo `VinculoLoja` é gravado em todas as lojas. Ao nascer uma loja, os usuários já existentes ganham vínculo nela. A descida em [src/AcaiPos.Api/Services/UsuariosService.cs](src/AcaiPos.Api/Services/UsuariosService.cs) continua pelo vínculo da loja do token. O Management segue entrando numa loja; a troca de loja na sessão fica fora.

O token do terminal ganha a claim `empresa_id`, lida da loja no servidor. Nenhum corpo de pedido envia empresa. WhatsApp e a página de cardápio leem o produto da empresa e o preço da loja do número.

## Carga do banco que já existe

Não há pasta `Migrations`. O ajuste entra num `Garantir` novo, chamado em [src/AcaiPos.Api/Program.cs](src/AcaiPos.Api/Program.cs) junto de `LojaSchema` e `CatalogoSchema`, idempotente para o banco novo criado por `EnsureCreated` e para o MySQL antigo.

Ordem: criar `Empresas`, preencher `Stores.EmpresaId`, copiar `LojaId` para `EmpresaId` nas tabelas mestres, copiar preço e saldo atuais para as tabelas da loja dona da linha, só então trocar os índices e remover `LojaId`.

Se o mesmo SKU, o mesmo nome de categoria, a mesma descrição de forma ou o mesmo documento de cliente já existir em duas lojas, o `Garantir` para e lista o conflito. Não funde cadastros sozinho. Com uma loja só, o caminho segue direto.

## Fora deste corte

Crediário, tela de troca de loja no Management, fusão de dois clientes com documento igual e `Id` diferente, e CFOP por loja.

## Documentos

Atualizar o invariante em [.cursor/rules/acai-pos.mdc](.cursor/rules/acai-pos.mdc) e o fluxo em [docs/fluxos/02-sincronizacao-pdv.md](docs/fluxos/02-sincronizacao-pdv.md): semeadura e leitura de mestre por empresa; preço e saldo pela loja do token. A frase do hub em [.cursor/rules/hub.mdc](.cursor/rules/hub.mdc) continua válida, porque a leitura ainda usa a loja do token para montar a vista.
