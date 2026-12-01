# Arquitetura do emissor NF-e 55

| Campo | Valor |
| --- | --- |
| Estado | Fase 0 aprovada |
| Data | 29/11/2026 |
| Fase autorizada | Fase 1 concluída. Fase 2 concluída: XML não assinado. Fase 3 concluída: XSD e assinatura. Fase 4: a primeira NF-e 55 do Exímio foi autorizada em homologação no Ubuntu, `cStat` 100, protocolo `315260000181300`. O TLS no Windows segue sem prova |
| Fora de escopo | DANFE, eventos, contingência e interface |

## Decisões aprovadas

- A API central executa todo o processo fiscal.
- O Management Windows e a futura interface Web apenas consomem a API.
- O MySQL central persiste documentos, numeração, tentativas, protocolos e XML.
- Assinatura, SEFAZ, eventos e certificados A1 ficam na infraestrutura central.
- A Unimake.DFe é usada por um módulo novo, sem referência ao emissor NFC-e.
- O Worker processa em segundo plano, sem agente na estação do cliente.
- O certificado A1 da NFC-e permanece no SQLite do caixa e não é reutilizado.

## Arquitetura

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

## Persistência do XML

A transmissão só ocorre depois que o XML exato estiver gravado.

1. Montar o XML.
2. Validar a estrutura.
3. Assinar digitalmente.
4. Persistir o XML assinado.
5. Registrar a identificação da tentativa.
6. Transmitir esse conteúdo persistido.
7. Persistir a resposta ou registrar sua ausência.

O XML transmitido é a fonte da tentativa. Ele não é reconstruído a partir do pedido original. Cada tentativa preserva número, série, chave, data e hora, hash do conteúdo transmitido e o XML assinado. O XML anterior à assinatura pode ser preservado para diagnóstico, mas não substitui o XML assinado.

A identificação do rascunho é o SHA-256 do comando fiscal normalizado e do contexto efetivo de montagem. A data de emissão entra com o offset original, no texto `yyyy-MM-ddTHH:mm:sszzz`. O mesmo instante com offsets diferentes produz identificações diferentes e grava textos de `dhEmi` diferentes. Essa identificação não substitui o hash do XML assinado.

CNPJ, chave, protocolo e `cStat` são texto. Protocolos de 15 ou 17 posições e CNPJ alfanumérico permanecem intactos.

## Recuperação do Worker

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

## Certificados A1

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

## Isolamento

A implantação atual cria ou reutiliza a primeira linha de `Empresas`. Isso não é o limite futuro do SaaS. O módulo fiscal não consulta dados sem o identificador da empresa.

Não haverá migração de banco nem mudança da arquitetura geral. Todas as entidades fiscais carregam e filtram:

- empresa;
- CNPJ emitente;
- estabelecimento;
- certificado;
- série e número;
- ambiente de homologação ou produção;
- documento e tentativa.

A separação física dos bancos pode continuar como está. O isolamento lógico por empresa é obrigatório mesmo se várias empresas passarem a compartilhar uma base.

## Concorrência e duplicidade

A sequência é reservada numa transação, com bloqueio da combinação empresa, CNPJ emitente, modelo 55, série e ambiente. A chave natural única é CNPJ emitente, modelo, série, número e ambiente.

Emissões simultâneas recebem números diferentes. Troca de certificado não reinicia a série. Falha, rejeição ou resultado desconhecido não recicla o número. A posse exclusiva da tentativa impede que duas instâncias transmitam a mesma operação.

Duas solicitações de assinatura da mesma tentativa podem calcular o XML. A gravação é outra transação. Ela bloqueia a tentativa e a emissão com `UPDATE` da própria coluna e só então grava o XML assinado com `WHERE XmlAssinado IS NULL`, junto com a passagem da emissão para `Assinado` enquanto o estado ainda é `NumeroReservado`. A solicitação que não altera a linha devolve o XML já gravado. Falha antes do commit não persiste assinatura.

## Fases

