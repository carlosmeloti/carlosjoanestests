# Complementação da Fase 0 — Arquitetura do Emissor NF-e 55

A proposta revisada da arquitetura foi analisada e está aprovada conceitualmente quanto às suas diretrizes principais:

- API central responsável por todo o processo de emissão;
- Management Windows e futura interface Web exclusivamente como consumidores da API;
- Persistência fiscal centralizada no MySQL;
- Assinatura digital e comunicação com a SEFAZ na infraestrutura central;
- Certificados A1 custodiados pela infraestrutura central;
- Utilização da Unimake.DFe em um módulo independente do emissor NFC-e;
- Processamento em segundo plano por Worker;
- Ausência de dependências operacionais de agentes instalados nas estações dos clientes.

Antes da aprovação definitiva da Fase 0, precisamos complementar e aperfeiçoar alguns pontos da proposta.

## 1. Persistência do XML antes da transmissão

Estabeleça como requisito que o XML exato que será transmitido à SEFAZ esteja persistido antes da chamada ao Web Service.

O processo deverá contemplar:

1. Montagem do XML;
2. Validação estrutural;
3. Assinatura digital;
4. Persistência do XML assinado;
5. Registro da identificação da tentativa;
6. Transmissão à SEFAZ;
7. Persistência da resposta ou registro da ausência de resposta.

O sistema deverá preservar o XML efetivamente transmitido, sem depender da reconstrução posterior a partir dos dados originais.

Avalie também a necessidade de armazenar:
- XML original;
- XML assinado;
- Hash do conteúdo transmitido;
- Identificação da tentativa;
- Data e hora;
- Número, série e chave de acesso.

## 2. Recuperação de operações interrompidas

A recuperação de operações interrompidas deverá ser um requisito arquitetural.

Considere situações como:

- API reiniciada durante o processamento;
- Worker encerrado inesperadamente;
- Falha após assinatura e antes da transmissão;
- Timeout durante a comunicação com a SEFAZ;
- SEFAZ autorizou a NF-e, mas a API não conseguiu persistir o protocolo;
- Duas instâncias da API tentando processar a mesma operação.

Defina uma estratégia de recuperação baseada em estado persistido, bloqueios transacionais e controle de tentativas.

O sistema deverá distinguir claramente:
- Operação ainda não transmitida;
- Operação em processamento;
- Operação transmitida aguardando confirmação;
- Operação autorizada;
- Operação rejeitada;
- Operação com resultado desconhecido.

Em situações ambíguas, deverá consultar a SEFAZ pela chave de acesso antes de qualquer retransmissão.

Não utilizar retransmissão automática cega.

Não é necessário introduzir RabbitMQ, Kafka ou outra infraestrutura externa nesta etapa. Avalie a utilização do próprio MySQL para sustentar o processamento persistente e a recuperação do Worker.

## 3. Administração e segurança dos certificados A1

Aprimore a proposta de custódia dos certificados considerando:

- Isolamento por CNPJ emitente;
- Possibilidade de vários estabelecimentos na mesma empresa;
- Cadastro administrativo autenticado;
- Substituição e revogação;
- Controle de validade e vencimento;
- Auditoria de inclusão, substituição e revogação;
- Controle de acesso pelos serviços fiscais;
- Proteção criptográfica em repouso;
- Chave de criptografia mantida fora do MySQL;
- Abertura do certificado somente na memória durante a operação;
- Proibição de exposição do PFX, senha ou chave privada em logs, telemetria e respostas da API.

O certificado cadastrado não deverá ser devolvido pela API após sua instalação.

Avalie também como será realizada a notificação de certificados próximos do vencimento.

Preserve integralmente o armazenamento atual do certificado utilizado pelo emissor NFC-e do PDV. A nova arquitetura aplica-se exclusivamente ao emissor NF-e 55.

## 4. Revisão da premissa de isolamento e persistência

A proposta afirma:

"Uma instalação da API já representa uma empresa e seu próprio MySQL."

Verifique essa premissa confrontando-a com a arquitetura efetivamente existente no Eximio.

Não presuma que o modelo atual de hospedagem seja necessariamente o modelo definitivo do SaaS.

Avalie a arquitetura considerando a possibilidade de atendimento a múltiplas empresas e estabelecimentos.

Independentemente da estratégia de banco de dados adotada, deverão existir garantias de isolamento entre:

- Empresas;
- CNPJs emitentes;
- Estabelecimentos;
- Certificados;
- Séries e numerações;
- Ambientes de homologação e produção;
- Documentos e operações fiscais.

