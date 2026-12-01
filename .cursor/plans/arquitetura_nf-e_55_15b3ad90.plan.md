---
name: Arquitetura NF-e 55
overview: Fase 0 aprovada e registrada em docs/ext/NFe/ARQUITETURA_NFE55.md. A Fase 1 está autorizada.
todos:
  - id: registrar-arquitetura
    content: Registrar a proposta em documento arquitetural
    status: completed
isProject: false
---

# Arquitetura do emissor NF-e 55

## Decisões aprovadas

- A API central executa todo o processo fiscal.
- O Management Windows e a futura interface Web apenas consomem a API.
- O MySQL central persiste documentos, numeração, tentativas, protocolos e XML.
- Assinatura, SEFAZ, eventos e certificados A1 ficam na infraestrutura central.
- A Unimake.DFe é usada por um módulo novo, sem referência ao emissor NFC-e.
- O Worker processa em segundo plano, sem agente na estação do cliente.
- O certificado A1 da NFC-e permanece no SQLite do caixa e não é reutilizado.

A proposta está registrada em `docs/ext/NFe/ARQUITETURA_NFE55.md`. A Fase 1 foi autorizada depois desse registro.

## 1. Arquitetura revisada

```mermaid
flowchart LR
    managementUi[Management] --> apiHttp[API HTTP]
    apiHttp --> servicoFiscal[Servico fiscal]
    servicoFiscal --> mysql[MySQL]
    worker[Worker] --> servicoFiscal
    servicoFiscal --> unimake[Unimake.DFe]
    unimake --> sefaz[SEFAZ]
```

- A API HTTP autentica, valida o comando e grava a solicitação. Ela não permanece bloqueada na chamada à SEFAZ.
- O serviço fiscal é interno à API e concentra tributação, numeração, XML, assinatura, transmissão, consulta, retornos e eventos.
- O Worker retira trabalho persistido no MySQL. Na primeira entrega, ele reside no mesmo processo da API, com contrato separado dos controllers.
- A fila é uma tabela MySQL. Não há RabbitMQ, Kafka ou outro serviço externo.
- O Management solicita, acompanha e baixa XML ou DANFE. Não assina, não numera e não chama a SEFAZ.

O Worker assíncrono não muda a autorização fiscal: a chamada à SEFAZ usa `indSinc=1`. A rejeição de `indSinc=0` em 05/04/2027 permanece válida.

## 2. Persistência do XML

A transmissão só ocorre depois que o XML exato estiver gravado.

1. Montar o XML.
2. Validar a estrutura.
3. Assinar digitalmente.
4. Persistir o XML assinado.
5. Registrar a identificação da tentativa.
6. Transmitir esse conteúdo persistido.
7. Persistir a resposta ou registrar sua ausência.

O XML transmitido é a fonte da tentativa. Ele não é reconstruído a partir do pedido original. Cada tentativa preserva número, série, chave, data e hora, hash do conteúdo transmitido e o XML assinado. O XML anterior à assinatura pode ser preservado para diagnóstico, mas não substitui o XML assinado.

CNPJ, chave, protocolo e `cStat` são texto. Protocolos de 15 ou 17 posições e CNPJ alfanumérico permanecem intactos.

## 3. Recuperação do Worker

O estado persistido distingue:

- não transmitida;
- em processamento;
- transmitida, aguardando confirmação;
- autorizada;
- rejeitada;
- resultado desconhecido.

A recuperação usa o MySQL, com bloqueio transacional e prazo de posse da tentativa.

- Reinício da API ou queda do Worker libera somente a posse expirada.
- Falha depois da assinatura e antes do envio retransmite o XML já persistido, sem novo número.
- Timeout ou resposta ausente marca resultado desconhecido.
- Autorização na SEFAZ sem protocolo local também fica desconhecida até a consulta pela chave.
- Duas instâncias só prosseguem se obtiverem a posse exclusiva da tentativa.
- Resultado ambíguo consulta a chave antes de qualquer retransmissão.
- Não há retransmissão automática cega.
- Número com resultado desconhecido, autorizado ou denegado não retorna à sequência.

