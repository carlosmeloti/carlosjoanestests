# ESPECIFICAÇÃO TÉCNICA
# Integração WhatsApp com Sistema de Delivery

**Projeto:** Sistema de Delivery Desktop  
**Tecnologia principal:** .NET MAUI  
**Backend:** ASP.NET Core Web API  
**Banco de dados:** MySQL / SQLite  
**Integração externa:** WhatsApp Business Platform (Cloud API)  
**Versão do documento:** 1.0  
**Status:** Especificação inicial

---

# 1. Objetivo do projeto

Desenvolver uma solução capaz de receber pedidos realizados por clientes através do WhatsApp e transformá-los em pedidos estruturados dentro do aplicativo desktop de gerenciamento de delivery.

A solução deverá permitir que estabelecimentos alimentícios continuem utilizando o WhatsApp como principal canal de atendimento, enquanto o sistema realiza a captura, interpretação, organização e disponibilização dos pedidos para processamento operacional.

O objetivo principal é reduzir a necessidade de digitação manual dos pedidos pelos atendentes, minimizar erros de comunicação e proporcionar maior agilidade ao atendimento.

## 1.1. Objetivos específicos

- Receber mensagens enviadas por clientes através do WhatsApp.
- Identificar automaticamente o cliente pelo número de telefone.
- Relacionar o contato do WhatsApp ao cadastro de clientes do estabelecimento.
- Interpretar mensagens contendo produtos, quantidades e observações.
- Identificar produtos existentes no catálogo do estabelecimento.
- Converter mensagens em pedidos estruturados.
- Disponibilizar os pedidos no aplicativo desktop .NET MAUI.
- Permitir confirmação e acompanhamento dos pedidos.
- Enviar respostas e atualizações de status ao cliente pelo WhatsApp.
- Manter histórico das mensagens e dos pedidos recebidos.

# 2. Arquitetura geral

A solução será baseada em uma arquitetura distribuída, composta por integração externa, backend centralizado e aplicação desktop.

## 2.1. Componentes

### A. WhatsApp Business Platform

Responsável pela comunicação entre clientes e estabelecimento.

Funções:
- Receber mensagens dos clientes.
- Disponibilizar informações do remetente.
- Encaminhar notificações ao backend através de Webhooks.
- Permitir envio de mensagens de resposta.
- Disponibilizar informações sobre entrega e leitura das mensagens, conforme os recursos suportados.

Preferencialmente utilizar a API oficial WhatsApp Cloud API da Meta.

### B. API de integração WhatsApp

API ASP.NET Core responsável por:

- Receber Webhooks.
- Validar a autenticidade das notificações.
- Identificar estabelecimento e número de WhatsApp destinatário.
- Identificar clientes.
- Registrar mensagens recebidas.
- Encaminhar mensagens para processamento.
- Gerenciar a comunicação com a API do WhatsApp.
- Registrar pedidos e seus respectivos itens.
- Disponibilizar pedidos para o aplicativo desktop.

### C. Serviço de interpretação de mensagens

Componente responsável por interpretar mensagens recebidas e identificar informações relevantes para a composição de pedidos.

Exemplo:

Mensagem recebida:

"Boa noite, quero 2 x-burguer e uma coca de 2 litros."

Resultado esperado:

- Produto: X-Burger
- Quantidade: 2
- Produto: Coca-Cola 2 litros
- Quantidade: 1

O processamento deverá considerar:
- Nomes comerciais dos produtos.
- Abreviações.
- Variações de nomenclatura.
- Quantidades.
- Adicionais.
- Observações.
- Possíveis ambiguidades.

Mensagens não interpretadas com segurança deverão ser encaminhadas para conferência manual.

### D. Aplicativo Desktop .NET MAUI

Aplicação responsável pela operação do estabelecimento.

Funções:
- Receber novos pedidos.
- Exibir identificação do cliente.
- Exibir telefone do WhatsApp.
- Exibir conteúdo original da mensagem.
- Exibir produtos identificados.
- Permitir correção manual dos itens.
- Confirmar pedidos.
- Atualizar status.
- Acompanhar pedidos em andamento.
- Responder ao cliente.

