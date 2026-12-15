# 🎧 CrateAgent

[![CI](https://github.com/AlessandraBatistaJ/crate-agent/actions/workflows/ci.yml/badge.svg)](https://github.com/AlessandraBatistaJ/crate-agent/actions/workflows/ci.yml)

Organizador de bibliotecas de música, feito em C# / .NET 8.
O projeto nasceu de um problema real: uma pasta de downloads do Bandcamp e de outras fontes, cheia de arquivos sem tags, com nomes sujos e códigos de selo misturados com o título.

> 🚧 **Em construção.** Organização, revisão, duplicatas, detector de BPM e curador de sets estão prontos e testados. O detector **assume que as faixas ficam entre 110 e 160 BPM** e ainda erra em alguns casos, e o curador monta um arco de BPM que **ainda não foi avaliado de ouvido** (veja abaixo). Um experimento com IA local (Ollama) existe, mas só **sugere**. O tom (Camelot) ainda vem de um CSV.

## Download (Windows)

A primeira versão executável está em **[Releases](https://github.com/AlessandraBatistaJ/crate-agent/releases)**: baixe o `.zip`, extraia e abra o `Iniciar_CrateAgent.bat`. O executável já inclui o .NET, mas foi **testado até agora só em um computador que já tinha o .NET instalado**. Essa versão (v0.1.0) é anterior à janela de BPM de 110–160 e ao curador em arco.

> ⚠️ O executável **não é assinado digitalmente**, então o Windows pode mostrar um aviso na primeira execução ("Mais informações" → "Executar assim mesmo"). Teste sempre em uma **cópia** da sua pasta de músicas.

![Testes passando](docs/images/testes.png)

## O que já funciona

- ✅ **Scanner** que lê as tags dos arquivos de áudio (TagLibSharp)
- ✅ **Fallback pelo nome do arquivo** quando as tags estão vazias (hífen, meia-risca e travessão como separadores)
- ✅ **Limpeza de nomes**: remove a palavra "Premiere", posição de vinil (`A1`), código de lançamento (`MR021`) e o canal que aparece antes de "Premiere"
- ✅ **Revisão automática**: artista ausente, título suspeito ou prefixo descartado vão para a pasta `_Revisar`
- ✅ **Revisão manual** no console: aprovar, corrigir (`Artista - Título`) ou pular cada faixa
- ✅ **Detecção de duplicatas** por hash do conteúdo (SHA-256). A cópia vai para `_Duplicadas`; nada é apagado
- ✅ **Dry-run**: mostra para onde cada arquivo iria, sem mover nada
- ✅ **Mover de verdade** com log em JSON e **desfazer** pelo log
- ✅ **Importação de BPM e tom** (notação Camelot) por CSV, com validação
- ✅ **Detector de BPM por código** (janela de 110 a 160 BPM), que salva o resultado em CSV (a origem do número fica na coluna `obs`) e mostra os melhores candidatos de cada faixa para diagnóstico
- ✅ **Curador de sets em arco**: sobe de um BPM inicial até o final pedido, com saltos limitados
- ✅ **Avaliador de gabarito**: compara o resultado do programa com nomes escritos à mão
- ✅ **CI** no GitHub Actions e **150 testes automatizados** com xUnit

## Como funciona

```
Pasta de músicas ─► Scanner ─► Limpeza ─► Revisão ─► Duplicatas ─► Plano (dry-run) ─► Mover (com log)
                                                                                           │
                                                                           Desfazer ◄──────┘

MP3 ─► Decodificador ─► Detector de BPM ─► CSV (bpm; origem) ─► Curador de sets (arco de BPM)
```

Faixas com dados confiáveis vão para `Artista Nome/Artista_Nome - Título_Nome.mp3`.
Faixas duvidosas vão para `_Revisar`, **mantendo o nome original**.

Exemplo real (46 faixas de uma pasta de teste). Depois da revisão manual de 7 faixas, o resultado foi 41 organizadas, 4 em revisão e 1 duplicata:

| Arquivo original | Destino |
|---|---|
| `MR036_Digital_Bonus_01_Human_Safari_-_Dorian.mp3` | `Human Safari/Human_Safari - Dorian.mp3` |
| `Premiere_Bailey_Ibbs_JKS_-_Rituals_SMILE006.mp3` | `Bailey Ibbs JKS/Bailey_Ibbs_JKS - Rituals_SMILE006.mp3` |
| `Night_Train.mp3` | `_Revisar/Night_Train.mp3` |
| `Isaiah_-_When_You_Touch_Me_..._Remix (1).mp3` | `_Duplicadas/...` |

## Menu

```
1 = Organizar | 2 = Desfazer | 3 = Avaliar gabarito | 4 = Importar BPM | 5 = Montar set
6 = Detectar BPM (medir) | 7 = Detectar BPM (salvar em CSV) | 8 = Diagnosticar BPM
```

A opção 5 aceita dois CSVs de BPM: o primeiro tem prioridade, e o segundo só preenche o que faltou.

## Decisões de projeto

- **O código só move o que tem certeza.** O resto vai para revisão, e quem decide é uma pessoa.
- **Ausência de informação não é um dado falso.** Por isso o BPM é `int?`, e não `int` com valor 0.
- **Nunca sobrescreve e nunca apaga arquivos.** Se o destino já existe, a faixa é ignorada. Duplicatas vão para uma pasta, e quem decide é você.
- **Tudo é reversível.** Cada movimentação é registrada em um log que permite desfazer.
- **Código de catálogo no título é mantido** (`Rituals_SMILE006`), porque carrega informação sobre o lançamento.
- **Prefixo descartado pede conferência.** Quando o programa remove o que vinha antes de "Premiere" (supondo que seja o canal), a faixa vai para revisão.
- **Dado ruim não vira dado falso.** O importador de BPM só aceita tons de `1A` a `12B`; qualquer outra coisa vira "sem informação".
- **Valor manual vale mais que valor detectado.** O CSV guarda a origem de cada BPM (`detectado`, `rekordbox`), e valores corrigidos à mão nunca são sobrescritos.
- **Medir antes de decidir.** Os critérios de aprovação e as previsões dos experimentos foram escritos antes de rodá-los, e um experimento que falhou foi revertido (veja abaixo).

## Medindo em vez de achar

Para saber se as regras funcionam, escrevi um **gabarito**: o nome final esperado de 45 arquivos de teste. O avaliador (opção 3) compara o programa com ele.

| Versão | Acertos |
|---|---|
| Parser inicial | 32/45 (71%) |
| Com regras para canal, vinil e código no início do artista | 44/45 (98%) |

⚠️ **Ressalva importante:** as regras foram escritas olhando essas mesmas 45 faixas, então os 98% são otimistas. A prova justa exige uma pasta nova, com arquivos que o código nunca viu.

## IA local: o que eu medi

Testei o `llama3.2` (rodando local, via Ollama) para sugerir artista e título:

- Em 5 faixas com nomes sujos, acertou 1. O modelo ignorou o separador ` - ` e quebrou nomes no meio.
- Em 4 faixas **sem artista**, acertou 2, **inventou um artista** (`Ariana Grande`, sem nenhuma base no nome do arquivo) e repetiu o título como artista em outra.

Por isso a IA **só sugere**, e uma camada de regras (`SuggestionGuard`) rejeita sugestões com palavras que não estão no nome do arquivo, artista igual ao título ou título com separador. Nesses 4 casos, o guarda barrou as 2 sugestões erradas.
Conclusão atual: para extrair artista e título do nome do arquivo, regras funcionam melhor que um modelo pequeno. A IA fica reservada para tarefas em que regra não alcança, como interpretar pedidos de set em linguagem natural.

## Detecção de BPM

O BPM pode ser detectado por código: um filtro deixa só os graves (onde o bumbo mora), o programa mede os picos de energia e testa cada BPM de uma janela para ver qual encaixa melhor nos picos. A janela original ia de 90 a 180 BPM; hoje é de **110 a 160 BPM** (veja "Janela da biblioteca").

### Primeiras medições (janela de 90 a 180 BPM)

Referências externas (site de análise e Rekordbox), **sem ajuste do algoritmo entre elas**:

| Medição | Referência | Faixas | Dentro de ±1 BPM |
|---|---|---|---|
| 1 | Site de análise | 10 (137–146 BPM) | 9/10 |
| 2 | Rekordbox | 10 (128–145 BPM), pasta que o código nunca tinha visto | 10/10 |
| 3 | Rekordbox | 10 sorteadas entre 31 faixas de aparência normal | 10/10 |

Rodando o detector nas 111 faixas das duas pastas, 5 saíram com valores fora de 110–160 BPM. Conferidas no Rekordbox, **as 5 estavam erradas** (e 1 faixa dentro da janela também, a `SAN`). Em 3 delas, o detector achou **2/3 do andamento real**, e nas 3 o andamento certo estava entre os candidatos, em 2º lugar.

### Sinalizador de BPM ambíguo (testado e não adotado)

**Hipótese:** se o 2º candidato tem pelo menos 85% da pontuação do vencedor, o BPM é ambíguo e a faixa deve ser conferida.
**Critérios, definidos antes de rodar:** marcar 25% ou menos das faixas; metade ou mais das marcadas realmente erradas; no máximo 1 erro em 10 faixas não marcadas, sorteadas.

| Critério | Resultado (77 faixas, Rekordbox como referência) |
|---|---|
| Faixas marcadas | 6 de 77 (8%) ✅ |
| Marcadas realmente erradas | 1 de 6 (17%) ❌ |
| Erros em 10 não marcadas sorteadas | 0 ✅ |

**Não adotado.** O código foi revertido, e o experimento continua no histórico do Git.

### Janela da biblioteca (110 a 160 BPM)

Como as faixas erradas tinham valores fora de 110–160, a janela de busca foi restringida a esse intervalo. Isso é uma **suposição sobre a minha biblioteca** (house, techno e breaks), e não uma descoberta sobre ritmos. A janela só remove candidatos, então qualquer faixa cujo vencedor já estava dentro dela não muda.

As previsões foram escritas antes de rodar e **todas se confirmaram**:

| Faixa | Antes (90–180) | Depois (110–160) | Rekordbox |
|---|---|---|---|
| Cirkle - Silent Rage | 92,7 | 138,8 | 139 ✅ |
| Bailey Ibbs JKS - Rituals | 96,8 | 145,1 | 145 ✅ |
| Contamination | 95,2 | 142,8 | 142 ✅ |
| Side To Side | 162,2 | 152,9 | 153 ✅ |
| The Self (Intro) | 176,4 | 132,6 | 136 ❌ |
| SAN | 136,4 | 136,4 | 140 ❌ |

Nas 51 faixas conferidas, os acertos passaram de **45 para 49**, sem nenhuma regressão e sem nenhuma mudança além das previstas.

⚠️ **Ressalvas:**
- A janela foi escolhida olhando as mesmas 5 faixas que ela corrige. **Isso não é prova independente.** A prova é uma pasta nova, com outros estilos, ainda não feita.
- **Faixas realmente fora de 110–160 BPM** (por exemplo drum and bass) vão sair erradas **sem aviso**.
- As 51 faixas não são uma amostra aleatória: 10 + 10 + 10 foram sorteadas, e as outras foram conferidas por parecerem estranhas ou por terem sido marcadas.
- **Duas continuam erradas:** a `SAN` (vizinho próximo a 3,6 BPM) e a `The Self` (os 5 melhores candidatos ficaram entre 95% e 100%, sem pulso claro).
- Todas as faixas são de música eletrônica com bumbo marcado, e as referências são outras ferramentas de detecção. Faixas lentas e outros gêneros não foram testados.

## Curador de sets (arco de BPM, sem IA)

Dado um BPM inicial, um BPM final e um número de faixas, o curador monta um **arco** que chega ao BPM final:

1. cada posição do set recebe um BPM ideal, em uma **rampa reta** do início ao fim;
2. entre todos os sets possíveis, a **programação dinâmica** escolhe o que fica mais perto da rampa, e assim não gasta as faixas subindo devagar demais;
3. o BPM nunca cai, e o salto entre faixas é de no máximo 4 BPM;
4. o **tom** entra como desempate na roda Camelot: um tom incompatível custa o equivalente a 3 BPM de desvio, e um tom desconhecido, 1 (**pesos arbitrários**, ainda sem teste de ouvido);
5. se não existir uma sequência do tamanho pedido, o set sai **menor** e o programa avisa, em vez de forçar um salto ruim.

**Antes** o curador só ordenava do mais baixo para o mais alto: pedindo 133 a 150 BPM com 12 faixas, o set terminava em 138.

As previsões foram escritas antes de rodar, a partir de uma versão do algoritmo em Python com os BPMs reais da biblioteca:

| Pedido | Pasta | Antes | Depois |
|---|---|---|---|
| 133 → 150, 12 faixas | 66 faixas | termina em 138 | 133 → 150, igual à previsão |
| 133 → 150, 20 faixas | 66 faixas | termina em 139 | 133 → 150, igual à previsão |
| 133 → 152, 12 faixas | 45 faixas | termina em 140 | 134 → 152, igual ao algoritmo em Python |

Nas três, o BPM nunca cai, nenhum salto passa de 4 e nenhuma faixa se repete.

⚠️ **O que isso não prova:**
- **Se o set soa bem.** Isso só se avalia ouvindo, e ainda não foi feito.
- **A harmonia quase não entra:** quase todos os tons estão em branco, então o set decide praticamente só por BPM.
- **O maior salto fica no fim** (+4 nas três corridas), porque a biblioteca é esparsa no topo (não há faixas entre 147 e 149, nem entre 149 e 151). Pode soar abrupto.
- **A rampa reta é uma escolha minha.** Sets reais costumam ter platôs e subidas em degraus.
- O set é tão confiável quanto o BPM que recebe: das 111 faixas, 51 foram conferidas no Rekordbox ou em site.

## Limitações conhecidas

- A regra que trata o texto antes de "Premiere" como canal também remove artistas legítimos nessa posição. Exemplo real: em `SIAH Premiere bmod`, o `SIAH` faz parte do nome. Por isso essas faixas vão para revisão, e a pessoa corrige.
- Duplicatas só são detectadas quando os arquivos são **idênticos byte a byte**. A mesma música em dois formatos ou bitrates não é reconhecida.
- O `Program.cs` (a interface de console) não tem testes automatizados. Um bug real passou despercebido por isso: um trecho foi perdido ao colar código e as duplicatas deixaram de ser tratadas, e só uma execução manual mostrou.
- A leitura de MP3 (`Mp3Decoder`) também não tem teste automatizado, e a detecção de BPM só funciona com MP3.
- **O BPM detectado pode estar errado sem nenhum aviso.** Das 51 faixas conferidas, 2 continuam erradas com a janela atual. Valores errados conhecidos foram corrigidos à mão no CSV.
- A janela de 110 a 160 BPM é fixa no código (`BpmWindow`) e não foi validada em pasta independente.
- Os CSVs de BPM são indexados pelo **nome do arquivo**. Dois arquivos com o mesmo nome em pastas diferentes colidem.
- O **tom (Camelot) ainda vem de um CSV** preenchido à mão. Sem ele, o curador decide só por BPM.
- As decisões da revisão manual **não são salvas** entre execuções. Persistência com SQLite está no roadmap.
- O curador não considera energia, gênero nem duração em minutos (só o número de faixas).
- O avaliador de nomes usa arquivos que também serviram para criar as regras (veja a ressalva acima).

## Stack

C# · .NET 8 · xUnit · TagLibSharp · NLayer · System.Text.Json · GitHub Actions · Ollama (experimental)

## Estrutura

```
CrateAgent.Core    → modelos e serviços (a lógica)
CrateAgent.Cli     → interface de console
CrateAgent.Tests   → testes automatizados
```

Principais serviços: `LibraryScanner`, `FileNameParser`, `NameCleaner`, `TrackReviewer`, `ManualReview`, `DuplicateDetector`, `LibraryOrganizer`, `LibraryMover`, `FileNameFormatter`, `BpmCsvImporter`, `BpmCsvWriter`, `SetCurator`, `BpmDetector`, `BpmWindow`, `Mp3Decoder`, `OllamaTrackSuggester`, `SuggestionGuard` e `GabaritoEvaluator`.

## Como rodar

```bash
git clone https://github.com/AlessandraBatistaJ/crate-agent.git
cd crate-agent
dotnet run --project CrateAgent.Cli
```

> ⚠️ Teste sempre em uma **cópia** da sua pasta de músicas. A IA é opcional e exige o Ollama instalado.

## Roadmap

- [x] Scanner, limpeza e revisão (automática e manual)
- [x] Dry-run, mover e desfazer
- [x] Gabarito e avaliador
- [x] Experimento com IA local, com validação por regras
- [x] Detecção de duplicatas por hash
- [x] CI com GitHub Actions
- [x] Importação de BPM e tom por CSV
- [x] Detector de BPM por código, com salvamento em CSV
- [x] Medições do detector com referência externa e diagnóstico dos erros
- [x] Sinalizador de BPM ambíguo (testado, não adotado, revertido)
- [x] Janela do detector restringida a 110–160 BPM (45 → 49 acertos em 51 faixas)
- [x] Curador de sets em arco: sobe até o BPM final pedido
- [x] Executável publicado em Releases (v0.1.0, pré-lançamento)
- [ ] Avaliar o set de ouvido e ajustar o limite de salto e os pesos de tom
- [ ] Testar o executável em um computador sem o .NET, e publicar uma versão com a janela e o arco
- [ ] Validar a janela de BPM em uma pasta nova, com outros estilos
- [ ] Janela de BPM configurável, para faixas fora de 110–160
- [ ] Set por duração em minutos
- [ ] Pedido de set em linguagem natural (IA interpreta, código monta e valida)
- [ ] Detecção de tom
- [ ] Indexar os CSVs pelo caminho relativo, e não pelo nome do arquivo
- [ ] Persistência com SQLite
- [ ] Limpeza opcional de duplicatas (com conferência e envio à Lixeira)

## Licença

MIT