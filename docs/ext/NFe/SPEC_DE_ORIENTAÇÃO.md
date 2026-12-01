Precisamos atualizar a base documental e normativa do projeto NF-e modelo 55 antes de avançarmos para a implementação.

Na análise anterior, você identificou corretamente que o MOC 7.0 e seus manuais de referência possuem publicações originais de 2020. Entretanto, o MOC continua sendo a referência-base do projeto, enquanto sua evolução ocorre por meio de Notas Técnicas e atualizações dos schemas oficiais.

Sua tarefa agora é realizar uma atualização documental completa, considerando a documentação vigente em 29/11/2026.

**1. Fontes oficiais**

Utilize prioritariamente o Portal Nacional da NF-e:

- Notas Técnicas: https://www.nfe.fazenda.gov.br/portal/listaConteudo.aspx?tipoConteudo=04BIflQt1aY=
- Manuais: https://www.nfe.fazenda.gov.br/portal/listaConteudo.aspx?tipoConteudo=ndIjl+iEFdE=
- Esquemas XML: https://www.nfe.fazenda.gov.br/portal/listaConteudo.aspx?tipoConteudo=BMPFMBoln3w=

Como material complementar de consulta, considere também:
https://moc.sped.fazenda.pr.gov.br/NFe_NFCe/VisaoGeral.html

**2. Levantamento documental**

Identifique e obtenha:

- MOC 7.0 e seus anexos;
- Notas Técnicas vigentes que alteram o leiaute da NF-e;
- Notas Técnicas que alteram regras de validação;
- Notas Técnicas relacionadas aos Web Services e protocolos de comunicação;
- Documentação atualizada sobre contingência;
- Documentação de eventos fiscais;
- Especificações do DANFE;
- Schemas XML oficiais vigentes.

Dê atenção especial às atualizações relacionadas à Reforma Tributária do Consumo (RTC), CRT 4, CNPJ alfanumérico e demais alterações que impactem a emissão da NF-e modelo 55.

**3. Análise de vigência**

Não basta baixar documentos. Para cada Nota Técnica identificada, registre:

- Número e versão;
- Data de publicação;
- Assunto;
- Alterações introduzidas;
- Data de início de vigência ou implantação, quando informada;
- Situação: vigente, substituída, revogada ou ainda em implantação;
- Impacto sobre o emissor NF-e modelo 55.

Não considere versões antigas e novas como simultaneamente vigentes sem verificar sua relação.

**4. Atualização das skills**

Atualize a estrutura existente em `.cursor/skills/nfe-modelo-55/`, preservando a organização atual e incorporando os documentos e contextos necessários.

Crie um índice documental que permita identificar rapidamente qual fonte normativa deve ser consultada para cada funcionalidade.

Mantenha separadas as especificações aplicáveis à NF-e modelo 55 e à NFC-e modelo 65, mesmo quando uma Nota Técnica tratar dos dois modelos.

**5. Análise de impacto**

Compare a documentação já existente com a documentação atualizada e identifique:

- Orientações que permanecem válidas;
- Orientações que precisam ser corrigidas;
- Funcionalidades que precisam ser acrescentadas;
- Alterações que impactam decisões arquiteturais;
- Requisitos que precisam ser considerados antes da implementação.

**6. Entrega**

Apresente um relatório de atualização documental, incluindo:

1. Relação dos documentos obtidos e respectivas versões;
2. Relação das Notas Técnicas vigentes;
3. Documentos que substituem ou complementam materiais anteriores;
4. Principais impactos sobre o projeto;
5. Arquivos da skill atualizados;
6. Pendências documentais ou dúvidas que não puderam ser resolvidas.

**IMPORTANTE:**

Esta atividade é exclusivamente documental e analítica. Não implemente funcionalidades, não altere código-fonte e não inicie a construção do emissor.

O objetivo é garantir que a arquitetura e a implementação futuras sejam fundamentadas na documentação fiscal efetivamente vigente.

Mantenha obrigatória a independência arquitetural do novo emissor NF-e modelo 55 em relação ao emissor NFC-e existente no PDV.