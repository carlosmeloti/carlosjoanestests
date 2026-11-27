# Plano de Implementação --- Módulo de Fidelização de Clientes (Estágio 1)

## Cashback próprio administrado pelo ERP

**Documento para análise e planejamento pelo Cursor AI**\
**Escopo:** Estágio 1 --- programa de cashback financiado pelo próprio
estabelecimento e administrado pela infraestrutura do ERP.\
**Objetivo deste documento:** apresentar requisitos funcionais, regras
de negócio, responsabilidades arquiteturais, entidades conceituais,
fluxos e critérios de aceitação. O Cursor deverá analisar a solução
existente e produzir seu próprio plano técnico de implementação,
respeitando a arquitetura, os padrões e as convenções já adotados no
código.

------------------------------------------------------------------------

# 1. Orientação inicial ao Cursor

Antes de propor alterações ou implementar qualquer código:

1.  Analise a solução completa e identifique os projetos, camadas,
    aplicações, APIs, bancos de dados e mecanismos de sincronização
    existentes.
2.  Identifique onde estão implementados:
    -   cadastro e manutenção de clientes;
    -   cadastro de empresas e lojas;
    -   vendas, itens de venda, pagamentos e cancelamentos;
    -   devoluções e estornos;
    -   autenticação, autorização e identificação da empresa/loja;
    -   sincronização entre PDV e API central;
    -   funcionalidades administrativas e relatórios.
3.  Verifique como o sistema identifica uma empresa, uma loja, um
    terminal/PDV e uma venda. Reutilize os identificadores e
    relacionamentos existentes.
4.  Examine os padrões atuais de persistência, transações, DTOs,
    validações, serviços, repositórios, logs e tratamento de erros.
5.  Não presuma nomes de projetos, tabelas, classes, propriedades ou
    endpoints. Descubra os nomes reais no código.
6.  Não crie uma arquitetura paralela nem introduza tecnologias
    desnecessárias. A implementação deverá se integrar à solução
    existente.
7.  Não altere o fluxo de sincronização atual sem demonstrar a
    necessidade e avaliar seus impactos.
8.  Ao final da análise, produza um plano técnico próprio, dividido em
    etapas, arquivos/projetos afetados, alterações de banco, contratos
    de API, riscos, dependências e testes. **Não comece a implementação
    antes de apresentar esse plano.**

## 1.1 Contexto arquitetural conhecido

As seguintes informações são premissas de contexto a serem confirmadas
no código:

-   O PDV é uma aplicação desenvolvida em .NET MAUI, inicialmente
    direcionada ao desktop e com interface orientada ao uso em
    touchscreen.
-   O PDV mantém dados locais e utiliza SQLite em seu contexto
    operacional.
-   O PDV sincroniza dados bidirecionalmente com uma API central remota.
-   A API central recebe dados dos PDVs e dos demais componentes que já
    participam da arquitetura e persiste os dados no banco central,
    atualmente baseado em MySQL.
-   O PDV **não deve ser conectado à API de um Hub local** para
    implementar esta funcionalidade. O fluxo de integração do PDV
    permanece direcionado à API central remota.
-   Existe uma aplicação administrativa/ERP que deverá oferecer a
    configuração do programa de fidelização e a consulta gerencial. O
    Cursor deverá identificar sua estrutura real e a forma como ela se
    comunica com a API central.
-   O programa de cashback deverá possuir abrangência empresarial. Quando uma empresa possuir múltiplas lojas, todas deverão compartilhar as mesmas regras de fidelização e as carteiras dos clientes deverão ser globais dentro daquela empresa.
Os créditos concedidos em qualquer loja poderão ser utilizados em qualquer outra loja pertencente à mesma empresa, respeitando as regras vigentes.
A API central será responsável pelo gerenciamento unificado das carteiras, garantindo consistência dos saldos, rastreabilidade das movimentações e prevenção de resgates duplicados.
Cada movimentação deverá preservar a identificação da loja em que ocorreu, permitindo análises gerenciais individualizadas e consolidadas.

Se alguma premissa estiver desatualizada ou divergir do código, registre
a divergência no plano e proponha a adequação sem inventar dependências.

------------------------------------------------------------------------

# 2. Visão geral e objetivo do módulo

Criar um módulo denominado **Fidelização de Clientes**, cujo primeiro
recurso será o **Cashback próprio**.

O estabelecimento define as regras comerciais, financia os créditos
concedidos e administra o programa pelo ERP. O cliente acumula créditos
promocionais ao realizar compras elegíveis e pode utilizá-los em compras
futuras, respeitando as condições configuradas.

Neste estágio:

-   O cashback é financiado pelo próprio estabelecimento.
-   O crédito é promocional e destinado à utilização em compras no
    próprio estabelecimento ou no escopo de lojas definido pelo
    programa.
-   Não há saque, transferência entre pessoas, transferência via Pix ou
    conversão em dinheiro.
-   Não há integração obrigatória com plataformas externas de
    fidelidade, bancos, adquirentes ou carteiras de terceiros.
-   Não há programa compartilhado entre estabelecimentos independentes.
-   A arquitetura deve permitir uma futura integração com provedores
    externos, mas essa extensibilidade não deve aumentar
    desnecessariamente o escopo do Estágio 1.

