---
name: Posição da foto
overview: A foto do bloco deixa o tamanho fixo e passa a ocupar uma área proporcional ao bloco, diferente em cada uma das três posições, no PDV e na pré-venda.
todos:
  - id: uma-coluna
    content: Aceitar 1 bloco por linha no PDV e na pré-venda, mantendo o intervalo até 8
    status: completed
  - id: tres-posicoes
    content: Trocar o bool horizontal por Acima, Esquerda e Direita, preservando a escolha já gravada
    status: completed
  - id: cartao-visual
    content: Substituir os rádios de texto por três cartões que desenham a disposição da foto
    status: completed
  - id: tamanho-foto
    content: Trocar os 72 px e os 96 px pela área proporcional de cada posição, no PDV e na pré-venda
    status: completed
isProject: false
---

# Posição da foto no bloco

Viável. A grade já é um `UniformGrid` e o bloco já troca o miolo por visibilidade. Incluir 1 coluna e uma terceira posição não mexe em foto, sync nem hub. Quem já escolheu horizontal continua com a foto à esquerda; quem ficou no vertical continua com a foto acima.

## Quantidade

`BlocosPorLinha` hoje recusa 1 em [Configuracao.cs](src/AcaiPos.Domain/Entities/Configuracao.cs) (`porLinha < 2 ? 2`) e nas listas `2..8` do PDV e da pré-venda. O intervalo passa a ser de 1 a 8. O padrão continua 4. Uma coluna no `UniformGrid` já existe no WPF; o bloco ocupa a largura da área de produtos.

A posição e a quantidade ficam independentes. Uma coluna por linha não troca a posição sozinha.

## Três posições

O bool `BlocosHorizontais` só distingue acima e à esquerda. Ele vira um valor com três estados, gravado como inteiro:

- `Acima` (0): foto em cima; embaixo, nome e depois preço. É o bloco vertical de hoje.
- `Esquerda` (1): foto na primeira coluna; nome e preço na segunda. É o bloco horizontal de hoje.
- `Direita` (2): nome e preço na primeira coluna; foto na segunda.

No PDV, coluna nova `PosicaoFotoBloco` em `Configuracoes`, no mesmo `MigrateConfiguracoesAsync` de [DependencyInjection.cs](src/AcaiPos.Infrastructure/DependencyInjection.cs). Quem já tem `BlocosHorizontais = 1` recebe `Esquerda`. Não há `dotnet ef`.

Na pré-venda, o campo entra em [AjustesLocais.cs](src/AcaiPos.PreVenda/AjustesLocais.cs). JSON antigo sem o campo usa o bool que já está no arquivo: horizontal vira esquerda, o resto fica acima.

O bloco em [MainWindow.xaml](src/AcaiPos.Desktop/MainWindow.xaml) (por volta da linha 606) e o equivalente da pré-venda ganham o terceiro miolo, foto ancorada à direita. Sem foto marcada, a imagem continua oculta e o texto ocupa o bloco. A pré-venda mantém a linha de estoque sob o preço.

## Configuração visual

No lugar dos rádios "Vertical" e "Horizontal", três opções lado a lado, com quebra se a seção estreitar. Cada uma é um rádio cujo conteúdo é um retângulo pequeno:

- foto à esquerda: quadrado e, ao lado, duas faixas (nome, preço)
- foto acima: quadrado em cima e duas faixas embaixo
- foto à direita: duas faixas e o quadrado ao lado

A opção marcada usa a borda de destaque já usada nos blocos selecionados. O texto curto fica sob o desenho: "Foto à esquerda", "Foto acima", "Foto à direita". A mesma peça aparece em Tela de venda do PDV e nas configurações da pré-venda. O tema compartilhado em [Colors.xaml](src/AcaiPos.Desktop/Themes/Colors.xaml) recebe o estilo do cartão, para as duas telas não divergirem.

## Tamanho da foto

Hoje a foto ao lado mede 72 px e a foto acima para em 96 px, no bloco do PDV em [MainWindow.xaml](src/AcaiPos.Desktop/MainWindow.xaml) e no da pré-venda. Esses tamanhos saem. A área passa a ser uma fatia do próprio bloco, igual nas duas telas. A foto não distorce: cabe nessa área e fica centralizada. Sem foto marcada, o texto continua sem quadro vazio.

- Foto à esquerda: a primeira metade da largura é da foto. Na altura, sobram cerca de 5% em cima e 5% embaixo, e a foto usa os 90% do meio, perto das margens.
- Foto acima: a foto usa 60% da altura do bloco. A largura acompanha a proporção da imagem, sem esticar até as laterais. Nome e preço ficam nos 40% de baixo.
- Foto à direita: a segunda metade da largura é da foto, com os mesmos 90% de altura e as mesmas margens curtas.

O miolo do botão precisa preencher o bloco na vertical, senão a porcentagem se mede pela miniatura e não pelo bloco. Com uma coluna por linha o bloco é largo: a altura mínima acompanha a largura para a área de 50% por 90% não voltar a ser um quadrado pequeno. Com várias colunas, o piso continua o mínimo que o bloco já tem hoje.