## 4. Certificados A1

- Cada certificado pertence a um CNPJ emitente. Uma empresa pode ter vários estabelecimentos e vários certificados.
- Somente administrador autentica inclusão, substituição e revogação.
- A API nunca devolve o PFX depois da instalação.
- O material fica cifrado em repouso. A chave de criptografia fica fora do MySQL, no mesmo tipo de segredo já usado pela configuração da API.
- O certificado é aberto somente na memória da operação e descartado ao final.
- PFX, senha e chave privada não entram em log, telemetria ou resposta.
- Validade e vencimento são consultáveis sem expor o material.
- Inclusão, substituição e revogação geram auditoria com autor, data, CNPJ e validade, sem copiar o PFX.
- O Worker registra aviso interno quando o vencimento estiver próximo. O Management exibe esse aviso. Envio externo de e-mail não faz parte desta arquitetura.
- O certificado da NFC-e no caixa permanece inalterado.

## 5. Isolamento

A premissa “uma instalação é sempre uma empresa e seu próprio MySQL” fica corrigida.

O código atual cria ou reutiliza a primeira linha de `Empresas`, e os cadastros já possuem `EmpresaId`. Isso descreve a implantação atual, não o limite futuro do SaaS. O módulo fiscal não pode consultar dados sem o identificador da empresa.

Não haverá migração de banco nem mudança da arquitetura geral. Todas as entidades fiscais carregam e filtram:

- empresa;
- CNPJ emitente;
- estabelecimento;
- certificado;
- série e número;
- ambiente de homologação ou produção;
- documento e tentativa.

A separação física dos bancos pode continuar como está. O isolamento lógico por empresa é obrigatório mesmo se várias empresas passarem a compartilhar uma base.

## 6. Concorrência e duplicidade

A sequência é reservada numa transação, com bloqueio da combinação empresa, CNPJ emitente, modelo 55, série e ambiente. A chave natural única é CNPJ emitente, modelo, série, número e ambiente.

Emissões simultâneas recebem números diferentes. Troca de certificado não reinicia a série. Falha, rejeição ou resultado desconhecido não recicla o número. A posse exclusiva da tentativa impede que duas instâncias transmitam a mesma operação.

## 7. Fases

1. Estrutura fiscal, modelagem e persistência básica, incluindo tentativa, número e bloqueio.
2. Montagem do XML.
3. Validação XSD, assinatura e persistência do XML assinado.
4. Comunicação com a SEFAZ em homologação, já consultando chave quando a resposta for desconhecida.
5. Recuperação completa, histórico e demais falhas operacionais.
6. DANFE.
7. Eventos fiscais.
8. Contingência.
9. Homologação completa.
10. Interface do emissor no Management, em fatias que acompanham os contratos já disponíveis na API.

A fase 5 aprofunda a recuperação, mas a persistência anterior ao envio e a consulta por chave entram antes da primeira transmissão. Sem elas, a fase 4 poderia reenviar um XML diferente ou reutilizar número. A interface consome somente a API central. Nenhuma regra fiscal nem operação de emissão fica no Management. Cada fase fiscal, ao definir modelo e contrato, considera a operação diária da tela antes de fechar o contrato. A interface pode ser entregue por etapas e não espera o fim das fases 2 a 9. Cada fase continua exigindo autorização própria.

## 8. Riscos restantes

- A custódia central amplia o impacto de acesso indevido ao certificado, mesmo cifrado.
- Backup do MySQL conterá o PFX cifrado e precisará de proteção equivalente à dos segredos.
- Relógio divergente pode vencer a posse e permitir disputa entre instâncias.
- A SEFAZ pode autorizar sem que o protocolo local seja gravado; a consulta posterior é obrigatória.
- A Unimake.DFe ainda não foi comprovada em Linux.
- Inutilização, EPEC e endpoints variam por UF e permanecem configuráveis.
- A regra do repositório que impede o PFX de sair da máquina precisa ser excepcionada somente para a NF-e 55 quando a implementação for autorizada.

