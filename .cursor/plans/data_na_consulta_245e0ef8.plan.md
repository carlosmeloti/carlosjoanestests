---
name: Data na consulta
overview: A consulta de cotações do terminal ganha os seletores De e Até, no mesmo estilo do movimento de caixa, e o Hub passa a filtrar as cotações em aberto pela data de criação.
todos:
  - id: faixa-data
    content: Colocar os seletores De e Até na consulta de cotações e recarregar a lista ao mudar o período
    status: completed
  - id: filtro-hub
    content: Filtrar GET /api/orcamentos por de e ate, preservando a lista completa quando as datas não vêm
    status: completed
isProject: false
---

# Consulta de cotações por data

A tela de consulta de cotações no projeto AcaiPos.PreVenda precisa de um seletor de data para permitir pesquisar por cotações de dias anteriores. Existem 4 cotações feitas na data de ontem e que não estão sendo exibidas na tela de pesquisa porque a tela só exibe as cotações do dia atual. Os componentes precisam ser no mesmo estilo visual dos seletores de data do resumo do caixa do PDV.

A lista atual não corta pelo dia. `GET /api/orcamentos` devolve toda cotação da loja com situação Aberto, e a tela mostra essa lista inteira. Uma cotação sai da lista quando o PDV a importa (Assumido) ou quando a venda termina (Efetivado). O seletor passa a consultar pelo dia de criação, mantendo só as que ainda estão em aberto. As de ontem aparecem ao colocar o dia de ontem em De, desde que o caixa ainda não as tenha assumido.

O PDV usa o mesmo endereço sem datas para importar. Sem `de` e `ate`, a resposta continua sendo todas as abertas.

## Tela

Em [src/AcaiPos.PreVenda/MainWindow.xaml](src/AcaiPos.PreVenda/MainWindow.xaml), entre o título "Cotações em aberto" e a lista, entra a faixa do movimento de caixa em [src/AcaiPos.Desktop/MainWindow.xaml](src/AcaiPos.Desktop/MainWindow.xaml): painel, rótulos "De" e "Até", e dois `DatePicker` com o estilo `FieldDatePicker` já ligado pelo tema compartilhado. A linha dos campos tem 48 pixels.

Em [src/AcaiPos.PreVenda/PreVendaViewModel.cs](src/AcaiPos.PreVenda/PreVendaViewModel.cs), `DataDe` e `DataAte` começam em hoje. Mudar uma data recarrega a lista. Se Até ficar antes de De, a busca não vai e a mensagem avisa, como no caixa. A chamada fica `GET /api/orcamentos?de=yyyy-MM-dd&ate=yyyy-MM-dd`. O período é o dia local, do início de De até o fim de Até, convertido para UTC na comparação com `CriadoEm`.

## Hub

[src/AcaiPos.Hub/Controllers/HubController.cs](src/AcaiPos.Hub/Controllers/HubController.cs) recebe `de` e `ate` opcionais e entrega a [src/AcaiPos.Hub/Services/OrcamentoService.cs](src/AcaiPos.Hub/Services/OrcamentoService.cs). Com as duas datas, o filtro acrescenta `CriadoEm` no intervalo. Sem elas, o critério atual permanece.

O teste do Hub cobre o endereço sem datas e um intervalo que inclui e outro que exclui uma cotação recém-gravada. O Hub publicado precisa ser atualizado para o seletor filtrar; a cotação em execução precisa ser reaberta para mostrar a faixa.
