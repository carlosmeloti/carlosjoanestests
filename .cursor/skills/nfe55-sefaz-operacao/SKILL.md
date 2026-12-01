---
name: nfe55-sefaz-operacao
description: Orienta autorização, consultas, protocolos, eventos, numeração, idempotência e contingência da NF-e modelo 55 no Management. Use ao desenvolver ou revisar comunicação com SEFAZ, estados fiscais, retries, SVC, EPEC, FS-DA, cancelamento ou inutilização.
---

# Operação SEFAZ da NF-e 55

## Leitura obrigatória

1. Leia a skill `nfe-modelo-55`.
2. Leia [contexto-operacional.md](contexto-operacional.md) e [contexto-contingencia.md](contexto-contingencia.md).
3. Confirme endpoints, serviços, prazos e disponibilidade em fonte oficial atual da UF.

## Regras de projeto

- Separe validação, reserva de número, assinatura, envio, consulta e persistência.
- Reserve numeração apenas após validações locais que independem do número.
- Persista a tentativa antes do envio e associe toda resposta ao XML exato transmitido.
- Timeout não significa rejeição; consulte situação ou recibo antes de reenviar.
- Não reutilize número cuja situação fiscal seja desconhecida.
- Use idempotência e backoff para evitar duplicidade e consumo indevido.
- Modele denegação, rejeição, pendência, contingência, cancelamento e inutilização como estados distintos.
- Não marque como autorizado sem protocolo correspondente.
- Suporte protocolo com 15 ou 17 posições e código de status com 3 ou 4.
- Priorize autorização síncrona; `indSinc=0` tem rejeição programada para 05/04/2027.
- Parametrize a inutilização por UF; AC, BA e SP desativaram o serviço.
- Não presuma que serviços e eventos históricos ainda estejam disponíveis.

## Contingência

Trate cada modalidade como fluxo fiscal próprio. SVC é conclusiva; EPEC e FS-DA exigem reconciliação posterior. `tpEmis=9` é vedado na NF-e 55 tradicional e só é permitido no fluxo especial de DANFE Simplificado Tipo 2.

## Testes mínimos

- autorização síncrona e assíncrona;
- lote recebido, em processamento, processado e não localizado;
- timeout antes e depois da recepção;
- duplicidade e consulta de protocolo;
- rejeição, denegação e autorização fora de prazo;
- certificado inválido e serviço indisponível;
- numeração concorrente;
- SVC, EPEC e FS-DA com pós-contingência;
- cancelamento, inutilização e demais eventos implementados.