## Resolução das decisões pendentes da Fase 0

### 1. Compatibilidade Linux

- Decisão recomendada: não assumir compatibilidade. Executar prova antes da implementação fiscal.
- Justificativa: o pacote está referenciado apenas pelo `NfeCliente`, em `net10.0`, sem evidência de execução Linux.
- Alternativas consideradas: restringir a API a Windows ou presumir compatibilidade pelo pacote ser .NET. A primeira contraria a hospedagem prevista; a segunda não tem evidência.
- Provas necessárias: carregar PFX por bytes, assinar `infNFe`, validar a assinatura, validar o XML no schema e realizar chamada TLS de homologação à SEFAZ.
- Critério de aprovação: sucesso nessas etapas em Linux, sem API exclusiva do Windows, sem gravar chave privada em disco e com execução pelo usuário do processo da API.
- Riscos: dependência nativa ausente, falha de chave privada ou divergência de canonicalização.
- Situação: pendente de prova técnica.

### 2. Armazenamento dos certificados

- Decisão recomendada: PFX cifrado em coluna MySQL, com chave de criptografia fora do banco.
- Justificativa: a infraestrutura atual tem MySQL e segredos de configuração. Não há volume protegido nem serviço próprio de custódia. A coluna acompanha backup e transação dos metadados do certificado.
- Alternativa em volume protegido: reduz a exposição em um dump, mas exige backup independente e pode separar o arquivo da referência. Essa operação não existe hoje.
- Riscos: dumps e réplicas passam a conter material cifrado; o segredo externo precisa ter rotação e custódia próprias.
- Situação: definida como recomendação da Fase 0.

### 3. Administração dos certificados

- Decisão recomendada: usar os papéis já existentes.
- Administrador: cadastra, substitui, revoga, consulta validade e consulta auditoria.
- Gerente: consulta validade e emite documentos, sem administrar o certificado.
- Operador e operador avançado: não acessam a administração dos certificados.
- Justificativa: administrador já possui a gestão sensível da empresa; gerente opera a retaguarda; operadores não devem custodiar certificado.
- Alternativa considerada: permitir que o gerente substitua o certificado. Foi rejeitada porque a operação concede acesso permanente à chave privada.
- Riscos: ausência temporária de administrador impede a rotação. A auditoria registra o responsável pela instalação.
- Situação: definida como recomendação da Fase 0.

### 4. Política de séries e numeração

- Decisão recomendada: sequência independente para cada empresa, CNPJ emitente, modelo 55, série e ambiente.
- Justificativa: a chave fiscal distingue o emitente, o modelo, a série, o número e o ambiente. Lojas com CNPJs diferentes não podem compartilhar numeração. Homologação e produção também não podem compartilhá-la.
- Restrições: a faixa de série do aplicativo do contribuinte com CNPJ permanece de 000 a 889. A troca de certificado não altera a sequência. Uma falha conserva o número até que consulta ou rejeição definitiva determine seu estado.
- Alternativa considerada: uma sequência única por empresa. Foi rejeitada porque mistura estabelecimentos e ambientes.
- Riscos: configuração incorreta de série pode produzir rejeição por faixa ou duplicidade. A reserva transacional impede duplicidade interna.
- Situação: definida como recomendação da Fase 0.

### 5. Hospedagem do Worker

- Decisão recomendada: iniciar no mesmo processo da API, com serviço e contratos separados dos controllers.
- Justificativa: evita outro deploy e usa a recuperação persistida no MySQL. Várias réplicas já são protegidas pela posse exclusiva da tentativa.
- Alternativa futura: executar a mesma biblioteca em processo separado, continuando com o mesmo MySQL e sem nova infraestrutura.
- Condições para separar: fila persistentemente atrasada, necessidade de escalar transmissão sem escalar a API ou reinícios frequentes interrompendo o processamento.
- Riscos: reinício da API interrompe trabalho em andamento, mas a posse expirada permite retomada. Escalar o processo sem o bloqueio MySQL duplicaria transmissões.
- Situação: definida como recomendação da Fase 0.