O cashback não deve ser tratado como uma simples coluna de saldo no
cadastro do cliente. Deve existir histórico financeiro-promocional
auditável de todas as movimentações.

# 3. Escopo funcional

O módulo deverá contemplar:

1.  Cadastro e identificação de clientes participantes.
2.  Configuração do programa de cashback por empresa e, quando
    aplicável, por loja.
3.  Definição de regras e campanhas de concessão.
4.  Geração de cashback a partir de vendas elegíveis.
5.  Consulta da carteira e do saldo do cliente (`CashbackWallet`).
6.  Resgate parcial ou total, conforme as regras.
7.  Controle de validade e expiração dos créditos.
8.  Estorno de créditos e resgates em cancelamentos e devoluções.
9.  Histórico/extrato completo de movimentações.
10. Relatórios gerenciais e indicadores no ERP administrativo.
11. Comunicação ao cliente sobre créditos e vencimentos, caso já exista
    infraestrutura de notificações. Se não existir, o Cursor deverá
    separar essa integração como etapa opcional, sem torná-la
    dependência do núcleo do cashback.

# 4. Conceitos e terminologia

Para evitar ambiguidades, utilizar os seguintes conceitos:

-   **Programa de fidelização:** conjunto de regras habilitadas pelo
    estabelecimento.
-   **Cashback:** crédito promocional concedido ao cliente em razão de
    uma compra elegível.
-   **Carteira (`CashbackWallet`):** visão consolidada dos créditos e
    débitos do cliente dentro de um determinado escopo de programa.
-   **Lançamento/Transação:** registro individual e imutável de crédito,
    resgate, estorno, expiração ou ajuste autorizado.
-   **Crédito:** valor concedido ao cliente, ainda sujeito a eventual
    prazo de liberação e validade.
-   **Saldo pendente:** crédito registrado, mas ainda não liberado para
    resgate.
-   **Saldo disponível:** valor liberado e ainda não utilizado ou
    expirado.
-   **Saldo reservado:** valor temporariamente comprometido durante uma
    operação de resgate, se o desenho transacional exigir reserva.
-   **Resgate:** utilização de cashback como desconto em uma venda.
-   **Estorno:** reversão total ou parcial de uma movimentação anterior,
    sempre vinculada ao lançamento original.
-   **Expiração:** perda do direito de utilização de um crédito após o
    vencimento, registrada como movimentação própria.
-   **Campanha/regra:** configuração que determina quando e quanto
    cashback será concedido.

Os valores monetários deverão utilizar o tipo decimal apropriado, nunca
ponto flutuante binário. A precisão e o arredondamento devem seguir o
padrão já adotado pelo sistema e as regras monetárias brasileiras.

# 5. Regras de negócio

As regras abaixo definem o comportamento esperado. O Cursor deverá
verificar se alguma regra já existe em outro módulo e propor seu
reaproveitamento.

## 5.1 Habilitação do programa

-   O programa deverá poder ser habilitado ou desabilitado pelo usuário
    administrativo autorizado.
-   A configuração deverá respeitar o escopo de empresa/loja já
    utilizado pelo ERP.
-   Deve ser possível definir se as regras valem para todas as lojas da
    empresa ou apenas para lojas selecionadas, caso a modelagem atual
    permita esse nível de configuração.
-   A desativação do programa impede novas concessões, mas não deve
    apagar carteiras, lançamentos ou créditos existentes.
-   A política para resgates após a desativação deverá ser configurável
    ou claramente definida. Sugestão inicial: permitir resgates de
    créditos já disponíveis, salvo bloqueio administrativo explícito e
    auditado.

## 5.2 Identificação do cliente

-   O cliente deverá ser identificado no PDV por um identificador já
    existente no cadastro, preferencialmente CPF ou telefone,
    respeitando a política de privacidade e os dados efetivamente
    disponíveis.
-   O identificador não deve ser tratado como chave primária técnica.
    Deve-se utilizar o ID interno do cliente.
-   A consulta deverá confirmar que o cliente pertence ao escopo de
    atendimento permitido pelo programa.
-   O PDV deverá permitir concluir uma venda sem adesão ao cashback,
    quando a política comercial assim permitir.
-   Evitar criar cadastros duplicados automaticamente apenas porque o
    CPF ou telefone foi digitado. Reutilizar o fluxo atual de
    localização/cadastro de clientes.

## 5.3 Regras de concessão

O programa deverá permitir configurar, no mínimo:

-   Percentual de cashback sobre o valor elegível da compra.
-   Valor mínimo de compra, se aplicável.
-   Prazo de validade dos créditos.
-   Prazo de liberação do crédito após a venda, se necessário.
-   Limite máximo de cashback por venda, se aplicável.
-   Regras de arredondamento.
-   Possibilidade de restringir a concessão a determinados produtos,
    categorias ou grupos, se a estrutura atual de produtos permitir isso
    sem grande complexidade.
-   Período de vigência da regra/campanha.
-   Ativação e desativação da regra.

O valor-base do cálculo deverá ser definido explicitamente. Recomendação
inicial: considerar o total efetivamente pago pelos itens elegíveis,
após descontos, excluindo valores que não representem venda de
mercadoria/serviço elegível, como frete ou taxas, quando existirem. O
Cursor deverá mapear os componentes reais do total da venda e propor a
fórmula compatível com o domínio existente.