Não proponha uma migração de banco ou alteração da arquitetura geral do Eximio. O objetivo é garantir que o novo módulo fiscal seja compatível com a evolução da infraestrutura.

## 5. Revisão do sequenciamento das fases

A proposta anterior apresentava a persistência depois da comunicação com a SEFAZ.

Como a persistência centralizada é necessária para controlar numeração, tentativas e recuperação, revise o sequenciamento das fases.

Considere esta organização inicial:

1. Estrutura fiscal, modelagem e persistência básica;
2. Montagem do XML;
3. Validação XSD e assinatura;
4. Comunicação com a SEFAZ em homologação;
5. Recuperação, histórico e tratamento de falhas;
6. DANFE;
7. Eventos fiscais;
8. Contingência;
9. Homologação completa.

Essa sequência é uma proposta inicial. Avalie as dependências técnicas e apresente eventuais ajustes justificados.

Cada fase continuará exigindo autorização específica antes de sua implementação.

## 6. Entrega esperada

Atualize a proposta arquitetural da Fase 0 e apresente:

1. Arquitetura revisada;
2. Estratégia de persistência do XML;
3. Estratégia de recuperação do Worker;
4. Modelo de administração e segurança dos certificados;
5. Confirmação ou correção da premissa de isolamento por empresa;
6. Estratégia de concorrência e prevenção de duplicidade;
7. Sequenciamento revisado das fases;
8. Riscos técnicos ainda existentes;
9. Decisões que permanecerão pendentes.

## RESTRIÇÕES

Esta atividade continua sendo exclusivamente de análise e documentação.

- Não criar projetos;
- Não criar tabelas;
- Não criar endpoints;
- Não alterar código-fonte;
- Não implementar integração com a SEFAZ;
- Não alterar o emissor NFC-e existente;
- Não iniciar nenhuma fase de implementação.

Atualize o documento arquitetural existente, preservando as decisões já aprovadas e registrando claramente as alterações.

O objetivo é concluir a Fase 0 com uma arquitetura suficientemente definida para orientar a implementação incremental do núcleo fiscal central do Eximio.

Além dos pontos já solicitados, retome a seção "Decisões ainda necessárias" da proposta arquitetural anterior e trate explicitamente cada uma das cinco decisões pendentes.

Não deixe essas questões desaparecerem durante a revisão.

**1. Compatibilidade Linux**

Mantenha como pendência a prova técnica da Unimake.DFe com PFX, assinatura XML e comunicação SEFAZ em Linux.

Defina quais testes serão necessários e quais critérios determinarão a aprovação dessa plataforma.

Não presuma compatibilidade.

**2. Armazenamento dos certificados**

Compare as duas alternativas:
- PFX criptografado em coluna do MySQL;
- PFX criptografado em volume protegido, com referência armazenada no banco.

Apresente vantagens, desvantagens, implicações operacionais, backup, recuperação e segurança.

Recomende uma alternativa adequada à infraestrutura atual do Eximio, sem implementá-la nesta fase.

**3. Administração dos certificados**

Defina uma proposta de papéis e permissões para:
- Cadastrar certificados;
- Substituir certificados;
- Revogar certificados;
- Consultar validade;
- Consultar histórico de alterações.

Considere a separação entre administrador da empresa e usuários operadores do ERP.

**4. Política de séries e numeração**

Apresente uma política para séries e numeração considerando:
- Múltiplas lojas na mesma empresa;
- Mais de um estabelecimento emissor;
- Homologação e produção;
- Emissões simultâneas;
- Troca ou substituição de certificado;
- Continuidade da numeração após falhas.

Deixe claro quais combinações devem possuir sequências independentes e quais restrições decorrem das regras fiscais.

**5. Hospedagem do Worker**

Avalie a proposta de iniciar com o Worker hospedado no mesmo ambiente/processo da API, mantendo suas responsabilidades separadas.

Apresente as condições necessárias para uma futura separação em processo independente, caso o volume de emissões exija.

Considere especialmente concorrência, recuperação após reinicialização, disponibilidade e escalabilidade.

**ENTREGA**

Inclua uma seção específica no documento arquitetural chamada "Resolução das decisões pendentes da Fase 0".

Para cada decisão, registre:
- Decisão recomendada;
- Justificativa;
- Alternativas consideradas;
- Riscos;
- Situação: definida, pendente de prova técnica ou pendente de decisão do produto.

Não implemente nada e não altere código-fonte.