1. Estrutura fiscal, modelagem e persistência básica, incluindo tentativa, número e bloqueio. Autorizada.
2. Montagem do XML não assinado. Concluída. XSD e assinatura não faziam parte desse corte.
3. Validação XSD, assinatura e persistência do XML assinado. Concluída neste corte, sem chamada à SEFAZ. A prova Linux da Unimake para abrir o PFX, usar a chave privada, assinar e validar o schema foi feita no Ubuntu 24.04 com o SDK 10.0.404.
4. Comunicação com a SEFAZ em homologação, já consultando chave quando a resposta for desconhecida. O fluxo está implementado e provado com canal falso. No Ubuntu, a SVRS autorizou a primeira NF-e 55 do Exímio em homologação: chave `15261126559902000156550020000000011592115529`, `cStat` 100, protocolo `315260000181300`, em 30/11/2026 17:47:10 no offset de Brasília. O retorno foi síncrono, lote `104`, com `nfeProc`. Recibo e consulta de chave não foram necessários nessa autorização. O TLS no Windows segue sem prova.
5. Recuperação completa, histórico e demais falhas operacionais.
6. DANFE.
7. Eventos fiscais.
8. Contingência.
9. Homologação completa.
10. Interface do emissor no Management, em fatias que acompanham os contratos já disponíveis na API.

A fase 5 aprofunda a recuperação, mas a persistência anterior ao envio e a consulta por chave entram antes da primeira transmissão. A interface consome somente a API central. Nenhuma regra fiscal nem operação de emissão fica no Management. Cada fase fiscal, ao definir modelo e contrato, considera a operação diária da tela antes de fechar o contrato. A interface pode ser entregue por etapas e não espera o fim das fases 4 a 9. As fases 4 a 10 continuam exigindo autorização própria.

## Estado implementado até a Fase 3

O módulo é `src/AcaiPos.NFe55`. A API persiste em `src/AcaiPos.Api/NFe55` e `NFe55Schema`. A biblioteca é `Unimake.DFe` `20261119.1651.11`, referenciada por esse módulo. `NfeCliente` não é base.

O tradutor escolhe o grupo de ICMS, PIS e COFINS a partir de `CadastroEmissaoNFe55`. O montador escreve o grupo recebido. O CRT 4 passa por `RegrasCrt4NFe55` antes dessa escolha. O tradutor não lê `Empresa`, loja, cliente nem produto.

O `cNF` nasce de gerador criptográfico, tem 8 dígitos e não é gerado de novo. São recusados `00000000`, oito dígitos iguais e o número da nota completado com zeros quando ele cabe em 8 dígitos.

A identificação do rascunho é o SHA-256 do comando fiscal normalizado e do contexto efetivo de montagem. Entram a vigência de IBS/CBS e de IS, a versão `4.00` escrita no XML e os literais deste corte. Série, número e `cNF` ficam fora: são a identidade do documento. Mudança capaz de alterar o XML muda essa identificação. Ela não é o hash do XML assinado. `dhEmi` entra com o offset original.

A substituição do rascunho é operação explícita. Só ocorre antes da transmissão e antes da assinatura. Conserva chave, `cNF` e `dhEmi`. Atualiza XML e identificação na mesma transação. Falha antes do commit não deixa alteração parcial.

O perfil deste corte é modelo 55, `tpImp` 1, `tpEmis` 1 e `finNFe` 1, sem `infNFeSupl`. `cEAN` e `cEANTrib` saem sempre: código ausente ou interno (EAN-13 com prefixo 20, EAN-8 com prefixo 2) vira `SEM GTIN`. ICMS-ST, IPI, finalidades de crédito e débito, DANFE Simplificado Tipo 2, documentos referenciados e a matriz completa de CFOP continuam fora.

IBS, CBS e IS não são o cálculo desses tributos. `PoliticaVigenciaReforma.Atual` nasce desligada. Fora de vigor, o grupo não sai no XML. Em vigor, o bloco só é escrito quando está completo para o schema: CST de 3 dígitos, classe de 6 dígitos e os valores do grupo. Completo, grava `IBSCBS` e, no IS, a tag `IS` antes dele. Incompleto falha. A NT 2025.002-RTC, regras W34-10 e W34-20, decide o total pela existência do grupo no item, não pelo valor. W34-20: havendo `IBSCBS` em ao menos um item, `IBSCBSTot` soma as bases e os valores já arredondados desses itens, inclusive zero. W34-10: sem `IBSCBS` em todos os itens, o total não sai. `vDif`, `vDevTrib`, `vCredPres` e `vCredPresCondSus` somam os campos correspondentes do item. Campo ausente entra como zero nessa soma; não é constante do montador. O cálculo desses tratamentos e os grupos do item continuam fora deste corte. Não há escolha de schema pela data de emissão. `vProd` não recebe esses tributos. No Windows, o fixture completo foi assinado e o XML passou em `nfe_v4.00.xsd`.

