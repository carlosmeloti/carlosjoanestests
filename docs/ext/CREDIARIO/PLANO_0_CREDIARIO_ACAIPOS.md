# PLANO 0 — Diagnóstico e Diretrizes para o Módulo de Crediário do AcaiPos

**Versão:** 2.0 — baseada na inspeção da solução enviada (`src.zip`)  
**Status:** Documento de planejamento; não representa implementação  
**Objetivo:** estabelecer uma base técnica e funcional confiável para projetar o crediário sem contrariar a arquitetura e os mecanismos já existentes no AcaiPos.

---

## 1. Objetivo e premissas

O crediário deve ser tratado como um **subsistema financeiro de crédito e contas a receber**, e não apenas como mais uma forma de pagamento. A solução deverá contemplar concessão e utilização de limite, geração de parcelas, recebimentos, inadimplência, cobrança, renegociação, auditoria e relatórios, com espaço para integrações futuras.

Este Plano 0 tem duas finalidades:

1. Registrar o que foi observado no código-fonte enviado.
2. Definir decisões e investigações necessárias antes de desenhar entidades, endpoints, telas ou scripts SQL do crediário.

As afirmações estão identificadas, quando necessário, como:

- **Fato observado:** comportamento ou estrutura localizada no código enviado.
- **Diretriz:** orientação proposta para o novo módulo.
- **Pendente de validação:** decisão que depende de regra comercial, fiscal, operacional ou de inspeção adicional.

Não se deve tratar uma diretriz como se já estivesse implementada.

---

## 2. Solução inspecionada

O ZIP contém os seguintes projetos relevantes:

| Projeto | Papel observado |
|---|---|
| `AcaiPos.Domain` | Entidades, enums, regras de domínio e conceitos compartilhados do negócio. |
| `AcaiPos.Application` | Serviços de aplicação, contratos, DTOs e contratos de sincronização. |
| `AcaiPos.Infrastructure` | Persistência SQLite local, configuração do EF Core, inicialização e sincronizadores. |
| `AcaiPos.Desktop` | Aplicação WPF do PDV, ViewModels, telas, impressão, caixa e ciclo de sincronização. |
| `AcaiPos.Api` | API central remota, autenticação, cadastro/gestão, recepção de lotes, persistência central e integrações. |
| `AcaiPos.Management` | Aplicação gerencial .NET MAUI para Windows; atualmente com login e gestão de usuários implementados. |
| `AcaiPos.Hub` | API local independente voltada ao Hub de pedidos e fluxo de orçamento/pré-venda. |
| `AcaiPos.PreVenda` | Aplicação de pré-venda/orçamento. |
| `AcaiPos.Contador` | Aplicação voltada ao contador, com acesso a dados e relatórios fiscais. |

Também há projetos auxiliares, como `NfeCliente` e `Softaway.Api`, que não constituem o núcleo do crediário.

### 2.1 Limites da inspeção

A análise foi feita sobre os arquivos presentes no ZIP. O conteúdo enviado não inclui necessariamente todos os artefatos usados em produção, configurações externas, banco real, dados reais ou histórico completo de implantação.

O projeto `AcaiPos.Management` está em estágio inicial: o código inspecionado mostra autenticação e gestão de usuários, não um módulo gerencial financeiro já existente. Portanto, as telas e serviços do crediário ainda precisarão ser projetados.

Não foi localizado um módulo de crediário implementado nos projetos inspecionados.

---

## 3. Arquitetura real observada

### 3.1 Diagrama de referência

```text
                         INTERNET / HTTPS
                                |
             +------------------+------------------+
             |                                     |
             v                                     v
     +------------------+                 +----------------------+
     | AcaiPos.Desktop  |                 | AcaiPos.Management   |
     | PDV WPF          |                 | .NET MAUI Windows    |
     | SQLite local     |                 | Cliente HTTP remoto  |
     +------------------+                 +----------------------+
             |                                     |
             | HTTPS / API central                 | HTTPS / API central
             |                                     |
             +------------------+------------------+
                                |
                                v
                    +-------------------------+
                    | AcaiPos.Api              |
                    | API Central Remota      |
                    | Regras e serviços       |
                    +-------------------------+
                                |
                                v
                    +-------------------------+
                    | MySQL / CentralDbContext|
                    | Persistência central    |
                    +-------------------------+


     AMBIENTE LOCAL INDEPENDENTE — HUB / PRÉ-VENDA

     +------------------+       +------------------+
     | AcaiPos.Hub      |<----->| AcaiPos.PreVenda |
     | API local        |       | Aplicação        |
     +------------------+       +------------------+
              |
              | Fluxos próprios de integração/descida
              | implementados no Hub
              v
       API Central / serviços remotos
```

**Regra arquitetural obrigatória:** o PDV (`AcaiPos.Desktop`) comunica-se diretamente com a API Central Remota (`AcaiPos.Api`). O PDV **não se comunica com `AcaiPos.Hub`**. O Hub é um componente independente para seus próprios fluxos de pedidos e pré-venda. Não deve ser introduzida ligação entre PDV e Hub no desenho do crediário.