Não conceder cashback sobre o valor pago com o próprio cashback,
evitando geração recursiva de crédito. Se a venda tiver múltiplas formas
de pagamento, a regra deverá considerar o valor efetivamente pago em
dinheiro/meios externos, descontando a parcela liquidada com cashback.

O cálculo deve ocorrer no servidor central, que é a autoridade das
regras e do saldo. O PDV pode exibir uma simulação informativa, mas não
deve ser a autoridade final para conceder créditos.

## 5.4 Momento de concessão

-   A concessão deve estar vinculada a uma venda identificável e
    persistida.
-   Deve-se definir no plano técnico o momento correto para gerar o
    crédito, considerando o ciclo atual de venda e sincronização.
-   Uma venda ainda não confirmada/sincronizada não pode gerar crédito
    definitivo no servidor.
-   A mesma venda não pode gerar cashback mais de uma vez, mesmo em caso
    de reenvio da sincronização, timeout ou repetição de requisição.
-   Se houver prazo de liberação, o crédito deverá permanecer pendente
    até a data/hora definida.
-   Se não houver prazo de liberação, o crédito poderá ficar disponível
    após a confirmação central da venda.

## 5.5 Resgate

-   O cliente poderá utilizar saldo disponível como desconto em uma nova
    venda.
-   O resgate poderá ser parcial ou total, conforme as regras.
-   Deve ser possível configurar um limite percentual de utilização
    sobre o valor elegível da venda.
-   Deve ser possível configurar valor mínimo de compra para permitir
    resgate.
-   O resgate não poderá exceder o saldo disponível.
-   O resgate não poderá exceder o limite permitido para a venda.
-   O valor resgatado deverá ser registrado como forma de
    desconto/pagamento conforme o modelo financeiro já existente, sem
    duplicar ou distorcer os totais da venda.
-   O PDV deverá receber uma confirmação inequívoca do servidor central
    antes de finalizar a venda com cashback.
-   A mesma solicitação de resgate não poderá ser processada duas vezes.
-   Se a venda falhar ou for cancelada após a reserva/consumo do saldo,
    deverá ocorrer a liberação ou o estorno correspondente.
-   A operação deverá ser atômica no servidor central: não pode haver
    saldo consumido sem uma operação de resgate rastreável.

## 5.6 Expiração

-   Cada crédito deverá possuir data de vencimento própria, calculada
    conforme a regra vigente no momento da concessão.
-   A alteração futura da regra de validade não deverá modificar
    retroativamente a validade de créditos já concedidos.
-   Créditos vencidos não poderão ser resgatados.
-   A expiração deverá ser registrada no histórico, não apenas removida
    do saldo.
-   O processamento da expiração deverá ser idempotente, podendo ser
    executado novamente sem duplicar lançamentos.
-   O sistema deverá definir se a expiração é processada por tarefa
    agendada, consulta sob demanda ou combinação dos dois mecanismos,
    considerando a infraestrutura existente.

## 5.7 Cancelamentos, devoluções e estornos

-   Cancelamento integral de venda deverá reverter o cashback concedido
    por aquela venda.
-   Devolução parcial deverá reverter proporcionalmente o cashback
    correspondente aos itens/valores devolvidos, respeitando a fórmula
    original.
-   Se o cashback originado pela venda já tiver sido utilizado, o
    sistema deverá aplicar uma política explícita para o saldo
    insuficiente. Não permitir saldo inconsistente ou negativo
    silencioso.
-   O plano técnico deverá propor a política para esse cenário.
    Alternativas incluem registrar saldo devedor promocional/bloqueio de
    novos resgates até compensação, ou tratar o estorno por regra
    comercial autorizada. A escolha deverá ser documentada antes da
    implementação.
-   Se uma venda que utilizou cashback for cancelada, o valor resgatado
    deverá ser devolvido à carteira, respeitando a validade original ou
    uma política de restauração claramente definida.
-   Todo estorno deve referenciar a venda e o lançamento original.
-   Estornos não devem apagar nem editar o histórico original; devem
    gerar lançamentos compensatórios.

## 5.8 Ajustes manuais

-   Ajustes manuais de saldo devem ser restritos a perfis autorizados.
-   Todo ajuste exige motivo, usuário responsável, data/hora e
    identificação da empresa/loja.
-   Ajustes devem gerar lançamento auditável.
-   Não disponibilizar edição direta do saldo da carteira.

## 5.9 Escopo entre lojas

O Cursor deverá examinar a modelagem de empresa e lojas e propor o
escopo de carteira:

-   Carteira por cliente e empresa, compartilhada entre lojas da mesma
    empresa; ou
-   Carteira por cliente, empresa e loja, com saldos independentes.

Recomendação de produto: permitir que o programa defina seu escopo, mas
isso poderá ser simplificado no primeiro incremento caso a arquitetura
atual não comporte a configuração sem impacto elevado. A decisão deve
ser explícita, pois afeta chaves, consultas, resgates, relatórios e
sincronização.

------------------------------------------------------------------------

# 6. Arquitetura e responsabilidades

## 6.1 Fluxo lógico

A arquitetura pretendida é:

**PDV → API central → ERP administrativo**

