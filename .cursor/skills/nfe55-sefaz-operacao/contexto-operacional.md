# Contexto operacional SEFAZ

Fontes locais:

- `docs/ext/NFe/normativos/MOC-7.0-Visao-Geral.pdf`;
- `docs/ext/NFe/normativos/NT-2023.002-v1.02-Fim-Assincrona-Inutilizacao.pdf`;
- `docs/ext/NFe/normativos/NT-2025.002-v1.53-RTC.pdf`;
- pacotes em `docs/ext/NFe/pacotes-oficiais/`.

O MOC é a base de 2020, complementada pelas NTs. Endpoints, disponibilidade e regras por UF devem ser consultados no portal na data da operação.

## Pipeline durável

1. montar rascunho;
2. validar domínio e regras fiscais;
3. reservar empresa/modelo/série/número/ambiente transacionalmente;
4. formar chave e `Id`;
5. serializar e assinar;
6. persistir o XML exato e a tentativa;
7. transmitir;
8. persistir resposta ou marcar situação desconhecida;
9. consultar recibo/protocolo quando necessário;
10. persistir protocolo e documento processado;
11. gerar DANFE a partir do XML autorizado.

O ponto exato de reserva deve ser definido na arquitetura, mas erros determinísticos precisam ser barrados antes do consumo.

## Estados e respostas

Não colapse:

- rejeitado: documento não autorizado e corrigível;
- denegado: numeração não pode ser reutilizada;
- pendente/em processamento: aguarda consulta;
- resposta desconhecida: comunicação falhou após possível recepção;
- autorizado: exige protocolo;
- cancelado: evento posterior à autorização;
- inutilizado: número sem documento autorizado/denegado.

Códigos históricos úteis para testes incluem 100, 103, 104, 105, 106, 110, 120, 124, 128, 135 e 150. `120` é autorização com alerta no recorte da NT 2026.002; não trate como rejeição. Consulte o catálogo vigente.

`nProt` aceita 15 ou 17 posições e `cStat`, 3 ou 4. Armazene ambos como texto e preserve zeros e conteúdo integral.

## Lotes e mensagens

O MOC histórico define limite de mensagem de 500 KB. Em 29/11/2026, autorização assíncrona ainda existe para NF-e 55, mas a NT 2023.002 v1.02 programou rejeição de `indSinc=0` em produção para 05/04/2027.

A arquitetura nova deve convergir para autorização síncrona e uma NF-e por solicitação. Mantenha consulta de recibo para histórico/transição e consulta por chave para timeout de resposta.

Antes de implementar:

- confirme limites atuais;
- confirme o cronograma síncrono e a política transitória;
- confirme URLs, versões, TLS e serviços;
- confirme o conjunto completo de schemas usado pela Unimake.DFe.

O serviço de inutilização foi desativado em AC, BA e SP em 11/11/2026; nas demais UFs continua aplicável conforme regra local. O fluxo deve suportar HTTP 404/rejeição 998 sem interpretar isso como falha transitória.

## Eventos

O PL_010h inclui apenas detalhes de:

- `110001`: cancelamento de evento;
- `110300`: vinculação de pagamento;
- `412140`: tributação do Simples Nacional.

Os pacotes completos de cancelamento (`110111`), Carta de Correção (`110110`), EPEC (`110140`), eventos RTC e distribuição DF-e estão arquivados separadamente em `docs/ext/NFe/pacotes-oficiais/`. Cada evento ainda exige sua NT, prazo, autor e regras de negócio.

A manifestação do destinatário da NF-e 55 usa a NT 2020.001 v1.60. Não a aplique à NFC-e 65.

## Segurança e rastreabilidade

- PFX e senha permanecem na máquina.
- Não grave segredo em log ou payload central.
- Registre hash, timestamps, ambiente, endpoint lógico, tentativa, status e protocolo.
- Preserve o XML assinado e as respostas de forma imutável.
- Sincronize o relógio da estação.
- Separe homologação e produção em numeração, configuração e credenciais.