`AcaiPos.Management` também é cliente direto da API Central Remota. Nem o PDV nem o Management devem acessar diretamente o MySQL remoto.

### 3.2 PDV e persistência local

**Fatos observados:**

- O PDV é uma aplicação WPF.
- O banco local é SQLite, localizado no diretório de dados locais da aplicação.
- `AcaiPos.Infrastructure` registra `PosDbContext` com SQLite.
- A inicialização chama `EnsureCreatedAsync()` e depois executa rotinas SQL/C# incrementais para atualizar estruturas existentes.
- O PDV possui entidades locais para vendas, itens, pagamentos, caixa, movimentações de caixa, estoque, clientes, usuários, pedidos e operações de sincronização.
- O ciclo `CicloSincronizacao` executa o sincronizador e a publicação de pedidos em intervalos de aproximadamente 30 segundos.
- O transporte HTTP do PDV obtém token de terminal e envia lotes para a API Central.

**Consequência para o crediário:** não se deve presumir que uma venda a prazo possa ser simplesmente gravada localmente e sincronizada depois sem risco. O limite de crédito pode ser compartilhado por várias lojas e terminais. Essa decisão exige tratamento próprio de autorização e concorrência.

### 3.3 API Central Remota

**Fatos observados:**

- A API central usa `CentralDbContext`.
- O contexto central contém entidades como `Empresa`, `Store`, `Sale`, `SaleItem`, `Payment`, `CashRegister`, `CashMovement`, `Cliente`, `FormaPagamento`, `User`, `VinculoLoja`, além de catálogo, estoque, pedidos de canal e estruturas do WhatsApp.
- A API possui autenticação de terminal por token e endpoints de recepção de lotes.
- O `LoteService` valida o lote e faz upsert de vendas, caixa, movimentações, estoque e documentos fiscais.
- A API central usa `EnsureCreated()` na inicialização e possui classes de schema/rotinas para estrutura e ajustes incrementais.

**Consequência:** a API central é o ponto adequado para aplicar as regras autoritativas do crediário, principalmente as que afetam limite, exposição consolidada, autorização e recebimento.

### 3.4 Management

**Fatos observados:**

- `AcaiPos.Management` é .NET MAUI com alvo Windows.
- A aplicação possui `ApiGestao`, `SessaoAtual`, navegação, login e ViewModels/telas de usuários.
- O login chama `POST /api/sessoes`.
- As chamadas autenticadas usam Bearer Token.
- A sessão atualmente armazena endereço da API, token, nome, usuário, `LojaId` e permissões.
- A funcionalidade de usuários utiliza a permissão `usuarios.gerir`.
- Não foram encontrados módulos de clientes financeiros, limites, contas a receber, cobrança ou relatórios de crédito.

**Diretriz:** manter o Management como cliente desktop da API Central. Não criar uma aplicação web adicional como pré-requisito do crediário.

**Pendente:** a sessão atual expõe um único `LojaId`. A experiência de administração consolidada no nível Empresa e a seleção entre lojas deverão ser avaliadas em conjunto com o modelo de autorização já existente. Não presumir que o Management já tenha seleção multiempresa/multiloja implementada.

### 3.5 Hub e pré-venda

**Fatos observados:**

- `AcaiPos.Hub` tem seu próprio `HubDbContext`, controlador e serviços para pedidos, orçamento, endereços e descida de dados.
- `AcaiPos.PreVenda` é um projeto separado.
- O Hub não é o backend local do PDV e não participa do ciclo de sincronização de vendas do PDV.

**Diretriz:** o crediário não deve depender do Hub. Se no futuro um pedido originado de um canal externo precisar ser faturado no crediário, isso deverá ser uma integração explícita, com contrato e autorização próprios, sem alterar a separação arquitetural atual.

---

## 4. Modelo organizacional e escopo de dados

### 4.1 Empresa e lojas

**Fatos observados:**

- O domínio contém `Empresa` e `Store`.
- O modelo central configura uma propriedade sombra `EmpresaId` em `Store`.
- O schema central cria/garante a associação da loja à empresa.
- O banco local também possui contexto de empresa e rotinas de migração/ajuste relacionadas à empresa.
- Há dados que pertencem ao nível Empresa e outros ao nível Loja. Por exemplo, catálogo e formas de pagamento são modelados com escopo de empresa, enquanto preços e saldos são separados por loja.

**Diretriz para o crediário:**

A estrutura conceitual deve respeitar:

```text
Empresa
  ├── Loja A
  ├── Loja B
  └── Loja C
```

O crediário deve permitir que a política de crédito seja configurada em nível Empresa, Loja ou combinação dos dois, conforme decisão comercial. O sistema deve suportar, no mínimo, dois modos:

1. **Limite compartilhado pela Empresa:** compras feitas em qualquer loja consomem o mesmo limite consolidado do cliente.
2. **Limite individual por Loja:** cada loja possui exposição e limite próprios.

A política escolhida deve ser explícita e persistida; não pode ser inferida informalmente a partir da loja da venda.

**Ponto crítico:** o limite compartilhado não pode ser controlado apenas no SQLite de cada PDV. Dois terminais ou lojas poderiam aprovar vendas simultâneas e ultrapassar o teto. A API Central precisa ser a autoridade para reservar/consumir limite.

### 4.2 Cliente atual

**Fatos observados:**

- A entidade `Cliente` existe no domínio.
- Possui nome, documento, telefones e foto.
- Há entidade de endereço do cliente.
- O cadastro é sincronizado entre PDV e API central por serviços próprios.
- A validação atual de documento normaliza para 11 ou 14 dígitos, mas isso não equivale, por si só, a uma análise de crédito ou validação completa de situação cadastral.
- A entidade `Cliente` atual não contém, no código inspecionado, atributos financeiros de crediário como limite, score interno, risco, bloqueio financeiro ou situação de inadimplência.

**Diretriz:** não transformar o cadastro básico de pessoa em um agregado financeiro excessivamente amplo. O crediário deverá introduzir um perfil/relacionamento financeiro próprio associado ao cliente, preservando o cadastro geral utilizado pelo restante do PDV.

---

## 5. Venda, pagamento e caixa existentes

### 5.1 Venda atual

**Fatos observados na entidade `Sale`:**

- A venda possui `CashRegisterId`, `TerminalId`, `StoreId`, `OperatorId`, data, subtotal, desconto, acréscimo, total e status.
- Pode estar associada a `ClienteId` e `ClienteNome`, além de vendedor.
- Possui coleção de itens e coleção de pagamentos.
- O domínio diferencia venda aberta, concluída e cancelada.
- O contrato de lote transporta vendas concluídas ou canceladas; o serviço central rejeita vendas de outros status.
- A sincronização da venda carrega seus itens e pagamentos.

**Consequência:** o vínculo com o cliente já existe na venda, o que é um ponto de integração útil. Entretanto, a estrutura atual de venda/pagamento não representa por si só o ciclo de vida de parcelas a receber.

### 5.2 Forma de pagamento

**Fatos observados na entidade `FormaPagamento`:**

- Existem identificadores fixos para Pix, Débito, Crédito e Dinheiro.
- A forma de pagamento possui descrição, `CalculaTroco`, `IsParcela`, cor, ordem, habilitação e código fiscal `CodigoTpag`.
- `IsParcela` é uma propriedade já existente e utilizada no cadastro de formas de pagamento.

**Regra de compatibilidade obrigatória:**

- A forma chamada **Crédito** atualmente representa cartão de crédito.
- `IsParcela` representa o parcelamento associado à forma de pagamento/cartão no funcionamento atual.
- Não alterar a semântica de `Crédito` nem reutilizar `IsParcela` para significar crediário.
- Crediário é um produto/processo financeiro novo, com parcelas de contas a receber, vencimentos, saldo, liquidação e cobrança.
- A eventual apresentação visual de parcelas no fluxo de venda pode ser aproveitada, mas os conceitos e dados de parcelamento de cartão e de crediário devem permanecer separados.

**Diretriz:** avaliar a criação de uma nova modalidade/identificação de pagamento para o crediário sem quebrar o cadastro e os dados fiscais das formas atuais. A modelagem exata depende de como o pagamento é utilizado no fechamento da venda e na geração dos documentos fiscais.

### 5.3 Pagamento atual

**Fatos observados na entidade `Payment`:**

- Cada pagamento pertence a uma venda e referencia uma forma de pagamento.
- Armazena descrição, valor, valor recebido, troco, referência externa, status e data.
- Possui estados pendente, confirmado e cancelado.
- Não possui, no modelo inspecionado, plano de parcelas, vencimento, saldo devedor, baixa parcial ou vínculo com recebimentos futuros.

**Consequência:** não se deve tentar representar cada parcela futura como um `Payment` comum sem uma análise de impacto. `Payment` é atualmente um registro de pagamento associado à venda, não um título de contas a receber com ciclo financeiro próprio.

### 5.4 Caixa

**Fatos observados:**

- `CashRegister` pertence a terminal, loja e operador.
- Possui abertura, fechamento, valores e status.
- `CashMovement` registra movimentações de entrada/saída associadas ao caixa.
- O fechamento calcula o valor esperado a partir da abertura, vendas em dinheiro, suprimentos e retiradas.
- Os lotes sincronizam caixas e movimentações para a API central.

**Diretriz:** recebimentos de parcelas devem integrar o fluxo de caixa quando efetivamente recebidos, e não quando a venda a prazo for realizada. O recebimento deverá identificar loja, terminal/caixa, operador, data, meio de recebimento e título/parcela liquidada.