O ERP administrativo configura e consulta o programa por meio da
infraestrutura central. O PDV executa as operações de identificação,
consulta e resgate, sempre utilizando a API central como autoridade.

Representação conceitual:

``` text
                 ┌──────────────────────────────┐
                 │       ERP Administrativo    │
                 │                              │
                 │ Configurações e campanhas    │
                 │ Consultas e relatórios      │
                 └──────────────┬───────────────┘
                                │
                                │ API central
                                ▼
┌──────────────────┐   ┌──────────────────────────────┐
│       PDV        │──▶│          API Central         │
│                  │   │                              │
│ Identifica       │   │ Regras de cashback           │
│ cliente          │   │ Carteiras e lançamentos      │
│ Consulta saldo   │   │ Concessão e resgate          │
│ Solicita resgate │   │ Estornos e expiração         │
│ Finaliza venda   │   │ Auditoria e idempotência     │
└──────────────────┘   └──────────────┬───────────────┘
                                      │
                                      ▼
                         ┌────────────────────────┐
                         │ Banco de dados central│
                         │                        │
                         │ Programas e regras      │
                         │ Carteiras               │
                         │ Lançamentos             │
                         │ Vendas e referências    │
                         └────────────────────────┘
```

O diagrama é conceitual. O Cursor deverá mapear os projetos e fluxos
reais e adequar a representação à arquitetura encontrada.

## 6.2 Responsabilidades do PDV

-   Identificar o cliente na venda.
-   Consultar programa e saldo.
-   Apresentar saldo disponível e, se possível, saldo pendente e
    créditos próximos do vencimento.
-   Solicitar simulação/validação de resgate.
-   Informar o valor de cashback utilizado na composição da venda.
-   Enviar a venda confirmada à API central pelo fluxo já existente.
-   Exibir o cashback concedido após confirmação central, quando
    disponível.
-   Tratar indisponibilidade da API sem inventar ou confirmar saldo
    localmente.
-   Preservar identificadores de operação necessários à idempotência e à
    reconciliação.

O PDV não deverá manter uma carteira independente e concorrente com a
carteira central. Eventuais dados locais serão apenas cache/consulta
informativa, com indicação de atualização e sem autoridade para
autorizar resgates.

## 6.3 Responsabilidades da API central

-   Ser a autoridade das regras e dos saldos.
-   Validar empresa, loja, cliente, venda e permissões.
-   Calcular concessões.
-   Criar e atualizar carteiras.
-   Registrar lançamentos.
-   Validar e efetivar resgates.
-   Controlar expiração.
-   Processar estornos e devoluções.
-   Garantir idempotência e concorrência.
-   Expor dados e operações necessários ao PDV e ao ERP administrativo.
-   Disponibilizar dados para relatórios.
-   Registrar auditoria e erros de processamento.

## 6.4 Responsabilidades do ERP administrativo

-   Habilitar/desabilitar o programa.
-   Configurar regras e campanhas.
-   Definir escopo da empresa/loja.
-   Consultar carteiras e extratos.
-   Consultar créditos pendentes, disponíveis, resgatados e expirados.
-   Consultar vendas que geraram cashback.
-   Consultar resgates e estornos.
-   Realizar ajustes manuais autorizados.
-   Exibir indicadores e relatórios gerenciais.
-   Controlar permissões de acesso.

## 6.5 Integrações externas

Nenhuma integração externa é obrigatória no Estágio 1.

A arquitetura deverá evitar acoplamento direto do domínio de cashback a
um fornecedor. Caso futuramente seja necessário integrar uma plataforma
externa, considerar uma abstração de provedor/adaptador, sem implementar
agora uma camada genérica excessiva.

Notificações via WhatsApp, SMS, e-mail ou push podem ser adicionadas
posteriormente. O núcleo do cashback não deve depender do envio de
notificações.

------------------------------------------------------------------------

# 7. Modelo de dados conceitual

Os nomes abaixo são sugestões conceituais, não nomes obrigatórios. O
Cursor deverá verificar as entidades e convenções existentes e propor o
modelo físico adequado.

## 7.1 Programa de cashback

Entidade conceitual: `CashbackProgram`

Possíveis atributos:

-   Identificador.
-   Empresa.
-   Escopo (empresa ou loja).
-   Status habilitado/desabilitado.
-   Nome/descrição.
-   Data de criação e atualização.
-   Usuário responsável pela configuração.
-   Política de resgate após desativação.

## 7.2 Regras/campanhas

Entidade conceitual: `CashbackRule` ou `CashbackCampaign`

Possíveis atributos:

-   Identificador.
-   Programa relacionado.
-   Nome.
-   Percentual ou valor fixo de concessão, conforme decisão de escopo.
-   Valor mínimo de compra.
-   Valor máximo de cashback por venda.
-   Prazo de validade.
-   Prazo de liberação.
-   Percentual máximo de resgate por venda.
-   Valor mínimo de compra para resgate.
-   Data inicial e final de vigência.
-   Prioridade, caso seja permitido mais de uma regra elegível.
-   Status.
-   Critérios de elegibilidade.

O plano deverá esclarecer como resolver sobreposição de regras. Para a
primeira versão, pode ser preferível limitar a uma regra aplicável por
venda ou estabelecer prioridade determinística.

## 7.3 Carteira --- `CashbackWallet`

Entidade central da funcionalidade.

