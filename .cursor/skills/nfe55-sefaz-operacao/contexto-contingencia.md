# Contexto de contingência NF-e 55

Fonte: `docs/ext/NFe/manuais/Anexo III - Manual de Contingência - NF-e.pdf`.

Documento: MOC 7.0, Anexo III, versão 7.00, novembro de 2020. Confirme disponibilidade, prazos e mapa SVC atuais.

## Modalidades históricas

- `tpEmis=1`: normal.
- `tpEmis=2`: FS-IA, legado condicionado a estoque antigo.
- `tpEmis=3`: SCAN, desativado.
- `tpEmis=4`: EPEC.
- `tpEmis=5`: FS-DA.
- `tpEmis=6`: SVC-AN.
- `tpEmis=7`: SVC-RS.
- `tpEmis=9`: offline da NFC-e e da NF-e 55 exclusivamente com DANFE Simplificado Tipo 2.

Não existe hierarquia obrigatória histórica entre modalidades. A estratégia do produto precisa respeitar disponibilidade e norma vigentes.

Para a NF-e 55 tradicional, `tpEmis=9` continua inválido. Não habilite a exceção sem `tpImp=6` e todas as condições da NT 2026.002/2026.003.

## FS-DA

- Exige formulário de segurança válido.
- Usa `tpEmis=5`, `dhCont` e `xJust`.
- Se uma emissão normal estiver pendente, a contingência deve usar novo número e, quando necessário, outra série.
- Imprima as vias e expressões exigidas.
- Após normalização, transmita no prazo legal vigente; a referência consolidada indica até 168 horas.

A numeração do formulário não é a série/número fiscal da NF-e.

## SVC

- Só use quando a SEFAZ de origem a ativar.
- Consulte status e exija serviço operacional conforme regra vigente.
- Use `tpEmis=6` ou `7`, `dhCont` e `xJust`.
- A autorização na SVC é conclusiva: não retransmita depois à SEFAZ de origem.
- Nem todos os eventos e serviços estão disponíveis na SVC.
- O autorizador SVC-AN/SVC-RS depende da UF e deve ser configurável.

## EPEC

- Use `tpEmis=4`, `dhCont` e `xJust`.
- Gere e assine o resumo com a mesma chave da NF-e posterior.
- Só imprima e circule após autorização do EPEC.
- Quando o serviço de origem voltar, transmita a NF-e correspondente e reconcilie o evento.
- EPEC não se aplica a PB e PR desde 01/10/2026.

EPEC não é um simples retry; mantenha estado e tarefas de regularização duráveis.

## Recuperação

- FS-IA, FS-DA e EPEC exigem transmissão/regularização posterior.
- SVC não deve ser retransmitida.
- Consulte notas normais pendentes.
- Cancele documento normal autorizado em duplicidade operacional quando juridicamente aplicável.
- Inutilize numeração não autorizada nem denegada quando exigido e quando o serviço existir na UF; AC, BA e SP o desativaram.
- Uma correção pós-contingência não pode alterar livremente partes, datas, quantidades ou valores tributários.

## Testes

- indisponibilidade antes e depois do envio normal;
- ativação e desativação da SVC;
- autorização e rejeição em cada modalidade suportada;
- impressão correta do DANFE em contingência;
- recuperação com nota normal pendente autorizada;
- EPEC autorizado sem transmissão posterior;
- bloqueio de EPEC em PB/PR;
- `tpEmis=9` aceito apenas no DANFE Simplificado Tipo 2;
- idempotência da tarefa de regularização;
- expiração de prazo e intervenção manual.
