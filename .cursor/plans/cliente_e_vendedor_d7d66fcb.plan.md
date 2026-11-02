---
name: Cliente e vendedor
overview: Cliente e vendedor nascem em qualquer ponta e a última gravação vence. A venda aceita um comprador e, à parte, um vendedor atendente, cada um opcional. No PDV, dois botões abrem um overlay paginado para buscar e escolher.
todos:
  - id: entidades
    content: Criar Cliente e Vendedor e os campos opcionais na venda, com Migrate* no SQLite.
    status: completed
  - id: api-sync
    content: Tabelas centrais, upsert e descida por UpdatedAt, fila e ciclo de 30s, pessoas antes da venda.
    status: completed
  - id: overlay
    content: Botões no carrinho, overlay paginado, busca, foto ou avatar, novo/editar e limpar escolha.
    status: completed
  - id: config-grade
    content: Opção em configurações para trocar os blocos pela lista em linhas.
    status: completed
  - id: testes
    content: Cobrir última gravação, desde, venda com e sem comprador/vendedor.
    status: completed
isProject: false
---

# Cliente e vendedor

O operador da venda continua sendo o usuário logado (`OperatorId`): quem abre o caixa e registra a venda. O cliente entra só como comprador. O vendedor entra só como atendente vinculado àquela venda, a pessoa que atendeu o cliente. Ele não ocupa o lugar do comprador e não substitui o operador. Cada um desses vínculos aceita uma pessoa ou nenhuma.

## Cadastro

Entidades `Cliente` e `Vendedor` no domínio, com o mesmo formato: `Nome`, documento (CPF ou CNPJ só com dígitos), `Telefone`, `TelefoneSecundario`, foto opcional e a trilha já usada no catálogo (`UpdatedAt`, `DeletedAt`). Sem foto, a tela usa um avatar padrão. A foto sincroniza junto com a linha, com teto de 256 KB.

A venda ganha dois vínculos separados e opcionais. `ClienteId` e `ClienteNome` são o comprador. `VendedorId` e `VendedorNome` são o atendente. Os nomes ficam gravados no cupom. Limpar o cliente não mexe no vendedor, e o contrário também. Há um método para definir e outro para tirar em cada vínculo; um segundo id substitui só o do mesmo papel.

Sem inscrição, o PDV grava só no SQLite. Com inscrição, cada inclusão ou alteração entra na fila (`SyncAggregateType` novo para cliente e para vendedor) e desce no ciclo de 30 segundos. A última `UpdatedAt` vence a linha inteira. A descida não espera a venda fechar: é uma linha, não a troca do catálogo. Pessoas pendentes sobem antes do lote da venda.

No MySQL, `Clientes` e `Vendedores` nascem em [CatalogoSchema.GarantirAsync](src/AcaiPos.Api/Persistence/CatalogoSchema.cs), com `LojaId` e a mesma trigger de `UpdatedAt` do produto. O terminal grava e lê com o token de `/api/lotes` (`POST/GET /api/clientes` e `/api/vendedores`, `desde` no GET). O Postman continua podendo gravar com `X-Chave-Admin`. O `POST` segue enviando o `UpdatedAt` do cliente; a trigger só preenche quando o SQL não mexe na coluna.

No SQLite, um `Migrate*` cria as tabelas e as colunas novas de [Sale.cs](src/AcaiPos.Domain/Entities/Sale.cs).

## Telas

Dois botões no carrinho, no mesmo estilo dos botões atuais, abrem um overlay como o de Suprimento/Sangria em [MainWindow.xaml](src/AcaiPos.Desktop/MainWindow.xaml). Cada um mostra o nome escolhido ou o convite para escolher. No overlay: busca por nome, documento ou telefone; botão para novo e para editar; opção de ficar sem cliente ou sem vendedor.

Vendedor abre já listando todos, em páginas. Cliente abre vazio e só mostra blocos depois da busca.

O padrão visual é o bloco da grade de produtos (foto em cima, nome embaixo). Em configurações, ao lado de "Exibir produtos em blocos", uma opção passa essa lista para linhas, no estilo do resultado da busca de produtos. A página cabe na área do overlay, com anterior e próximo.

Depois que a descida grava alguém, a lista aberta relê o SQLite pelo mesmo aviso que já atualiza o catálogo na tela.

## Testes

API em SQLite, sem o MySQL da SaveInCloud: as duas pontas gravam a mesma pessoa e a `UpdatedAt` mais nova vence; o `GET ?desde=` traz só o que mudou; a venda sobe com comprador, com atendente e sem nenhum dos dois. No domínio, cada vínculo aceita um id ou nenhum, guarda o nome do papel correspondente, e escolher o vendedor não preenche o comprador.