### E. Banco de dados

Responsável pelo armazenamento persistente das informações.

Entidades principais:
- Estabelecimentos.
- Configurações de integração.
- Clientes.
- Contatos WhatsApp.
- Mensagens recebidas.
- Produtos.
- Pedidos.
- Itens dos pedidos.
- Histórico de status.
- Mensagens enviadas.

# 3. Fluxo operacional

## 3.1. Recebimento de mensagem

1. Cliente envia mensagem para o WhatsApp do estabelecimento.
2. WhatsApp encaminha uma notificação para o Webhook da API.
3. API valida a notificação.
4. API identifica o estabelecimento destinatário.
5. API identifica o remetente.
6. Mensagem original é registrada no banco de dados.
7. Sistema verifica se a mensagem já foi processada.
8. Mensagem é encaminhada ao serviço de interpretação.

## 3.2. Identificação do cliente

O identificador principal será o número de telefone disponibilizado pelo WhatsApp.

Exemplo:

`5591987654321`

Procedimento:

1. Normalizar o número recebido.
2. Consultar a tabela de contatos WhatsApp.
3. Verificar se existe vínculo com algum cliente.
4. Caso exista, utilizar o cadastro correspondente.
5. Caso não exista, criar um cadastro provisório de cliente.
6. Relacionar a mensagem ao cliente identificado.

O número deverá ser armazenado em formato internacional, preferencialmente E.164, sem caracteres de formatação.

**Importante:** o número do WhatsApp identifica o contato, mas não comprova sozinho a identidade civil do cliente.

Um mesmo cliente poderá possuir mais de um contato, e um contato poderá precisar ser associado manualmente a um cadastro já existente.

## 3.3. Interpretação da mensagem

A mensagem deverá ser analisada para identificar:

- Intenção do cliente.
- Produtos solicitados.
- Quantidades.
- Adicionais.
- Observações.
- Modalidade de entrega ou retirada.
- Endereço, quando informado.
- Forma de pagamento, quando informada.

A interpretação não deverá gerar automaticamente um pedido confirmado quando houver informações ambíguas.

## 3.4. Montagem do pedido

Após a interpretação:

1. Consultar os produtos no catálogo.
2. Identificar correspondências.
3. Recuperar preços e configurações atuais.
4. Montar os itens do pedido.
5. Registrar a origem como WhatsApp.
6. Associar o pedido ao cliente.
7. Registrar a mensagem de origem.
8. Disponibilizar o pedido para conferência no desktop.

## 3.5. Disponibilização no aplicativo

O aplicativo MAUI deverá receber uma notificação de novo pedido.

O atendente poderá:

- Visualizar o pedido.
- Conferir os produtos.
- Ajustar quantidades.
- Corrigir produtos.
- Adicionar observações.
- Confirmar ou rejeitar o pedido.

Após a confirmação, o pedido seguirá o fluxo operacional normal do estabelecimento.

# 4. Arquitetura de comunicação

## 4.1. Diagrama geral

```mermaid
flowchart TD
    A[Cliente] --> B[WhatsApp]
    B --> C[WhatsApp Cloud API]
    C --> D[Webhook ASP.NET Core]
    D --> E[Validação e Registro]
    E --> F[Identificação do Cliente]
    F --> G[Serviço de Interpretação]
    G --> H[Catálogo de Produtos]
    H --> I[Montagem do Pedido]
    I --> J[(Banco de Dados)]
    J --> K[SignalR]
    K --> L[Aplicativo Desktop MAUI]
    L --> M[Conferência e Confirmação]
    M --> N[Atualização do Pedido]
    N --> O[API WhatsApp]
    O --> B
```

## 4.2. Comunicação em tempo real

Recomenda-se utilizar SignalR para notificar o aplicativo desktop sobre novos pedidos.

Endpoint sugerido:

`/hubs/orders`

Eventos:

- NovoPedido
- PedidoAtualizado
- PedidoCancelado
- NovaMensagem
- StatusMensagemAtualizado