Possíveis atributos:

-   Identificador.
-   Cliente.
-   Programa.
-   Empresa e/ou loja, conforme escopo definido.
-   Saldo pendente.
-   Saldo disponível.
-   Saldo reservado, se necessário ao fluxo de resgate.
-   Data de criação e atualização.
-   Status da carteira.

**Importante:** os saldos consolidados são dados derivados dos
lançamentos. O desenho deverá garantir que qualquer valor materializado
na carteira permaneça consistente com o ledger. Deve haver mecanismo de
reconciliação e não se deve permitir alteração arbitrária do saldo.

## 7.4 Lançamentos --- `CashbackTransaction`

Registro auditável de cada movimentação.

Possíveis atributos:

-   Identificador.
-   Carteira.
-   Tipo: crédito, resgate, estorno de crédito, estorno de resgate,
    expiração ou ajuste.
-   Valor.
-   Status: pendente, disponível, reservado, concluído, cancelado ou
    equivalente, conforme o fluxo definido.
-   Referência à venda.
-   Referência ao item da venda, quando necessário para devolução
    parcial.
-   Referência ao lançamento original, para estornos.
-   Regra/campanha que originou o crédito.
-   Data de criação.
-   Data de liberação.
-   Data de vencimento.
-   Usuário/origem responsável.
-   Identificador de operação/idempotência.
-   Motivo/observação.

Os tipos e estados finais deverão ser normalizados pelo Cursor para
evitar combinações inválidas.

## 7.5 Resgates --- `CashbackRedemption` (se necessário)

O Cursor deverá avaliar se o resgate deve ser representado diretamente
como lançamento no ledger ou se precisa de entidade própria para
controlar reserva, confirmação, expiração de reserva e vínculo com a
venda.

Não criar tabela separada apenas por preferência. A decisão deve
considerar o ciclo de vida transacional do resgate.

## 7.6 Auditoria

As operações administrativas e as movimentações críticas deverão
permitir identificar:

-   Quem realizou a ação.
-   Quando ocorreu.
-   Empresa/loja.
-   Origem (PDV, ERP administrativo, rotina automática).
-   Identificador da venda ou operação.
-   Motivo, quando aplicável.

Reutilizar o mecanismo de auditoria/log existente.

------------------------------------------------------------------------

# 8. Fluxos operacionais

## 8.1 Concessão de cashback após uma venda

1.  PDV identifica o cliente, se houver.
2.  PDV registra os itens e os pagamentos normalmente.
3.  A venda é concluída segundo o fluxo atual.
4.  A venda é enviada/sincronizada para a API central.
5.  A API verifica se há programa ativo e regra elegível.
6.  A API calcula a base elegível, descontando o valor pago com cashback
    e demais componentes não elegíveis.
7.  A API verifica se já existe concessão para aquela venda.
8.  Se ainda não existir, cria o lançamento de crédito e atualiza a
    carteira.
9.  A API retorna o resultado da concessão ou disponibiliza o resultado
    para consulta posterior.
10. PDV e ERP administrativo apresentam o resultado confirmado.

**Atenção à sincronização:** o Cursor deverá avaliar como associar o
processamento de cashback ao recebimento da venda, sem bloquear
indevidamente a operação do PDV e sem gerar créditos duplicados. Se o
processamento for assíncrono, deverá existir estado rastreável e
mecanismo de retentativa.

## 8.2 Consulta de saldo no PDV

1.  Operador identifica o cliente.
2.  PDV solicita à API central o saldo no escopo correto.
3.  API valida acesso e retorna os saldos e, preferencialmente, os
    créditos próximos do vencimento.
4.  PDV exibe o resultado com data/hora da consulta.
5.  O saldo exibido não autoriza por si só o resgate; a autorização
    definitiva ocorre na operação de resgate.

## 8.3 Resgate durante a venda

1.  Cliente é identificado.
2.  PDV consulta saldo.
3.  Operador informa o valor de cashback que o cliente deseja utilizar,
    ou o sistema sugere o máximo permitido.
4.  PDV envia à API central a solicitação com:
    -   cliente;
    -   empresa/loja;
    -   venda/operação;
    -   valor pretendido;
    -   identificador idempotente.
5.  API valida saldo disponível, validade, limites, valor mínimo, escopo
    e demais regras.
6.  API reserva ou efetiva o valor, conforme o protocolo transacional
    definido.
7.  API devolve autorização e valor efetivamente aprovado.
8.  PDV registra o valor na venda conforme o modelo financeiro atual.
9.  Após confirmação da venda, o resgate é confirmado definitivamente.
10. Se a venda não for concluída, a reserva deve ser liberada ou o
    resgate estornado.

O Cursor deverá propor um protocolo seguro para evitar que uma
autorização de resgate fique indefinidamente reservada quando o PDV
perder conexão ou não concluir a venda. Considerar prazo de expiração da
reserva e operação de confirmação/cancelamento.

## 8.4 Cancelamento integral

1.  O cancelamento é registrado pelo fluxo existente.
2.  API identifica créditos gerados pela venda.
3.  API cria lançamentos compensatórios vinculados aos créditos
    originais.
4.  Se a venda utilizou cashback, API devolve o valor resgatado conforme
    a política de restauração.
5.  Operação fica auditada e idempotente.