**Pendente:** verificar e especificar como o cálculo atual de fechamento discrimina os meios de pagamento e como serão incluídos recebimentos de crediário sem contar o valor da venda duas vezes. O código de fechamento e seus relatórios devem ser revisados durante a etapa de desenho detalhado.

---

## 6. Sincronização existente e impacto no crediário

### 6.1 Fluxo atual do PDV

**Fatos observados:**

- O PDV mantém operações pendentes em `SyncOperations`.
- `SincronizadorFila` seleciona operações pendentes e monta contratos de lote.
- O envio utiliza token de terminal e `POST /api/lotes`.
- O transporte HTTP tem timeout e trata falhas de rede como transitórias.
- A API central valida o lote e faz upsert dos agregados recebidos.
- O sincronizador executa rotinas de catálogo, pessoas e usuários, além do envio dos agregados operacionais.
- O ciclo de sincronização é executado em background, com intervalo aproximado de 30 segundos.
- O conjunto atual de agregados operacionais sincronizados inclui vendas, caixas, movimentações de caixa, estoque e documentos fiscais.

### 6.2 O que não se deve presumir

O mecanismo atual de sincronização de vendas não equivale a um protocolo de autorização financeira em tempo real. A aceitação de um lote depois da venda não garante que o limite compartilhado estava disponível no instante da venda.

Também não se deve presumir que o `SyncOperations` atual tenha semântica de reserva de crédito, idempotência financeira completa, prevenção de concorrência entre lojas ou compensação de uma autorização recusada.

### 6.3 Diretriz inicial de conectividade

Para a primeira versão do crediário:

- Consultar disponibilidade de crédito na API Central antes de concluir uma venda a prazo.
- Solicitar autorização/reserva central para a operação.
- Não permitir que uma nova venda a prazo seja aprovada offline quando depender de limite compartilhado, salvo se uma política formal de reserva offline por loja vier a ser projetada e implementada.
- Tratar indisponibilidade da API como ausência de autorização, não como aprovação implícita.
- Garantir idempotência por identificador único da operação, para que repetição de requisição não gere duas reservas ou dois títulos.

Esta é uma diretriz de segurança financeira, não uma descrição do comportamento atual do PDV.

### 6.4 Reserva e concorrência

A API Central deverá realizar a verificação e a reserva/consumo do limite de forma atômica. Duas lojas que tentem utilizar simultaneamente o mesmo limite compartilhado não podem aprovar valores acima do limite.

O desenho técnico deverá escolher e documentar um mecanismo de concorrência compatível com o banco central, por exemplo transação com bloqueio/atualização condicional e controle de versão. A escolha concreta deverá ser validada contra o provider e a versão do MySQL utilizados no ambiente real.

---

## 7. Escopo funcional proposto

O crediário deve ser organizado em capacidades independentes, ainda que integradas.

### 7.1 Perfil financeiro do cliente

- Situação do cliente no crediário: não habilitado, em análise, ativo, bloqueado, suspenso ou encerrado.
- Dados complementares necessários à política de crédito.
- Limite aprovado e vigência.
- Limite utilizado, reservado e disponível.
- Histórico de alterações e decisões.
- Justificativa de concessão, alteração, bloqueio ou desbloqueio.
- Anotações internas com controle de acesso.
- Documentos e evidências, caso a política operacional exija.

Não duplicar nome, documento e telefones do cadastro principal sem necessidade. O perfil financeiro deve referenciar o cliente e guardar apenas dados específicos do crédito.

### 7.2 Política de crédito

- Escopo Empresa/Loja.
- Limite padrão e limites excepcionais.
- Critérios de aprovação automática.
- Necessidade de aprovação manual.
- Regras de entrada mínima, quantidade máxima de parcelas e prazo máximo.
- Regras de bloqueio por atraso ou exposição.
- Regras de tolerância e exceções.
- Alçadas de aprovação por papel/permissão.
- Vigência e histórico de versões da política.

A primeira versão deve privilegiar regras configuráveis e auditáveis, sem tentar construir imediatamente um motor genérico complexo.

### 7.3 Venda no crediário

- Identificação obrigatória do cliente.
- Consulta de situação e limite.
- Simulação de entrada, quantidade de parcelas e vencimentos.
- Apresentação do valor total financiado e do cronograma.
- Autorização central da operação.
- Geração de títulos/parcelas a receber.
- Registro da referência à venda original.
- Tratamento de cancelamento/devolução conforme regras financeiras e fiscais.

A venda e a criação dos títulos precisam ser consistentes: não pode existir venda concluída sem o resultado financeiro correspondente, nem títulos duplicados por repetição de sincronização.

### 7.4 Contas a receber

- Títulos originados de venda.
- Parcelas com número, valor original, vencimento e saldo.
- Estados como aberta, parcialmente paga, paga, vencida, renegociada, cancelada ou baixada, conforme modelo final.
- Recebimentos integrais e parciais.
- Um recebimento aplicado a uma ou mais parcelas, se permitido.
- Estornos e cancelamentos com trilha de auditoria.
- Consulta por cliente, loja, empresa, período e situação.