O aplicativo deverá manter também uma consulta REST para recuperar pedidos pendentes após reconexões.

O SignalR será utilizado como mecanismo de notificação, não como fonte definitiva dos dados.

# 5. Modelo de dados sugerido

As estruturas abaixo representam uma proposta conceitual. Os nomes e tipos deverão ser ajustados ao padrão já adotado no projeto.

## 5.1. Cliente

| Campo | Tipo | Descrição |
|---|---|---|
| Id | BIGINT | Identificador |
| Nome | VARCHAR(200) | Nome do cliente |
| Telefone | VARCHAR(20) | Telefone principal |
| Ativo | BOOLEAN | Situação |

## 5.2. ContatoWhatsApp

| Campo | Tipo | Descrição |
|---|---|---|
| Id | BIGINT | Identificador |
| ClienteId | BIGINT | Cliente relacionado |
| NumeroWhatsApp | VARCHAR(20) | Identificador do contato |
| NomePerfil | VARCHAR(200) | Nome disponibilizado pelo WhatsApp |
| Verificado | BOOLEAN | Vínculo confirmado |
| DataCadastro | DATETIME | Cadastro |

Deverá existir uma restrição de unicidade para o contato dentro do contexto do estabelecimento e da conta WhatsApp correspondente.

## 5.3. MensagemWhatsApp

| Campo | Tipo | Descrição |
|---|---|---|
| Id | BIGINT | Identificador |
| EstabelecimentoId | BIGINT | Estabelecimento |
| ClienteId | BIGINT | Cliente relacionado |
| MessageId | VARCHAR(200) | ID da mensagem no WhatsApp |
| Remetente | VARCHAR(20) | Número de origem |
| TipoMensagem | VARCHAR(30) | Texto, áudio, imagem etc. |
| ConteudoOriginal | TEXT | Conteúdo recebido |
| DataRecebimento | DATETIME | Recebimento |
| Processada | BOOLEAN | Situação do processamento |
| ErroProcessamento | TEXT | Erro, quando existente |

O campo MessageId deverá possuir restrição de unicidade dentro do contexto apropriado.

## 5.4. Pedido

| Campo | Tipo | Descrição |
|---|---|---|
| Id | BIGINT | Identificador |
| EstabelecimentoId | BIGINT | Estabelecimento |
| ClienteId | BIGINT | Cliente |
| Origem | VARCHAR(30) | WhatsApp, Desktop etc. |
| MensagemWhatsAppId | BIGINT | Mensagem de origem |
| DataHora | DATETIME | Data do pedido |
| Status | VARCHAR(30) | Situação |
| Observacoes | TEXT | Observações |

## 5.5. PedidoItem

| Campo | Tipo | Descrição |
|---|---|---|
| Id | BIGINT | Identificador |
| PedidoId | BIGINT | Pedido |
| ProdutoId | BIGINT | Produto |
| Quantidade | DECIMAL(10,3) | Quantidade |
| PrecoUnitario | DECIMAL(10,2) | Preço |
| Observacoes | TEXT | Observações |

O preço deverá ser armazenado como fotografia do preço aplicado no momento da confirmação do pedido.

## 5.6. HistoricoPedido

| Campo | Tipo | Descrição |
|---|---|---|
| Id | BIGINT | Identificador |
| PedidoId | BIGINT | Pedido |
| StatusAnterior | VARCHAR(30) | Status anterior |
| StatusNovo | VARCHAR(30) | Novo status |
| DataHora | DATETIME | Data da alteração |
| Responsavel | VARCHAR(100) | Responsável |

# 6. Estados do pedido

Sugestão de estados operacionais:

1. Recebido.
2. Aguardando conferência.
3. Aguardando confirmação do cliente.
4. Confirmado.
5. Em preparação.
6. Pronto.
7. Saiu para entrega.
8. Entregue.
9. Cancelado.

A transição entre estados deverá ser controlada pela aplicação.

O pedido recebido por WhatsApp não deverá ser automaticamente considerado confirmado.

# 7. Endpoints da API

## 7.1. Webhook

`GET /webhook/whatsapp`