## 8.5 Devolução parcial

1.  Sistema registra os itens/valores devolvidos.
2.  API identifica a parcela do cashback concedido atribuível aos itens
    devolvidos.
3.  API calcula o estorno proporcional utilizando a regra original e a
    precisão/critério de arredondamento definidos.
4.  API registra o lançamento compensatório.
5.  Se o crédito original já tiver sido parcialmente consumido, aplica a
    política documentada para saldo insuficiente.
6.  Operação fica vinculada à devolução e à venda original.

## 8.6 Expiração de créditos

1.  Uma rotina identifica créditos disponíveis cujo vencimento foi
    atingido.
2.  A rotina registra o lançamento de expiração.
3.  A carteira é atualizada de forma consistente.
4.  Reexecuções não duplicam expirações.
5.  O histórico continua consultável.

------------------------------------------------------------------------

# 9. API --- contratos conceituais

Os caminhos abaixo são exemplos para orientar a análise. Não são uma
exigência de nomenclatura. O Cursor deverá seguir o padrão de rotas,
versionamento, autenticação e DTOs já existente.

Possíveis operações:

  -----------------------------------------------------------------------
  Operação                            Finalidade
  ----------------------------------- -----------------------------------
  Consultar programa                  Verificar se há programa ativo no
                                      escopo.

  Consultar saldo                     Obter carteira e saldo do cliente.

  Consultar extrato                   Listar lançamentos do cliente.

  Simular concessão                   Estimar benefício de uma venda, sem
                                      criar crédito.

  Processar venda                     Avaliar e registrar crédito após
                                      confirmação da venda.

  Solicitar resgate                   Reservar/autorizar utilização de
                                      cashback.

  Confirmar resgate                   Confirmar o resgate após conclusão
                                      da venda.

  Cancelar resgate                    Liberar reserva ou estornar
                                      operação não concluída.

  Estornar venda                      Reverter créditos e resgates
                                      associados.

  Processar devolução                 Reverter proporcionalmente o
                                      benefício.

  Administrar programa                Criar/editar regras e campanhas.

  Consultar relatórios                Disponibilizar indicadores e dados
                                      gerenciais.

  Ajustar carteira                    Lançar ajuste manual autorizado e
                                      justificado.
  -----------------------------------------------------------------------

Todos os endpoints que alteram estado devem aceitar ou gerar uma chave
de idempotência adequada. O servidor deverá reconhecer reenvios da mesma
operação e devolver o resultado anterior, em vez de executar novamente a
movimentação.

As operações críticas deverão validar autorização, escopo da
empresa/loja, consistência dos dados e concorrência.

------------------------------------------------------------------------

# 10. Consistência, concorrência e confiabilidade

Este módulo movimenta créditos que representam um compromisso
promocional do estabelecimento. Portanto, consistência é requisito
essencial.

O plano técnico deverá contemplar:

-   Transações de banco para operações que atualizam lançamentos e
    saldos.
-   Controle de concorrência para impedir resgates simultâneos acima do
    saldo.
-   Idempotência em concessões, resgates, confirmações, cancelamentos,
    expirações e estornos.
-   Índices e restrições únicas para impedir duplicidade por
    venda/operação.
-   Estratégia para timeout e repetição de chamadas.
-   Reconciliação entre carteira e soma dos lançamentos.
-   Logs estruturados para operações críticas.
-   Tratamento de falhas parciais entre a venda e o processamento do
    cashback.
-   Retentativas controladas para processamento assíncrono.
-   Rastreamento por identificador de correlação.

**Não confiar exclusivamente em validação no PDV.** Duas estações podem
consultar o mesmo saldo ao mesmo tempo. A API central deve efetuar a
validação e a atualização de forma atômica.

A indisponibilidade da API central não deve permitir resgate offline sem
uma estratégia formal de consistência. Para o Estágio 1, a recomendação
é não autorizar resgates sem validação central. O restante da venda
deverá seguir a política de contingência já existente no PDV, sem
inventar saldo ou confirmar benefício não autorizado.

------------------------------------------------------------------------

# 11. ERP administrativo --- telas e relatórios

O Cursor deverá identificar o padrão visual e de navegação existente e
propor as telas compatíveis.

## 11.1 Configuração do programa

Campos/recursos esperados:

-   Ativar/desativar programa.
-   Nome e descrição.
-   Escopo de empresa/loja.
-   Percentual de cashback.
-   Valor mínimo elegível.
-   Limite de concessão por venda.
-   Prazo de liberação.
-   Prazo de validade.
-   Percentual máximo de resgate.
-   Valor mínimo de compra para resgate.
-   Vigência da campanha.
-   Critérios de elegibilidade, se incluídos no primeiro incremento.

## 11.2 Consulta de carteira do cliente

Exibir:

-   Cliente.
-   Saldo disponível.
-   Saldo pendente.
-   Saldo reservado, se aplicável.
-   Créditos próximos do vencimento.
-   Histórico de créditos.
-   Histórico de resgates.
-   Estornos e expirações.
-   Saldo atual e período consultado.

## 11.3 Relatórios e indicadores

Disponibilizar, conforme os dados existentes:

-   Total de cashback concedido no período.
-   Total de cashback resgatado.
-   Total expirado.
-   Saldo total em aberto (disponível e pendente).
-   Quantidade de clientes participantes.
-   Quantidade de clientes que resgataram.
-   Vendas que geraram cashback.
-   Vendas que utilizaram cashback.
-   Percentual de resgate sobre o valor concedido.
-   Retorno de clientes após receber cashback, se houver dados
    suficientes para medir.
-   Resultados por empresa, loja, período e campanha.

Não apresentar "faturamento gerado pelo cashback" como causalidade
comprovada sem definir uma metodologia. Indicadores de retorno e
conversão deverão ter definição documentada.

## 11.4 Ajustes administrativos

Uma tela de ajuste manual poderá permitir crédito ou débito promocional,
somente para perfis autorizados, exigindo justificativa e mantendo
trilha de auditoria. O saldo nunca deverá ser editado diretamente.

------------------------------------------------------------------------

# 12. Segurança, privacidade e LGPD

-   Coletar e utilizar somente os dados necessários à identificação e
    operação do programa.
-   Não expor CPF completo em telas ou logs quando não for necessário.
-   Restringir consulta de carteira e extrato por empresa/loja e
    permissões.
-   Registrar consentimentos ou bases legais aplicáveis ao tratamento de
    dados para marketing, quando houver comunicação promocional.
-   Separar a participação no programa da autorização para receber
    publicidade, quando juridicamente necessário.
-   Proteger credenciais e tokens de integração.
-   Não registrar dados sensíveis de pagamento nos lançamentos de
    cashback.
-   Aplicar retenção e acesso aos dados conforme a política geral do
    sistema.
-   Avaliar com atenção as regras de exclusão/anonimização de clientes:
    preservar a integridade contábil/auditável dos lançamentos sem
    manter dados pessoais além do necessário.

Este documento não substitui análise jurídica, contábil ou tributária. O
tratamento fiscal do desconto e do crédito promocional deverá ser
validado com a assessoria responsável pelo estabelecimento,
especialmente quanto à emissão de documentos fiscais e à contabilização.

------------------------------------------------------------------------

# 13. Testes e critérios de aceitação

O plano do Cursor deverá prever testes unitários, de integração e de
fluxo completo, aproveitando a infraestrutura de testes existente.

Cenários mínimos:

1.  Cliente sem carteira recebe uma carteira ou estrutura equivalente ao
    primeiro crédito.
2.  Venda elegível gera o percentual correto.
3.  Venda abaixo do mínimo não gera cashback.
4.  Venda com desconto calcula o benefício sobre a base correta.
5.  Parcela paga com cashback não gera novo cashback.
6.  Venda sem cliente identificado não gera crédito individual.
7.  Reenvio da mesma venda não duplica o crédito.
8.  Consulta retorna saldo correto.
9.  Resgate parcial reduz o saldo corretamente.
10. Resgate acima do saldo é recusado.
11. Resgate acima do limite percentual é recusado ou limitado conforme a
    regra.
12. Dois PDVs tentando resgatar simultaneamente não consomem mais do que
    o saldo.
13. Resgate autorizado e venda não concluída libera a reserva ou estorna
    o lançamento.
14. Crédito pendente não pode ser resgatado.
15. Crédito vencido não pode ser resgatado.
16. Expiração é registrada uma única vez.
17. Cancelamento integral estorna o crédito gerado.
18. Devolução parcial estorna o valor proporcional correto.
19. Cancelamento de venda que utilizou cashback restaura o valor
    conforme a política definida.
20. Saldo insuficiente para estorno segue a política documentada.
21. Ajuste manual exige permissão e justificativa.
22. Usuário de uma loja não consulta carteira fora de seu escopo.
23. Desativar o programa impede novas concessões.
24. Alterar uma regra não altera retroativamente os créditos já
    concedidos.
25. Falha temporária de comunicação não causa duplicidade após
    retentativa.
26. Reconciliação identifica divergências entre carteira e lançamentos.

Critérios gerais:

-   Nenhum crédito ou resgate duplicado.
-   Nenhum resgate acima do saldo autorizado.
-   Toda movimentação rastreável até sua origem.
-   Histórico não pode ser apagado por operações normais.
-   Valores monetários devem respeitar precisão e arredondamento
    definidos.
-   A carteira deve permanecer consistente após concorrência, falhas e
    retentativas.

------------------------------------------------------------------------

# 14. Fora do escopo do Estágio 1

Não implementar neste estágio, salvo se o Cursor identificar que algo já
existe e pode ser reutilizado sem ampliar o escopo:

-   Cashback financiado por fabricantes ou fornecedores.
-   Cashback compartilhado entre estabelecimentos independentes.
-   Marketplace de cashback.
-   Integração com bancos, adquirentes, bandeiras ou aplicativos
    bancários.
-   Saque ou transferência de saldo via Pix.
-   Transferência de cashback entre clientes.
-   Carteira de dinheiro eletrônico.
-   Integração com plataformas terceirizadas de fidelidade.
-   Pontuação independente de cashback.
-   Programa de indicação.
-   Campanhas complexas de aniversário ou gamificação.
-   Aplicativo próprio do consumidor.
-   Envio obrigatório de mensagens por WhatsApp/SMS/e-mail.
-   Inteligência artificial para segmentação de campanhas.

A arquitetura pode permitir evolução futura, mas esses recursos não
devem atrasar a entrega do núcleo.