A lista acima é conceitual. Os estados finais e as transições devem ser definidos formalmente antes da implementação.

### 7.5 Recebimentos

- Recebimento em dinheiro, Pix, cartão ou outros meios já suportados pelo sistema, respeitando as regras de cada meio.
- Aplicação a parcelas específicas.
- Possibilidade de recebimento parcial, se a política permitir.
- Registro de operador, caixa, terminal, loja, data/hora e meio.
- Comprovante de recebimento.
- Estorno controlado.
- Integração com fechamento e relatórios de caixa.

Não confundir recebimento de parcela com pagamento original da venda. São eventos financeiros distintos.

### 7.6 Cobrança e inadimplência

- Consulta de títulos vencidos e a vencer.
- Faixas de atraso (aging).
- Histórico de contatos e tentativas de cobrança.
- Registro de promessas de pagamento.
- Alertas e régua de cobrança.
- Bloqueio/desbloqueio conforme política.
- Relatórios de inadimplência por cliente, loja e empresa.

### 7.7 Renegociação

- Seleção de títulos em aberto/vencidos.
- Simulação de acordo.
- Reorganização de vencimentos e valores, conforme regras aprovadas.
- Registro do acordo original e dos títulos substitutos/derivados.
- Histórico imutável da renegociação.
- Regras para impedir duplicidade de saldo ou perda de rastreabilidade.

A renegociação não deve simplesmente editar e apagar o histórico dos títulos anteriores.

### 7.8 Relatórios e indicadores

- Limite concedido, utilizado, reservado e disponível.
- Exposição por cliente, loja e empresa.
- Contas a receber por vencimento.
- Inadimplência por faixa de atraso.
- Recebimentos por período e meio.
- Promessas de pagamento.
- Acordos e renegociações.
- Evolução da carteira e concentração de risco.

### 7.9 Integrações futuras

Deixar pontos de extensão para:

- Pix com cobrança e conciliação.
- Boletos e registro/baixa.
- Serasa, SPC ou outros bureaus, mediante contratação e avaliação jurídica.
- Serviços externos de análise de risco.
- WhatsApp, e-mail e outros canais de comunicação.
- Serviços de assinatura ou aceite eletrônico, caso necessário.

Essas integrações não devem ser pré-requisitos para a primeira entrega.

---

## 8. Distribuição de responsabilidades por aplicação

### 8.1 PDV — `AcaiPos.Desktop`

O PDV deve conter apenas a experiência operacional necessária para:

- Selecionar/identificar o cliente.
- Consultar situação resumida do crediário.
- Consultar limite disponível.
- Simular condições permitidas.
- Solicitar autorização da venda a prazo à API Central.
- Concluir a venda conforme resposta da API.
- Exibir parcelas geradas e vencimentos.
- Receber parcelas, quando essa operação fizer parte do fluxo de caixa do PDV.
- Imprimir/exibir comprovantes.
- Consultar mensagens de bloqueio ou necessidade de aprovação.

O PDV não deve conter a administração completa de políticas, análise de risco ou carteira.

### 8.2 Management — `AcaiPos.Management`

O Management deverá concentrar as funções administrativas:

- Cadastro e manutenção do perfil financeiro.
- Concessão, alteração e revisão de limites.
- Políticas por Empresa e Loja.
- Fila de análises e aprovações.
- Contas a receber e consulta de parcelas.
- Baixas, estornos e conferência.
- Cobrança e histórico de contatos.
- Renegociação.
- Relatórios e indicadores.
- Administração de integrações.
- Auditoria e permissões.

A aplicação permanece .NET MAUI para Windows e consome a API Central via HTTPS. Não acessar o banco central diretamente.

### 8.3 API Central — `AcaiPos.Api`

Responsabilidades propostas:

- Autenticar e autorizar operações.
- Validar vínculo do usuário/terminal com Empresa e Loja.
- Manter perfil financeiro, limites e políticas.
- Calcular exposição consolidada.
- Autorizar e reservar crédito com controle concorrente.
- Gerar títulos e parcelas.
- Registrar recebimentos e estornos.
- Aplicar regras de inadimplência e renegociação.
- Garantir idempotência e integridade transacional.
- Registrar auditoria.
- Disponibilizar consultas e relatórios.
- Orquestrar integrações externas.

A API Central é a fonte de verdade para o saldo financeiro e o limite disponível.

### 8.4 API Local Hub — `AcaiPos.Hub`

Fora do escopo do fluxo normal de crediário entre PDV e API Central. Não deve ser usada como intermediária do PDV.

Se houver necessidade futura de permitir que um pedido de canal seja faturado no crediário, a integração será especificada separadamente e deverá passar pelas regras da API Central.

---

## 9. Modelo conceitual inicial — ainda não é modelo físico

Os conceitos abaixo são candidatos para o desenho detalhado. Não representam nomes finais de classes ou tabelas.

