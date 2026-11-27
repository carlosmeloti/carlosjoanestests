---
name: Colunas da etiqueta
overview: A fileira passa a ter o número de colunas escolhido no modelo. Se a soma das etiquetas e do vão entre elas não couber na largura do papel, a tela avisa e não recusa. Na prévia, a face fica cinza-clara e o papel e os vãos ficam brancos.
todos:
  - id: dominio-colunas
    content: Aceitar 1 a 8 colunas e o vão horizontal, centralizar a fileira, avisar sem recusar quando não cabe, teto do papel em 220 mm, testes
    status: completed
  - id: api-colunas
    content: Gravar e devolver colunas e vão; o teste deixa de esperar recusa para 3 colunas
    status: completed
  - id: previa-impressao
    content: Prévia com face cinza-clara e vãos brancos; impressão encaixa a quantidade na fileira
    status: completed
  - id: tela-doc
    content: Campos de colunas e vão, aviso na tela e frase em docs/fluxos/06-etiquetas.md
    status: completed
isProject: false
---

# Colunas na mesma linha

A grade já calcula a fileira em [`GradeEtiqueta.Encaixar`](src/AcaiPos.Domain/Etiquetas/GradeEtiqueta.cs): origem X da coluna é `coluna × (largura da face + vão)`. O corte atual recusa isso em `ExigirMidiaDesteCorte` (`colunas != 1`). A impressão em [`ImpressoraEtiqueta`](src/AcaiPos.Management/Printing/ImpressoraEtiqueta.cs) também força 1 coluna. A prévia em [`DesenhoEtiqueta.Png`](src/AcaiPos.Management/Printing/DesenhoEtiqueta.cs) pinta o papel de cinza e a face de branco.

```mermaid
flowchart LR
    papel[LarguraDoPapel]
    fileira["colunas x face + vaos"]
    papel --> cabe{fileira cabe}
    fileira --> cabe
    cabe -->|sim| desenha[Fileira centralizada no papel]
    cabe -->|nao| aviso[Aviso na tela e desenho mesmo assim]
```

## Modelo

- Colunas de 1 a 8. O vão entre colunas, já gravado em `EspacoEntreColunasMm`, fica editável de 0 a 40 mm, uma casa, padrão 0. A quantidade continua gerando as linhas: 5 etiquetas com 2 colunas saem em 3 fileiras, a última com uma face.
- `Linhas` do modelo permanece 1. O número de fileiras não é fixo; vem da quantidade na impressão.
- Largura da fileira = `colunas × face + (colunas − 1) × vão`. A posição esquerda, centro ou direita desloca a fileira inteira dentro do papel, não cada face. Papel 0 continua significando página na largura da fileira, sem sobra para centralizar.
- O teto da largura do papel sobe de 120 para 220 mm. Quatro colunas de 40 mm somam 160 mm e o teto atual tornaria essa fileira impossível.
- Incompatível não recusa gravação nem impressão, no mesmo espírito do aviso do código de barras. `CabeNoPapel` devolve falso quando o papel é maior que zero e a fileira é mais larga que ele. Exemplo do aviso: três colunas de 40 mm com vão 0 somam 120 mm e não cabem em 110 mm. Papel 0 não gera aviso.
- O teste de domínio que espera a recusa de 3 colunas passa a cobrir `CabeNoPapel` (40 mm × 3 em papel de 110 mm não cabe; 40 mm × 2 em 80 mm cabe). O teste da API que hoje exige HTTP 400 para 3 colunas passa a gravar e ler de volta 2 colunas com vão. `Linhas` diferente de 1 continua recusa.

## Tela e prévia

- No bloco do modelo, ao lado da largura do papel: campo Colunas e campo Espaço entre colunas (mm). O aviso aparece junto da prévia, em cor de alerta.
- [`DesenhoEtiqueta.Png`](src/AcaiPos.Management/Printing/DesenhoEtiqueta.cs): fundo branco (papel, margem e vãos). Cada face em cinza-claro (`#E8EAED`), com os blocos desenhados por cima. A prévia mostra a fileira completa. Se o espaço até a próxima for maior que zero, mostra também uma segunda fileira, para o vão vertical aparecer branco entre as faces cinzas.
- A impressão não pinta o cinza. Ela só posiciona as faces. A tira continua um único avanço, com o vão vertical entre fileiras desenhadas, porque a TM-T20X ignora branco no fim da página. O corte de página longo passa a contar fileiras, não faces soltas: cada página leva `fileiras × colunas` etiquetas.

## Documento

- Atualizar o parágrafo de mídia em [`docs/fluxos/06-etiquetas.md`](docs/fluxos/06-etiquetas.md): a coluna é a quantidade de faces na mesma linha; o aviso de papel estreito não impede gravar.