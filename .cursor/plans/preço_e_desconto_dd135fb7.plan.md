---
name: Preço e desconto
overview: Permitir mudar o preço e dar desconto em um item do carrinho, só naquela venda ou cotação, com um perfil novo e dois interruptores na configuração.
todos:
  - id: papel-permissoes
    content: Criar Operador avançado e as permissões de preço e desconto do item, inclusive no Hub e na sessão da cotação
    status: completed
  - id: gravar-item
    content: Gravar preço e desconto da linha na venda e no orçamento, sem alterar o catálogo
    status: completed
  - id: tela-config
    content: Editar preço e desconto no carrinho do PDV e da cotação, com os dois interruptores na configuração
    status: completed
  - id: cupom-nfce
    content: Mostrar o desconto da linha no cupom e incluí-lo no desconto do item da NFC-e
    status: completed
isProject: false
---

# Preço e desconto do item

Viável. `SaleItem` já guarda `UnitPrice` e `DiscountAmount`, mas [PrepararVendaAsync](src/AcaiPos.Application/Services/Services.cs) ignora o preço do carrinho e grava o preço de catálogo, com desconto do item sempre zero. O catálogo não será alterado.

## Permissões e perfil

Em [PermissoesDoPapel.cs](src/AcaiPos.Domain/Autorizacao/PermissoesDoPapel.cs), dois códigos novos: `venda.preco.item` e `venda.desconto.item`.

Novo papel `AdvancedOperator = 3` em [UserRole.cs](src/AcaiPos.Domain/Enums/UserRole.cs), rotulado **Operador avançado**. O papel já é inteiro na central e no PDV, então não há migração de coluna. Administrador, gerente e operador avançado recebem os dois códigos. O operador atual continua sem eles. O desconto da venda inteira (`venda.desconto`) não muda.

O papel entra no seletor do PDV e do Management. O Hub passa a guardar `Papel` e `Permissoes` no espelho de usuário, que a descida já recebe e hoje descarta, e a sessão devolve esses dados para a cotação saber quem pode editar.

Quem não tem a permissão não vê a edição. Não há PIN de supervisor nesses dois atos: o caminho é o perfil Operador avançado.

## Configuração

Dois interruptores, ligados por padrão, em Configurações do PDV e da cotação: alterar preço do item e desconto do item. Desligado, o controle some para todo mundo. Ligado, ainda depende da permissão.

## Carrinho

No PDV e na cotação, a linha mostra o preço unitário e, quando houver, o desconto da linha. Com a opção e a permissão, o preço e o desconto editam no próprio item, no mesmo espírito da quantidade.

O desconto é um valor em reais, nunca maior que quantidade vezes preço. O preço vale só para aquela venda ou cotação. Linhas do mesmo produto com preço ou desconto diferentes não se juntam.

O orçamento guarda o desconto da linha junto com o preço que já existe. Ao importar no PDV, os dois entram no carrinho. Na gravação da venda, cada linha do carrinho vira um item com esse preço e esse desconto, em vez de `AddItem` repor o preço de catálogo.

## Cupom e NFC-e

O ticket e o texto da cotação mostram o desconto da linha quando ele for maior que zero. Na NFC-e, esse desconto entra no desconto do item, somado ao rateio do desconto da venda, para o total do documento bater com o da venda.