Responsável pela validação inicial da assinatura do Webhook da Meta.

`POST /webhook/whatsapp`

Responsável pelo recebimento das notificações.

## 7.2. Pedidos

`GET /api/pedidos`

Listagem de pedidos.

Filtros:
- Estabelecimento.
- Status.
- Data inicial.
- Data final.
- Origem.

`GET /api/pedidos/{id}`

Detalhamento do pedido.

`POST /api/pedidos/{id}/confirmar`

Confirmação do pedido.

`PUT /api/pedidos/{id}/status`

Atualização de status.

`POST /api/pedidos/{id}/cancelar`

Cancelamento.

## 7.3. Clientes

`GET /api/clientes/whatsapp/{numero}`

Consulta de cliente pelo número.

`POST /api/clientes`

Cadastro de cliente.

`PUT /api/clientes/{id}`

Atualização cadastral.

`POST /api/clientes/{id}/contatos-whatsapp`

Associação de novo contato WhatsApp.

## 7.4. Mensagens

`GET /api/mensagens/whatsapp`

Consulta das mensagens recebidas.

`GET /api/mensagens/whatsapp/{id}`

Detalhamento da mensagem.

`POST /api/mensagens/whatsapp/{id}/reprocessar`

Solicitação de reprocessamento.

`POST /api/mensagens/whatsapp/enviar`

Envio de mensagem ao cliente.

# 8. Interpretação inteligente de mensagens

A interpretação deverá ser implementada inicialmente de maneira controlada, com possibilidade de evolução.

## 8.1. Primeira etapa: interpretação baseada em regras

Exemplo:

Mensagem:

"Quero 2 x-burger e 1 coca lata."

Resultado:

```json
{
  "itens": [
    {
      "produto": "X-Burger",
      "quantidade": 2
    },
    {
      "produto": "Coca-Cola Lata",
      "quantidade": 1
    }
  ],
  "confianca": 0.95
}
```

O exemplo representa o resultado esperado, não uma garantia de precisão do parser.

## 8.2. Segunda etapa: integração com inteligência artificial

Possibilidade de utilizar modelos de linguagem para interpretar mensagens livres.

A IA deverá receber:
- Texto original.
- Catálogo de produtos.
- Sinônimos cadastrados.
- Variações disponíveis.
- Regras comerciais.

A resposta deverá ser estruturada em JSON.

A IA não deverá:
- Inventar produtos.
- Inventar preços.
- Confirmar disponibilidade sem consultar o catálogo.
- Alterar valores comerciais.
- Confirmar pedidos automaticamente.

A aplicação deverá validar todas as informações retornadas.

## 8.3. Tratamento de ambiguidades

Exemplo:

Cliente:

"Quero dois sanduíches."

Sistema:

"Qual sanduíche você gostaria de pedir?"

O sistema deverá manter o contexto da conversa para que o cliente possa complementar as informações.

# 9. Tratamento de áudios e imagens

Embora a primeira versão possa trabalhar somente com textos, recomenda-se preparar a arquitetura para futuras expansões.

## 9.1. Áudios

Fluxo futuro:

1. Receber mensagem de áudio.
2. Obter o arquivo disponibilizado pela API.
3. Converter áudio em texto utilizando serviço de transcrição.
4. Encaminhar o texto para interpretação.
5. Apresentar o resultado para conferência.

## 9.2. Imagens

Possibilidades futuras:
- Receber fotos de produtos.
- Receber comprovantes de pagamento.
- Receber imagens de documentos.
- Identificar informações relevantes por visão computacional.

Essas funcionalidades não fazem parte do MVP.

# 10. Respostas automáticas pelo WhatsApp

O sistema deverá permitir o envio de mensagens automáticas.

Exemplos:

**Recebimento:**

"Olá! Recebemos sua solicitação. Estamos conferindo seu pedido."

**Confirmação:**

"Seu pedido foi confirmado e já está sendo preparado!"

**Pronto:**

"Seu pedido está pronto!"

**Saiu para entrega:**

"Seu pedido saiu para entrega!"

**Finalização:**

