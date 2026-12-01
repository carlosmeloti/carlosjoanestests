# Projeto: Emissor de NF-e modelo 55

## 1. Objetivo

Desenvolver um módulo independente de emissão de Nota Fiscal Eletrônica, modelo 55, integrado ao Exímio Management.

O módulo deverá gerar XML conforme o leiaute oficial da NF-e, realizar assinatura digital, transmitir os documentos à SEFAZ e administrar o processamento e os eventos fiscais.

## 2. Diretriz arquitetural fundamental

O projeto nasce independente da estrutura de emissão de NFC-e existente no PDV.

**Não reutilizar a arquitetura, os serviços, as classes de negócio ou os fluxos operacionais do emissor de NFC-e.**

A emissão de NF-e será desenvolvida como um subsistema próprio do Exímio Management.

A biblioteca Unimake.DFe deverá ser utilizada como componente tecnológico para as operações fiscais que ela disponibilizar, incluindo geração, assinatura e comunicação com a SEFAZ.

A utilização da mesma biblioteca não implica compartilhamento da arquitetura dos dois emissores.

O emissor de NFC-e existente no PDV deverá permanecer intacto.

## 3. Documentação de referência

Utilizar obrigatoriamente:

- Pacote de Schemas PL_010h v1.03, fornecido no projeto.
- Manual de Orientação do Contribuinte (MOC).
- Anexo I do MOC: Leiaute e Regras de Validação.
- Anexo II: Especificações Técnicas do DANFE.
- Anexo III: Manual de Contingência da NF-e.
- Notas Técnicas vigentes, incluindo as alterações da Reforma Tributária.

Não utilizar leiautes antigos ou exemplos encontrados aleatoriamente na internet como referência normativa.

## 4. Etapa inicial: análise da solução

Antes de implementar qualquer código:

1. Analisar a arquitetura existente do Exímio Management.
2. Identificar os projetos responsáveis por empresas, clientes, fornecedores, produtos, estoque, financeiro e demais cadastros necessários.
3. Identificar os mecanismos existentes de persistência e configuração.
4. Verificar a versão atual da biblioteca Unimake.DFe e seus recursos para emissão de NF-e modelo 55.
5. Avaliar a compatibilidade da biblioteca com o pacote de Schemas fornecido e as Notas Técnicas vigentes.
6. Identificar os componentes de infraestrutura que podem ser utilizados pelo novo módulo, sem dependência da implementação do PDV.
7. Apresentar uma proposta de arquitetura independente para o emissor de NF-e.

Não implementar alterações antes da apresentação e aprovação dessa proposta.

## 5. Funcionalidades previstas

### 5.1. Montagem do documento

- Identificação do emitente.
- Identificação do destinatário.
- Natureza da operação.
- Produtos e serviços.
- CFOP.
- NCM.
- CEST, quando aplicável.
- Unidades comerciais e tributáveis.
- Quantidades e valores.
- Descontos.
- Frete.
- Seguro.
- Outras despesas.
- Informações de transporte.
- Informações de pagamento.
- Informações adicionais.

### 5.2. Tributação

Implementar a estrutura tributária conforme o enquadramento fiscal do emitente e as características da operação.

Contemplar os grupos tributários aplicáveis:

- ICMS.
- ICMS-ST.
- IPI.
- PIS.
- COFINS.
- IBS.
- CBS.
- Imposto Seletivo, quando aplicável.

As regras devem considerar regime tributário, UF, CFOP, NCM, CST, CSOSN e demais parâmetros fiscais pertinentes.

Não presumir valores tributários nem utilizar alíquotas fixas.

### 5.3. Geração do XML

- Gerar XML no padrão oficial da NF-e 4.00.
- Respeitar rigorosamente a ordem dos elementos.
- Utilizar os namespaces oficiais.
- Validar o XML contra os Schemas fornecidos.
- Implementar assinatura digital com certificado ICP-Brasil.
- Preservar o XML assinado.

### 5.4. Comunicação com a SEFAZ

- Envio para autorização.
- Consulta de recibo.
- Consulta de situação.
- Tratamento de rejeições.
- Tratamento de erros de comunicação.
- Armazenamento dos protocolos de autorização.

### 5.5. Eventos fiscais

Preparar a arquitetura para:

- Cancelamento.
- Carta de Correção Eletrônica.
- Inutilização de numeração.
- Demais eventos aplicáveis.

### 5.6. Documentos auxiliares

- Geração do DANFE.
- Armazenamento do XML autorizado.
- Disponibilização do XML e DANFE para impressão e compartilhamento.

## 6. Requisitos de arquitetura

- Desenvolver o módulo especificamente para o Exímio Management.
- Manter independência arquitetural em relação ao emissor de NFC-e do PDV.
- Utilizar Unimake.DFe como biblioteca fiscal.
- Reutilizar somente componentes genéricos do Management quando apropriado.
- Separar montagem do documento, tributação, assinatura, comunicação e persistência.
- Garantir rastreabilidade de todas as transmissões.
- Implementar tratamento adequado de falhas e rejeições.
- Evitar duplicidade de emissão.
- Garantir segurança no armazenamento e utilização dos certificados digitais.
- Preparar a estrutura para futuras evoluções fiscais.

## 7. Estratégia de desenvolvimento

Desenvolver incrementalmente.

**Fase 0 — Análise e planejamento**
- Auditoria da arquitetura do Management.
- Análise da Unimake.DFe.
- Definição da arquitetura do novo módulo.
- Identificação das entidades e integrações necessárias.

**Fase 1 — Estrutura fiscal**
- Modelagem dos documentos.
- Montagem dos dados fiscais.
- Geração do XML.

**Fase 2 — Validação e assinatura**
- Validação XSD.
- Assinatura digital.
- Testes com certificados.

**Fase 3 — Comunicação**
- Integração com SEFAZ.
- Autorização.
- Consulta e tratamento de retornos.

**Fase 4 — Persistência e gerenciamento**
- Armazenamento dos documentos.
- Histórico de transmissões.
- Controle de numeração e séries.

**Fase 5 — DANFE**
- Renderização.
- Impressão.
- Disponibilização do documento.

**Fase 6 — Eventos fiscais**
- Cancelamento.
- Carta de Correção.
- Inutilização.
- Demais eventos aplicáveis.

**Fase 7 — Contingência**
- Implementação dos mecanismos previstos na legislação e documentação técnica.

**Fase 8 — Homologação**
- Testes completos em ambiente de homologação da SEFAZ.
- Testes de rejeições.
- Testes de contingência.
- Testes de integridade e rastreabilidade.

## 8. Condição de conclusão

O projeto não será considerado concluído apenas porque consegue gerar um XML válido.

Será necessário demonstrar:

- Conformidade com os Schemas oficiais.
- Assinatura digital válida.
- Comunicação funcional com a SEFAZ.
- Autorização de documentos em homologação.
- Persistência correta dos documentos e protocolos.
- Tratamento de rejeições e falhas.
- Funcionamento dos eventos fiscais implementados.
- Independência efetiva em relação ao emissor de NFC-e do PDV.