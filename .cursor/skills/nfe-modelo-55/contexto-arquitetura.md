# Contexto arquitetural do emissor NF-e 55

Fonte principal: `docs/ext/NFe/ARQUITETURA_NFE55.md`. A especificação funcional continua em `docs/ext/NFe/NFE_Modelo55_SPEC.md`.

## Decisões vigentes

- A API central executa numeração, XML, assinatura, SEFAZ, eventos e custódia do A1. O Management apenas consome a API.
- Não reutiliza arquitetura, serviços, classes de negócio nem fluxos operacionais do emissor NFC-e do PDV.
- `NfeCliente`, `DocumentoFiscal`, `NfceDocumento`, `PedidoNfce`, `ClienteNfe` e o ciclo offline do caixa não são base do novo módulo.
- A Unimake.DFe é a biblioteca fiscal comum, não uma autorização para acoplar os emissores. A abertura do PFX, a assinatura e o schema já foram provados no Ubuntu 24.04 com o certificado gerado pelo teste.
- O emissor NFC-e do PDV permanece intacto e o PFX da NFC-e continua no caixa.
- O A1 da NF-e 55 fica cifrado no MySQL central. A chave de criptografia fica fora do banco.
- Toda consulta fiscal filtra empresa, CNPJ emitente e ambiente.

## Fronteiras

O subsistema deve separar:

1. domínio e montagem da NF-e 55;
2. determinação tributária;
3. validações de negócio e XSD;
4. numeração e séries;
5. assinatura;
6. comunicação e reconciliação com a SEFAZ;
7. persistência de XML, respostas e protocolos;
8. DANFE;
9. eventos;
10. contingência.

Recebimento de XML de compra (`docs/fluxos/05-entrada-nfe.md`) e emissão de NF-e são fluxos distintos. Não compartilhe entidades apenas porque ambos usam o modelo 55.

## Estado mínimo a modelar

A tentativa persiste os estados não transmitida, em processamento, transmitida aguardando confirmação, autorizada, rejeitada e resultado desconhecido. O documento percorre rascunho, número reservado, assinado, autorizado, rejeitado, denegado, contingência, cancelado e inutilizado.

Uma falha após o envio não prova rejeição. Trate resposta desconhecida como pendência a reconciliar por consulta; nunca recicle automaticamente o número.

## Impactos normativos na arquitetura

- Identificadores CNPJ e chave devem ser texto e aceitar conteúdo alfanumérico.
- Protocolos devem aceitar 15 ou 17 posições; códigos de status, 3 ou 4.
- Autorização síncrona deve ser o caminho principal antes da rejeição de `indSinc=0` em 05/04/2027.
- Endpoints, SVC, EPEC e inutilização variam por UF e data; não codifique uma matriz fixa no domínio.
- DANFE tradicional, DANFE RTC e DANFE Simplificado Tipo 2 são variantes explícitas, não um único template condicional improvisado.
- Regras com vigência futura exigem configuração versionada por ambiente e data.
- Eventos usam pacotes e máquinas de estado próprios; não os modele como alteração direta do XML autorizado.

## O que já existe

As decisões da Fase 0 estão em `docs/ext/NFe/ARQUITETURA_NFE55.md`, na seção "Estado implementado até a Fase 3". O código que as cumpre está em `src/AcaiPos.NFe55` e `src/AcaiPos.Api/NFe55`.

- Numeração, tentativa e bloqueio.
- Comando com coleção de itens, tradutor que escolhe o grupo fiscal e montador que só escreve o grupo recebido.
- `cNF` criptográfico, estável, e chave com DV para CNPJ numérico e alfanumérico.
- Identificação SHA-256 do comando normalizado mais o contexto de montagem, com o offset original de `dhEmi`.
- Custódia mínima do A1: PFX cifrado no MySQL e chave fora do banco.
- Assinatura do rascunho, validação do XML assinado no PL_010h v1.03 e persistência desse XML na tentativa.
- Transmissão em homologação do XML já assinado, com `indSinc=1`. `103` e `105` seguem pelo recibo, com intervalo `tMed`. `104` usa o protocolo interno. A consulta pela chave recupera só a falha de comunicação sem `nRec`. `217` não retransmite.

A primeira NF-e 55 do Exímio foi autorizada pela SEFAZ em homologação no Ubuntu, com `cStat` 100 e protocolo `315260000181300`. O TLS real do `NFeStatusServico` já respondeu `cStat` 107 no Ubuntu, com o A1 real da SVRS/PA, e falhou no Windows porque a chave efêmera não completa o TLS do cliente. Recibo e consulta de chave ainda não foram chamados na SEFAZ. As Fases 5 a 10 continuam exigindo autorização própria. DANFE, eventos, contingência e a interface do Management não estão autorizados por este estado.