"Obrigado pela preferência! Esperamos atendê-lo novamente."

O envio deverá respeitar as regras da plataforma WhatsApp Business, incluindo as regras de janela de atendimento e utilização de modelos de mensagem aprovados quando necessário.

# 11. Segurança e confiabilidade

A solução deverá contemplar:

- HTTPS obrigatório.
- Validação da assinatura dos Webhooks.
- Proteção de credenciais.
- Autenticação das APIs internas.
- Controle de acesso por estabelecimento.
- Isolamento dos dados entre estabelecimentos.
- Registro de eventos.
- Tratamento de mensagens duplicadas.
- Controle de tentativas de processamento.
- Proteção contra requisições inválidas.

## 11.1. Idempotência

O WhatsApp poderá enviar novamente notificações quando não receber confirmação adequada.

Portanto, o sistema deverá garantir que uma mesma mensagem não gere múltiplos pedidos.

O identificador externo da mensagem deverá ser utilizado para controlar a duplicidade.

A persistência da mensagem e a criação do pedido deverão utilizar transações e restrições de unicidade adequadas.

## 11.2. Processamento assíncrono

Recomenda-se que o Webhook registre a mensagem e retorne rapidamente uma resposta HTTP adequada.

O processamento deverá ocorrer em segundo plano.

Uma fila de processamento poderá ser implementada utilizando Azure Service Bus, RabbitMQ ou mecanismo equivalente.

# 12. Interface do aplicativo MAUI

A interface deverá ser desenvolvida considerando operação touchscreen.

## 12.1. Tela de pedidos recebidos

Informações sugeridas:

- Número do pedido.
- Nome do cliente.
- Telefone.
- Horário de recebimento.
- Origem WhatsApp.
- Tempo aguardando atendimento.
- Quantidade de itens.
- Status.

## 12.2. Tela de conferência

Deverá apresentar:

- Mensagem original.
- Produtos identificados.
- Quantidades.
- Valores.
- Observações.
- Endereço.
- Forma de pagamento.

Ações:

- Confirmar pedido.
- Editar itens.
- Adicionar produtos.
- Remover produtos.
- Solicitar esclarecimento.
- Cancelar.

## 12.3. Experiência touchscreen

Recomendações:

- Botões grandes.
- Áreas de toque confortáveis.
- Poucos passos para confirmação.
- Cores discretas para identificação dos estados.
- Atualização automática.
- Alertas sonoros configuráveis.
- Identificação visual dos pedidos novos.

# 13. Integração com a arquitetura existente

A integração deverá respeitar a arquitetura de comunicação já adotada pelo ecossistema do produto.

Caso o estabelecimento utilize API local e API remota, recomenda-se o seguinte fluxo:

```mermaid
flowchart TD
    A[WhatsApp] --> B[API Central]
    B --> C[(Banco Remoto)]
    B --> D[Notificação de Pedido]
    D --> E[API Local]
    E --> F[(Banco SQLite Local)]
    F --> G[Aplicativo MAUI]
    G --> H[Operador]
    H --> I[Confirmação]
    I --> E
    E --> B
    B --> J[Resposta WhatsApp]
```

A API central deverá ser responsável pelo recebimento dos Webhooks e pela persistência inicial dos pedidos.

A API local deverá sincronizar os pedidos com o desktop, mantendo a operação organizada mesmo diante de interrupções temporárias de comunicação.

Deverá existir controle de sincronização para evitar duplicidade de pedidos.

# 14. Estratégia de sincronização

Recomenda-se utilizar identificadores globais para os pedidos.

Cada pedido deverá possuir:
- Identificador global.
- Identificador local.
- Identificador do estabelecimento.
- Data de criação.
- Data da última atualização.
- Status de sincronização.

A sincronização deverá considerar:

- Novos pedidos.
- Atualizações de status.
- Alterações cadastrais.
- Confirmações.
- Cancelamentos.

A comunicação deverá ser tolerante a falhas e permitir reenvio de operações.

# 15. Monitoramento e logs

Registrar:

- Mensagens recebidas.
- Mensagens processadas.
- Mensagens não interpretadas.
- Pedidos criados.
- Pedidos confirmados.
- Falhas de comunicação.
- Erros de sincronização.
- Falhas no envio de respostas.
- Tempo médio de processamento.

As informações deverão permitir rastrear o caminho entre uma mensagem recebida e o pedido gerado.

# 16. Testes

## 16.1. Testes de identificação

- Cliente previamente cadastrado.
- Cliente desconhecido.
- Cliente com múltiplos telefones.
- Número com formatação diferente.
- Contato associado incorretamente.

## 16.2. Testes de interpretação

- Pedido simples.
- Pedido com vários produtos.
- Pedido com quantidades.
- Pedido com adicionais.
- Pedido com observações.
- Produto inexistente.
- Produto com nome semelhante.
- Mensagem incompleta.

## 16.3. Testes de integração

- Recebimento de Webhook.
- Mensagem duplicada.
- Falha de conexão com banco.
- Falha de sincronização.
- Reconexão SignalR.
- Envio de resposta.
- Reprocessamento.

# 17. Plano de desenvolvimento

## Fase 1 — Infraestrutura de integração

- Definir provedor WhatsApp.
- Configurar conta WhatsApp Business.
- Configurar Webhook.
- Criar endpoint de recebimento.
- Validar notificações.
- Registrar mensagens recebidas.
- Implementar identificação do remetente.

## Fase 2 — Identificação de clientes

- Criar entidade ContatoWhatsApp.
- Implementar associação com clientes.
- Criar cadastro provisório.
- Permitir associação manual.
- Implementar consulta por telefone.

## Fase 3 — Processamento de mensagens

- Implementar parser inicial.
- Consultar catálogo.
- Identificar produtos.
- Identificar quantidades.
- Registrar ambiguidades.
- Gerar estrutura preliminar do pedido.

## Fase 4 — Integração com o desktop

- Criar endpoints de consulta.
- Implementar SignalR.
- Criar tela de pedidos recebidos.
- Criar tela de conferência.
- Implementar confirmação.
- Implementar atualização de status.

## Fase 5 — Respostas automáticas

- Implementar envio de mensagens.
- Confirmar recebimento.
- Comunicar confirmação.
- Comunicar alterações de status.
- Registrar histórico de comunicação.

## Fase 6 — Evolução inteligente

- Implementar interpretação por IA.
- Suportar contexto de conversação.
- Implementar transcrição de áudios.
- Melhorar reconhecimento de produtos.
- Implementar atendimento automatizado.

# 18. Definição do MVP

A primeira versão deverá contemplar:

1. Integração oficial com WhatsApp.
2. Recebimento de mensagens de texto.
3. Identificação do cliente pelo número.
4. Registro de mensagens.
5. Interpretação básica de produtos e quantidades.
6. Consulta ao catálogo.
7. Criação de pedido preliminar.
8. Exibição no aplicativo MAUI.
9. Conferência manual.
10. Confirmação do pedido.
11. Atualização de status.
12. Envio de mensagens de retorno.

Não fazem parte da primeira versão:
- Atendimento totalmente autônomo.
- Reconhecimento de áudios.
- Reconhecimento de imagens.
- Pagamento integrado.
- Integração com marketplaces.
- Inteligência artificial para negociação complexa.

# 19. Considerações finais

A integração com WhatsApp deverá funcionar como um novo canal de entrada de pedidos para o sistema de delivery.

O WhatsApp continuará sendo o ambiente de comunicação preferido do consumidor, enquanto o aplicativo desktop será responsável pela gestão operacional dos pedidos.

A arquitetura deverá permitir evolução gradual, começando pela recepção e organização de mensagens e avançando posteriormente para interpretação inteligente e atendimento automatizado.

A prioridade inicial será garantir confiabilidade, identificação correta dos clientes, integridade dos pedidos e praticidade operacional.

**Princípio fundamental do projeto: transformar conversas em pedidos organizados, sem obrigar o consumidor a abandonar o WhatsApp e sem exigir que o estabelecimento abandone seu fluxo de atendimento habitual.**

---

**Fim do documento.**