`TNFe` exige `ds:Signature`. O rascunho sem assinatura não passa nesse schema. A ordem implementada é assinar o rascunho já gravado e só então validar o documento assinado. O conjunto é `docs/ext/NFe/PL_010h_v1.03/NFe`, a partir de `nfe_v4.00.xsd`, incluindo `xmldsig-core-schema_v1.01.xsd`. Os XSD de evento não entram. O diretório usado em execução é `NFe55:SchemaNFe`. A assinatura usa `Unimake.Business.DFe.Security.AssinaturaDigital` sobre `infNFe`, atributo `Id`, algoritmo `Sha1`.

O XML assinado e o SHA-256 desses bytes ficam na tentativa. O rascunho não assinado permanece na emissão. Uma segunda assinatura da mesma identificação devolve o XML já gravado.

A custódia cifra o PFX e a senha com AES-GCM em `CertificadosNFe55`. O material começa com um byte de versão da chave, diferente de zero, seguido do nonce de 12 bytes, da tag de 16 e do texto cifrado. `AnelChavesCustodiaNFe55` guarda cada versão de 32 bytes e indica a versão atual. Material novo usa a versão atual. A abertura usa a versão gravada no próprio material. Rotação acrescenta a versão seguinte como atual e conserva as anteriores enquanto houver certificado cifrado com elas. Apagar uma versão ainda em uso torna esse certificado ilegível.

A chave não está no MySQL e não se recupera do texto cifrado. Perder o anel perde os certificados armazenados. O backup é o anel completo, no mesmo cofre dos outros segredos da API e separado do backup do banco. A recuperação é repor esse anel na configuração do processo, antes de abrir qualquer certificado. A chave, o PFX, a senha e a chave privada não entram em log. O certificado é aberto em memória com `EphemeralKeySet` e descartado ao final. Papel de administrador, auditoria, substituição, revogação e aviso de vencimento continuam para a fase da interface.

No Ubuntu 24.04.5 x64, WSL 2, com o SDK `10.0.404`, os seis testes de `AssinaturaRascunhoNFe55Tests` passaram. O PFX usado é o gerado pelo teste, aberto por bytes, com chave privada em memória. A assinatura e o schema, inclusive o fixture de IBS/CBS/IS, passaram com o certificado gerado pelo teste. O A1 real entrou só na consulta de status descrita na Fase 4, e essa consulta não homologa a comunicação.

## Estado implementado na Fase 4

A transmissão parte do XML assinado já gravado e só em homologação. O canal pede `indSinc=1`, com uma NF-e, pelo serviço de autorização da Unimake. O certificado segue em memória.

`103` grava o `nRec` e o `tMed` e deixa a tentativa em `AguardandoConfirmacao`. A consulta seguinte é `NFeRetAutorizacao`, e só depois do intervalo. `105` conserva o mesmo recibo e exige novo intervalo. `104` não é o resultado da nota: vale o `cStat` e o `nProt` do protocolo interno. `100` e `150` autorizam, com protocolo de 15 ou 17 posições. `110`, `301`, `302` e `303` denegam. As demais rejeições definitivas não devolvem o número.

Falha de comunicação sem recibo marca `Desconhecida`. A recuperação dessa situação é `NFeConsultaProtocolo` pela chave. Se já houver `nRec`, a falha de uma consulta de recibo não troca o caminho. `217` é registrado e a tentativa continua desconhecida. Este corte não retransmite por causa desse código.

O código de transmissão, recibo e consulta de chave está no repositório e foi exercido com canal falso. A primeira autorização real ocorreu no Ubuntu: `NFeAutorizacao` devolveu lote `104` e protocolo interno `100`, com `nProt` `315260000181300` e `nfeProc`. `NFeRetAutorizacao` e `NFeConsultaProtocolo` não foram chamados nessa nota, porque a resposta já era definitiva.

O TLS real também foi validado numa consulta de status. No Ubuntu 24.04.5, WSL 2, SDK `10.0.404`, o serviço `NFeStatusServico` de homologação foi chamado com o A1 real da empresa `26559902000156`, município Belém, UF PA. O PFX foi lido por bytes e a chave privada ficou efêmera, sem gravação em disco. A SVRS respondeu HTTP 200, `cStat` 107, serviço em operação, `tMed` 1, aplicação `SVRS202401251654`, em 30/11/2026 15:33:49 no offset de Brasília.