------------------------------------------------------------------------

# 15. Etapas sugeridas para o planejamento técnico

O Cursor deverá validar e reorganizar estas etapas conforme a solução
encontrada.

## Etapa 0 --- Descoberta e diagnóstico

-   Mapear projetos e dependências.
-   Mapear entidades de empresa, loja, cliente, produto, venda,
    pagamento e devolução.
-   Mapear sincronização PDV/API central.
-   Mapear aplicação administrativa.
-   Identificar padrões de persistência, API, autenticação e
    autorização.
-   Identificar como o sistema trata cancelamentos e devoluções.
-   Apontar lacunas e decisões pendentes.

## Etapa 1 --- Domínio e persistência

-   Definir modelo do programa e das regras.
-   Definir `CashbackWallet`.
-   Definir ledger de transações.
-   Definir vínculo com vendas e pagamentos.
-   Definir índices, chaves e restrições de unicidade.
-   Definir estratégia de saldo e reconciliação.
-   Definir política de escopo entre lojas.

## Etapa 2 --- Serviços e regras na API central

-   Implementar cálculo de concessão.
-   Implementar consulta de carteira.
-   Implementar resgate e protocolo de confirmação/cancelamento.
-   Implementar idempotência e concorrência.
-   Implementar expiração.
-   Implementar cancelamentos, devoluções e estornos.
-   Implementar auditoria.

## Etapa 3 --- Integração com o PDV

-   Identificação do cliente.
-   Consulta de saldo.
-   Exibição do benefício.
-   Solicitação e confirmação de resgate.
-   Integração com o fluxo de venda e pagamento atual.
-   Tratamento de falhas e sincronização.
-   Testes de operação com mais de um PDV.

## Etapa 4 --- ERP administrativo

-   Configuração do programa.
-   Cadastro/edição de regras.
-   Consulta de carteiras e extratos.
-   Ajustes manuais autorizados.
-   Relatórios e indicadores.
-   Permissões.

## Etapa 5 --- Testes, homologação e observabilidade

-   Testes unitários e de integração.
-   Testes de concorrência e idempotência.
-   Testes de cancelamento e devolução.
-   Testes de sincronização e retentativa.
-   Reconciliação de carteiras.
-   Logs, métricas e alertas.
-   Homologação ponta a ponta.

------------------------------------------------------------------------

# 16. Decisões que o Cursor deverá apresentar antes da implementação

O plano técnico deverá responder explicitamente:

1.  Qual aplicação/projeto será responsável por cada parte do módulo?
2.  Qual é o fluxo real de sincronização de vendas e em que momento o
    cashback será concedido?
3.  Como será garantido que uma venda gere apenas um crédito?
4.  Como será feito o resgate sem permitir consumo simultâneo do mesmo
    saldo?
5.  O resgate será reservado antes da conclusão da venda? Qual será o
    prazo e o mecanismo de liberação?
6.  Como será tratada uma venda cancelada depois que o cashback foi
    resgatado?
7.  Como será tratado o estorno de um crédito que já foi parcialmente ou
    totalmente utilizado?
8.  Como será calculada a devolução parcial?
9.  A carteira será compartilhada entre lojas da mesma empresa ou
    isolada por loja?
10. Como serão representados saldo pendente, disponível, reservado e
    expirado?
11. Como será executada a rotina de expiração?
12. Como serão conciliados os saldos materializados com o ledger?
13. Como a funcionalidade será integrada ao modelo atual de pagamentos e
    descontos?
14. Quais alterações serão necessárias no banco local do PDV, se houver?
15. Quais operações exigem conexão online obrigatória?
16. Como serão aplicadas permissões e isolamento por empresa/loja?
17. Quais testes automatizados serão criados?
18. Quais riscos e dependências podem afetar a implementação?

Se alguma decisão depender de regra comercial ainda não definida, o
Cursor deverá destacá-la como pendência, explicar as alternativas e
recomendar uma opção. Não deverá inventar uma decisão silenciosamente.

------------------------------------------------------------------------

# 17. Resultado esperado desta análise

Ao receber este documento, o Cursor deverá:

1.  Ler integralmente o documento.
2.  Inspecionar a solução atual, incluindo projetos relevantes e seus
    relacionamentos.
3.  Comparar os requisitos com o que já existe.
4.  Identificar componentes que podem ser reutilizados.
5.  Identificar conflitos ou incompatibilidades com a arquitetura atual.
6.  Produzir um plano de implementação específico para o repositório,
    indicando:
    -   projetos e arquivos envolvidos;
    -   entidades e relacionamentos;
    -   alterações de banco de dados;
    -   endpoints e DTOs;
    -   serviços e responsabilidades;
    -   fluxos de PDV e ERP administrativo;
    -   estratégia de sincronização;
    -   segurança e permissões;
    -   testes;
    -   ordem de execução;
    -   riscos e decisões pendentes.
7.  Aguardar aprovação do plano antes de modificar o código.

**Diretriz final:** este documento descreve o comportamento desejado e
as restrições de negócio. Ele não determina a estrutura interna
definitiva do código. A implementação deverá seguir a arquitetura real
encontrada no repositório, preservando funcionalidades existentes e
evitando refatorações não necessárias ao módulo de fidelização.