| Conceito | Responsabilidade |
|---|---|
| Perfil financeiro do cliente | Relacionar o cliente ao crediário e guardar sua situação financeira. |
| Política de crédito | Definir parâmetros e regras de concessão/uso por Empresa/Loja. |
| Limite de crédito | Registrar limite concedido, vigência e escopo. |
| Movimento de limite | Registrar reservas, liberações, consumos e ajustes. |
| Solicitação de crédito | Representar uma operação submetida à análise/aprovação. |
| Autorização de crédito | Registrar decisão, valor autorizado, contexto e identificador idempotente. |
| Operação de crediário | Vincular a venda à obrigação financeira criada. |
| Título/conta a receber | Representar a obrigação financeira do cliente. |
| Parcela | Representar valor, vencimento, saldo e situação de cada vencimento. |
| Recebimento | Registrar entrada financeira efetiva. |
| Alocação de recebimento | Relacionar um recebimento a uma ou mais parcelas. |
| Estorno | Registrar reversão controlada de recebimento/baixa. |
| Acordo/renegociação | Registrar a negociação e a relação com títulos anteriores e novos. |
| Evento de cobrança | Registrar contato, canal, resultado e promessa de pagamento. |
| Auditoria financeira | Registrar quem fez o quê, quando, de onde e por qual motivo. |

### 9.1 Princípios de modelagem

- Valores monetários com precisão decimal adequada.
- Identificadores estáveis e compatíveis com os IDs já usados pelo AcaiPos.
- Datas de vencimento separadas de datas de criação/registro.
- Registro de data/hora em UTC quando representar instante; vencimento tratado conforme regra de calendário e fuso da operação.
- Histórico financeiro preservado; evitar exclusões físicas de eventos financeiros.
- Separar saldo calculado de eventos que o compõem, quando isso for necessário para auditoria e desempenho.
- Referenciar Empresa, Loja, Cliente, Venda, Terminal e Operador conforme o escopo de cada evento.
- Garantir unicidade de operações externas e idempotência.
- Definir regras claras para cancelamento de venda, devolução, estorno e renegociação.

---

## 10. Persistência e atualização de banco

**Fatos observados:**

- O SQLite local é inicializado com `EnsureCreatedAsync()` e rotinas incrementais no projeto `AcaiPos.Infrastructure`.
- A API central também usa `EnsureCreated()` e possui classes de schema/rotinas de criação e atualização.
- O código inspecionado não apresenta um fluxo de migrations EF Core como mecanismo padrão de evolução de banco.

**Diretriz obrigatória:**

- Não introduzir migrations EF Core como estratégia do crediário.
- Seguir o padrão já adotado: `EnsureCreated` quando aplicável e scripts/rotinas SQL incrementais, idempotentes e versionados.
- Planejar separadamente as alterações do banco central e do SQLite local.
- Não criar tabelas financeiras locais sem justificar a necessidade operacional e o comportamento offline.
- Scripts devem verificar a existência de tabelas, colunas e índices antes de criar/alterar.
- Toda atualização deverá ser testada em banco novo e em banco existente com dados.

A definição de quais dados financeiros precisam ser replicados no SQLite será tomada somente após o desenho do fluxo de venda e recebimento.

---

## 11. Segurança, autorização e auditoria

O crediário envolve dados financeiros e decisões que afetam diretamente a exposição da empresa.

Requisitos propostos:

- Permissões específicas para consultar, conceder, alterar, bloquear, aprovar, receber, estornar, renegociar e administrar políticas.
- Separação entre operador de PDV, gerente e administrador financeiro.
- Validação de escopo Empresa/Loja no servidor, não apenas na interface.
- Não confiar em `LojaId`, valor, limite ou status enviados pelo cliente sem validação.
- Auditoria de alterações de limite, aprovação, bloqueio, baixa, estorno e renegociação.
- Registrar justificativa para ações sensíveis.
- Proteger dados pessoais e limitar acesso ao mínimo necessário.
- Nunca gravar tokens, senhas, segredos ou dados sensíveis em logs.
- Aplicar controle de acesso também às consultas e exportações.

As permissões existentes devem ser estudadas e estendidas de forma compatível com o padrão atual, sem presumir que as permissões necessárias já existam.

---

## 12. Regras de negócio que precisam ser decididas

Antes do desenvolvimento, o responsável pelo produto deverá definir:

1. O crediário será habilitado por Empresa, Loja ou ambas?
2. O limite será compartilhado entre lojas por padrão?
3. O limite será concedido por cliente, por grupo familiar ou por outra unidade?
4. Uma venda poderá combinar entrada, crediário e outros meios de pagamento?
5. Haverá entrada mínima?
6. Qual será a quantidade máxima de parcelas?
7. Quais serão os intervalos e regras de vencimento?
8. Como serão tratados fins de semana e feriados?
9. Haverá juros, multa, desconto por antecipação ou encargos? Quais regras e limites?
10. A aprovação será automática, manual ou híbrida?
11. Quais papéis poderão conceder ou aumentar limites?
12. Haverá bloqueio automático por atraso? Após quantos dias?
13. Será permitido receber parcialmente?
14. Será permitido um recebimento liquidar várias parcelas?
15. Como tratar pagamento excedente, crédito em conta ou troco?
16. Como tratar cancelamento de venda depois da geração das parcelas?
17. Como tratar devolução parcial de itens?
18. Como tratar estorno de recebimento?
19. Como renegociar títulos vencidos e não vencidos?
20. O PDV poderá receber parcelas sem conexão com a API?
21. Quais comprovantes e documentos serão necessários?
22. Quais integrações externas entram na primeira versão?

Essas decisões não devem ser preenchidas por suposição técnica.

---

## 13. Riscos técnicos principais

| Risco | Consequência | Tratamento necessário |
|---|---|---|
| Limite compartilhado consumido em duas lojas ao mesmo tempo | Exposição acima do limite | Autorização/reserva atômica na API Central. |
| Aprovação offline sem reserva central | Venda sem garantia de limite | Exigir autorização online inicialmente. |
| Reenvio de requisição por timeout | Duplicidade de reserva, venda ou título | Chave idempotente persistida e validada no servidor. |
| Venda concluída sem títulos ou títulos sem venda | Divergência financeira | Transação central e fluxo de confirmação bem definido. |
| Recebimento duplicado | Baixa indevida e caixa incorreto | Idempotência, transação e auditoria. |
| Cancelamento/devolução sem reversão financeira | Saldo do cliente incorreto | Eventos de reversão e regras por situação do título. |
| Uso incorreto de `IsParcela` | Quebra do parcelamento de cartão | Manter separado cartão x crediário. |
| Alteração de política sem histórico | Decisão impossível de explicar | Versionamento e auditoria de políticas. |
| Dados financeiros locais desatualizados | Exibição de limite incorreto | Diferenciar consulta informativa de autorização efetiva. |
| Conflito entre Empresa e Loja | Limite ou carteira atribuídos incorretamente | Escopo explícito em cada política, título e movimento. |

---

## 14. Estratégia de entrega sugerida

A implementação deve ser incremental e testável. A sequência abaixo é uma proposta, não uma decisão fechada.

### Fase 0 — Fechamento das regras e desenho

- Confirmar regras comerciais do crediário.
- Definir escopo Empresa/Loja.
- Definir política de limite compartilhado.
- Definir estados e transições financeiras.
- Definir comportamento online/offline.
- Definir integração com venda, caixa e cancelamentos.
- Validar impactos fiscais da modalidade de pagamento.

**Saída:** especificação funcional aprovada e modelo conceitual revisado.

### Fase 1 — Núcleo central de crédito

- Perfil financeiro.
- Políticas e limites.
- Consulta de exposição.
- Reserva/autorização idempotente.
- Controle transacional de concorrência.
- Auditoria e permissões.
- Testes de concorrência entre lojas.

**Saída:** API Central capaz de consultar e autorizar crédito com segurança, ainda sem fluxo completo de cobrança.

### Fase 2 — Venda e geração de títulos

- Integração do PDV com consulta/autorização.
- Modalidade de crediário sem alterar Crédito/cartão ou `IsParcela`.
- Entrada e parcelamento.
- Criação consistente dos títulos.
- Cancelamento e reversão conforme regras aprovadas.

**Saída:** venda a prazo funcional, com títulos centralizados.

### Fase 3 — Recebimentos e caixa

- Consulta de parcelas.
- Recebimentos totais/parciais.
- Alocação de recebimentos.
- Integração com caixa.
- Comprovantes.
- Estornos auditados.

**Saída:** ciclo básico de contas a receber operacional.

### Fase 4 — Management financeiro

- Cadastro e análise de perfil.
- Gestão de limites e políticas.
- Contas a receber.
- Baixas e conferência.
- Relatórios básicos.
- Permissões e auditoria na interface.

**Saída:** operação administrativa do crediário no Management.

### Fase 5 — Cobrança e renegociação

- Aging.
- Régua de cobrança.
- Histórico de contatos.
- Promessas de pagamento.
- Acordos e renegociação.
- Relatórios gerenciais ampliados.

### Fase 6 — Integrações externas

- Pix e conciliação.
- Boletos.
- Bureaus de crédito.
- Canais de comunicação.
- Serviços externos de análise.

---

## 15. Plano de testes indispensável

### 15.1 Limite e concorrência

- Duas lojas tentando consumir o limite simultaneamente.
- Duas vendas no mesmo terminal em sequência.
- Requisição repetida após timeout.
- Reserva aprovada seguida de desistência/cancelamento.
- Liberação de reserva expirada.
- Limite reduzido enquanto há títulos em aberto.
- Cliente bloqueado com parcelas em atraso.

### 15.2 Venda e títulos