No Windows, a mesma consulta de status, com o mesmo certificado e a mesma chave efêmera, não completou o TLS. O Schannel recusou a credencial do cliente: a plataforma não suporta chave efêmera. A autorização no Ubuntu não fecha a prova no Windows.

## Riscos restantes

- A custódia central amplia o impacto de acesso indevido ao certificado, mesmo cifrado.
- Backup do MySQL conterá o PFX cifrado e precisará de proteção equivalente à dos segredos.
- Relógio divergente pode vencer a posse e permitir disputa entre instâncias.
- A SEFAZ pode autorizar sem que o protocolo local seja gravado; a consulta posterior é obrigatória.
- A primeira NF-e 55 foi autorizada em homologação no Ubuntu. No Windows, a chave efêmera impede o TLS do cliente. Recibo e consulta de chave ainda não foram exercitados contra a SEFAZ.
- Inutilização, EPEC e endpoints variam por UF e permanecem configuráveis.

## Resolução das decisões pendentes da Fase 0

### 1. Compatibilidade Linux

- Decisão recomendada: não assumir compatibilidade. Executar prova antes da implementação que dependa da biblioteca.
- Justificativa: o pacote está referenciado apenas pelo `NfeCliente`, em `net10.0`, sem evidência de execução Linux.
- Alternativas consideradas: restringir a API a Windows ou presumir compatibilidade pelo pacote ser .NET.
- Provas necessárias: carregar PFX por bytes, assinar `infNFe`, validar a assinatura, validar o XML no schema e realizar chamada TLS de homologação à SEFAZ.
- Critério de aprovação: sucesso nessas etapas em Linux, sem API exclusiva do Windows, sem gravar chave privada em disco e com execução pelo usuário do processo da API.
- Riscos: dependência nativa ausente, falha de chave privada ou divergência de canonicalização.
- Situação: abertura do PFX, chave privada, assinatura e schema comprovados no Ubuntu 24.04 com o SDK 10.0.404 e o certificado gerado pelo teste. O TLS real do `NFeStatusServico` de homologação respondeu no Ubuntu, com o A1 real da UF PA, `cStat` 107. A mesma chamada falhou no Windows porque a chave efêmera não serve ao TLS do cliente. A primeira autorização real, também no Ubuntu, devolveu `cStat` 100 e o protocolo `315260000181300`.

### 2. Armazenamento dos certificados

- Decisão recomendada: PFX cifrado em coluna MySQL, com chave de criptografia fora do banco.
- Justificativa: a infraestrutura atual tem MySQL e segredos de configuração. Não há volume protegido nem serviço próprio de custódia.
- Alternativa em volume protegido: reduz a exposição em um dump, mas exige backup independente e pode separar o arquivo da referência.
- Riscos: dumps e réplicas passam a conter material cifrado; perder o anel de chaves perde os certificados, porque o texto cifrado não permite recuperá-las.
- Situação: definida. O material guarda a versão da chave. O backup operacional é o anel completo, fora do MySQL e separado do backup do banco. A rotação conserva as versões que ainda decifram certificado.

### 3. Administração dos certificados

- Decisão recomendada: usar os papéis já existentes.
- Administrador: cadastra, substitui, revoga, consulta validade e consulta auditoria.
- Gerente: consulta validade e emite documentos, sem administrar o certificado.
- Operador e operador avançado: não acessam a administração dos certificados.
- Alternativa rejeitada: permitir que o gerente substitua o certificado.
- Riscos: ausência temporária de administrador impede a rotação.
- Situação: definida.

### 4. Política de séries e numeração

- Decisão recomendada: sequência independente para cada empresa, CNPJ emitente, modelo 55, série e ambiente.
- Restrições: a faixa de série do aplicativo do contribuinte com CNPJ permanece de 000 a 889. A troca de certificado não altera a sequência. Uma falha conserva o número até que consulta ou rejeição definitiva determine seu estado.
- Alternativa rejeitada: uma sequência única por empresa.
- Riscos: configuração incorreta de série pode produzir rejeição por faixa ou duplicidade.
- Situação: definida.

### 5. Hospedagem do Worker

- Decisão recomendada: iniciar no mesmo processo da API, com serviço e contratos separados dos controllers.
- Alternativa futura: executar a mesma biblioteca em processo separado, continuando com o mesmo MySQL.
- Condições para separar: fila persistentemente atrasada, necessidade de escalar transmissão sem escalar a API ou reinícios frequentes interrompendo o processamento.
- Riscos: reinício da API interrompe trabalho em andamento, mas a posse expirada permite retomada.
- Situação: definida.
