# Contexto fiscal consolidado

## Arquitetura e domínio

- Uma instalação de `AcaiPos.Api` representa uma empresa.
- CRT, PIS e COFINS são configurações fiscais da empresa e descem no catálogo para o SQLite do caixa.
- CRT 1 e 4 usam CSOSN. CRT 2 e 3 usam CST de ICMS.
- Produto mantém CSOSN e também `IcmsCst`/`AliquotaIcms`.
- Para o recorte atual de NFC-e, regime normal aceita CST 00 e 40:
  - 00: `ICMS00`, modalidade da base 3, com base, alíquota e valor;
  - 40: `ICMS40`, sem base nem valor.
- PIS/COFINS no regime normal:
  - CST 01 usa a alíquota da configuração fiscal;
  - CST 04 a 09 usa grupo sem valor;
  - demais códigos bloqueiam a emissão.
- A base dos tributos é o valor do item após desconto e acréscimo.
- O valor cobrado, `vNF` e pagamento não mudam por causa do destaque de ICMS, PIS ou COFINS: esses tributos estão dentro do preço.

## RTC já adotada no projeto

- IBS/CBS são destacados em documentos de 2026 com alíquotas de teste:
  - IBS UF: 0,10%;
  - IBS Município: 0%;
  - CBS: 0,90%.
- Para 2027/2028, o código não inventa a alíquota de CBS: permanece bloqueada até percentual oficial.
- Não incluir IBS/CBS no valor cobrado como acréscimo adicional.
- Não emitir ICMS previsto na NFC-e.
- Unimake.DFe foi atualizado para `20261119.1651.11` para suportar a NT 2026.008.

## NT 2026.008 — valor líquido

Fonte vigente na data-base: `docs/ext/NFe/normativos/NT-2026.008-v1.01-Valor-Liquido.pdf`, outubro de 2026. A versão 1.01 substitui a 1.00.

Pontos normativos:

- `vUnComLiq`: valor líquido unitário sem tributos.
- `vProdLiq`: valor líquido total do item sem tributos.
- `vProdLiqTot`: soma dos valores líquidos dos itens.
- A introdução da v1.01 orienta `vProd` sem IBS, CBS e IS, `vItem` com todos os tributos e `vNFTot` como soma de `vItem`.
- A frase de que IBS, CBS e IS comporiam `vProd` a partir de 2027 aparece em vermelho e riscada no PDF oficial. Ela é texto removido pela revisão, embora extratores de PDF a reproduzam sem essa formatação.
- As indicações de que `vProd` já conteria `vIBS`, `vCBS` e `vIS` também estão riscadas em VB01-10/VB01-20; as parcelas separadas são a redação vigente.
- A regra VB01-10 tem exceção explícita para 2025 e 2026: não somar IBS, CBS, IS e totais monofásicos ao `vItem`.
- A obrigatoriedade geral de `vProdLiq` e as conferências VB01-10/VB01-20 permanecem com implementação futura.
- O PDF v1.01 registra produção em 16/11/2026, mas o aviso oficial SVRS de 12/11/2026 posterga a implantação para 14/12/2026.

Para emissões de 2026, a exceção temporal específica prevalece sobre a descrição geral: `vProd` fica sem IBS/CBS/IS e `vItem` não soma separadamente os tributos abrangidos pela exceção. Para 2027 em diante, a redação vigente mantém `vProd` sem esses tributos e os acrescenta separadamente em `vItem`; não ative as rejeições VB01/W60 antes de cronograma oficial.

Mantenha `vNF` e `vNFTot` distintos. Não derive `vProdLiq` por simples subtração sem regra fiscal que determine todas as parcelas.

Estado observado numa NFC-e de homologação em novembro de 2026:

- preço e pagamento: R$ 119,00;
- IBS: R$ 0,12;
- CBS: R$ 1,07;
- os destaques não aumentaram o pagamento do consumidor, o que é correto para 2026;
- o código montava `vItem` e `vNFTot` somando IBS/CBS (R$ 120,19), embora a exceção de 2026 da VB01-10 diga para não somar. A SEFAZ aceitou porque a validação estava marcada como futura. Trate isso como divergência conhecida, não como precedente normativo.

## RTC vigente e em implantação

- NT 2025.002 v1.53: núcleo RTC em produção desde 16/11/2026, com regras ainda futuras.
- NT 2026.005 v1.00: Simples Nacional programado para 14/12/2026; evento 412140 futuro.
- NT 2026.006 v1.01: vínculo de pagamento programado para 14/12/2026; sem obrigatoriedade em 2026.
- NT 2026.007 v1.11: contribuinte exclusivo IBS/CBS sem IE, em produção desde 16/11/2026.
- NT 2026.008 v1.01: valor líquido programado para 14/12/2026.

Schema publicado não antecipa vigência. Consulte `vigencia-2026.md`.

## Pagamento antecipado

- `ICMSPrevistoPagtoAntecip` é exclusivo de cenários específicos do modelo 55:
  - `tpNFDebito=06`; ou
  - `tpOperGov=4`.
- Modelo 65 rejeita esse grupo.
- Regra de obrigatoriedade NB01-30:
  - homologação: 01/02/2027;
  - produção: 01/03/2027.
- Não emitir o grupo fora das condições normativas.

## Relação com o código existente

O código de NFC-e serve apenas como evidência do estado fiscal já tratado pelo produto. Não é ponto de partida arquitetural nem fonte reutilizável para o emissor NF-e 55.

- Não reutilize `NfceDocumento`, `PedidoNfce`, `NfceService`, `ClienteNfe` ou contratos equivalentes.
- Não crie dependência do novo subsistema com `NfeCliente`.
- Quando comparar uma regra com a NFC-e, documente a diferença e implemente-a no domínio próprio do modelo 55.
- `docs/fluxos/05-entrada-nfe.md` descreve recebimento de compra, não emissão.

Antes de transportar qualquer regra fiscal, confirme modelo, finalidade, destinatário, transporte, cobrança, duplicatas, pagamento antecipado, eventos e vigência próprios do modelo 55.