- Venda com entrada e parcelas.
- Venda com crediário combinado com outro meio.
- Venda cancelada antes da autorização.
- Falha entre autorização e conclusão.
- Reenvio de operação já processada.
- Devolução total e parcial.
- Arredondamento de parcelas e distribuição de centavos.

### 15.3 Recebimento

- Liquidação integral.
- Pagamento parcial.
- Recebimento de múltiplas parcelas.
- Repetição da mesma solicitação.
- Estorno.
- Recebimento em caixa fechado.
- Recebimento em loja diferente da venda, se permitido.
- Divergência entre valor recebido e valor alocado.

### 15.4 Persistência e atualização

- Instalação em banco novo.
- Atualização de banco central existente.
- Atualização de SQLite existente.
- Reexecução dos scripts incrementais.
- Interrupção durante atualização.
- Preservação dos dados existentes.

---

## 16. Diretrizes para o trabalho de implementação com Cursor

O documento técnico posterior deverá instruir o Cursor a:

1. Ler os projetos e localizar os pontos de extensão reais antes de editar.
2. Preservar a comunicação direta PDV → API Central.
3. Não criar comunicação PDV → Hub.
4. Manter Management como cliente HTTP da API Central.
5. Não acessar o MySQL diretamente a partir de Desktop ou Management.
6. Preservar o significado atual da forma de pagamento Crédito e de `IsParcela`.
7. Não introduzir migrations EF Core.
8. Seguir os scripts/rotinas incrementais e `EnsureCreated` usados pelo projeto.
9. Não alterar contratos de sincronização existentes sem mapear compatibilidade.
10. Não implementar autorização de crédito apenas no cliente.
11. Garantir idempotência e consistência transacional no servidor.
12. Separar fatos existentes, mudanças necessárias e melhorias opcionais.
13. Implementar por etapas pequenas, com compilação e testes após cada etapa.
14. Não remover ou renomear entidades/rotinas existentes sem justificar impacto e migração.
15. Registrar no próprio plano quaisquer divergências descobertas durante a implementação, antes de tomar decisões arquiteturais.

---

## 17. Fatos confirmados e pontos ainda não confirmados

### Confirmado no código enviado

- O PDV é WPF e usa SQLite local.
- O PDV sincroniza diretamente com a API Central por HTTP/HTTPS e envio de lotes.
- O ciclo de sincronização roda em background em intervalo aproximado de 30 segundos.
- A API Central possui `CentralDbContext` e persiste vendas, pagamentos, caixas, clientes, lojas e empresas.
- A venda atual possui vínculo opcional com cliente.
- `Payment` representa pagamento associado à venda.
- A forma de pagamento Crédito já existe e possui `IsParcela`.
- `AcaiPos.Management` é MAUI Windows e atualmente implementa login e gestão de usuários.
- `AcaiPos.Hub` é um projeto independente para pedidos/pré-venda; não é intermediário do PDV.
- O padrão de evolução de banco é `EnsureCreated` e rotinas incrementais, não migrations EF Core.

### Não confirmado / exige decisão ou inspeção complementar

- Se o limite será compartilhado por padrão ou configurável por cliente.
- Se o cliente poderá comprar em qualquer loja usando o limite da Empresa.
- Regras de entrada, juros, multas, descontos e vencimentos.
- Se o recebimento de parcelas ocorrerá em todos os PDVs ou apenas no Management/caixa designado.
- Como o fechamento atual discrimina cada meio de pagamento em todos os cenários.
- Quais regras fiscais devem ser aplicadas à modalidade de crediário na NFC-e/NF-e e no cadastro de `FormaPagamento`.
- Como será tratada a venda iniciada offline.
- Se haverá reserva de limite com expiração.
- Quais integrações externas serão contratadas e em que fase.
- Se o modelo de autenticação atual comporta administração consolidada multi-loja sem ampliação.

---

## 18. Conclusão

A solução atual já oferece uma base importante para o crediário: cadastro de clientes, venda vinculada ao cliente, caixa, pagamentos, sincronização de vendas e uma API Central que recebe e persiste os dados operacionais. Também existe uma aplicação Management que pode evoluir para a administração financeira.

Entretanto, **não existe ainda no código inspecionado um subsistema de crédito/contas a receber**. O crediário exigirá novos conceitos financeiros, novos contratos de API, telas administrativas e integração cuidadosamente controlada com o PDV.

A decisão técnica mais importante é manter a API Central como autoridade sobre limite, autorização, títulos e recebimentos. O sincronismo atual, baseado em lotes periódicos, deve continuar atendendo aos agregados para os quais foi concebido, mas não deve ser confundido com autorização em tempo real de crédito compartilhado.

O próximo passo correto é fechar as regras comerciais e, em seguida, elaborar a especificação técnica detalhada — incluindo modelo de dados, endpoints, contratos, transações, permissões, telas e scripts incrementais — respeitando os projetos e padrões efetivamente encontrados no código.
