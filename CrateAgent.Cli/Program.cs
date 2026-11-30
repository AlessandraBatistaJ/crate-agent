using System.Text;
using CrateAgent.Core.Models;
using CrateAgent.Core.Services;

Console.OutputEncoding = Encoding.UTF8;

// ===== Menu =====
Console.Write("1 = Organizar | 2 = Desfazer | 3 = Avaliar gabarito | 4 = Importar BPM | 5 = Montar set | 6 = Detectar BPM (medir) | 7 = Detectar BPM (salvar em CSV) | 8 = Diagnosticar BPM: ");
var opcao = Console.ReadLine()?.Trim();

if (opcao == "2")
{
    Console.Write("Caminho do arquivo de log: ");
    var logDesfazer = Console.ReadLine()?.Trim('"', ' ');

    if (string.IsNullOrWhiteSpace(logDesfazer) || !File.Exists(logDesfazer))
    {
        Console.WriteLine("Log não encontrado.");
        return;
    }

    var desfeito = LibraryMover.Undo(logDesfazer);
    Console.WriteLine($"{desfeito.Count} arquivos restaurados, {desfeito.Skipped.Count} ignorados.");
    return;
}

// ===== Escanear a pasta de músicas =====
Console.Write("Digite o caminho da pasta de músicas: ");
var folder = Console.ReadLine()?.Trim('"', ' ');

if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
{
    Console.WriteLine("Pasta não encontrada.");
    return;
}

var scanner = new LibraryScanner();
var tracks = scanner.Scan(folder).ToList();

// ===== Avaliar gabarito =====
if (opcao == "3")
{
    Console.Write("Caminho do gabarito.csv: ");
    var csv = Console.ReadLine()?.Trim('"', ' ');

    if (string.IsNullOrWhiteSpace(csv) || !File.Exists(csv))
    {
        Console.WriteLine("Gabarito não encontrado.");
        return;
    }

    var (rows, notFound) = GabaritoEvaluator.Evaluate(tracks, csv);
    var certos = rows.Count(linha => linha.Correct);

    Console.WriteLine();

    foreach (var erro in rows.Where(linha => !linha.Correct))
        Console.WriteLine($"[{erro.Original}]\n   esperado: {erro.Expected}\n   obtido:   {erro.Actual}\n");

    foreach (var ausente in notFound)
        Console.WriteLine($"Não encontrado na pasta: {ausente}");

    if (rows.Count == 0)
    {
        Console.WriteLine("Nenhuma faixa da pasta bateu com o gabarito. Confira a pasta e o CSV.");
        return;
    }

    Console.WriteLine($"Acertos: {certos}/{rows.Count} ({(double)certos / rows.Count:P0})");
    return;
}

// ===== Importar BPM e tom de um CSV =====
if (opcao == "4")
{
    Console.Write("Caminho do bpm.csv: ");
    var bpmCsv = Console.ReadLine()?.Trim('"', ' ');

    if (string.IsNullOrWhiteSpace(bpmCsv) || !File.Exists(bpmCsv))
    {
        Console.WriteLine("Arquivo não encontrado.");
        return;
    }

    var aplicadas = BpmCsvImporter.Apply(tracks, bpmCsv);
    DuplicateDetector.ShareMetadata(DuplicateDetector.Find(tracks));

    Console.WriteLine($"\n{aplicadas} faixa(s) receberam BPM ou tom do CSV.\n");

    foreach (var faixaBpm in tracks.Where(x => x.Bpm is not null || !string.IsNullOrWhiteSpace(x.Key)))
        Console.WriteLine($"{Path.GetFileName(faixaBpm.FilePath)}  |  BPM: {faixaBpm.Bpm?.ToString() ?? "?"}  |  Tom: {faixaBpm.Key ?? "?"}");

    return;
}

// ===== Montar set =====
if (opcao == "5")
{
    Console.Write("Caminho do bpm.csv: ");
    var csvSet = Console.ReadLine()?.Trim('"', ' ');

    if (string.IsNullOrWhiteSpace(csvSet) || !File.Exists(csvSet))
    {
        Console.WriteLine("Arquivo não encontrado.");
        return;
    }

    Console.Write("Segundo CSV de BPM (Enter para pular): ");
    var csvSet2 = Console.ReadLine()?.Trim('"', ' ');

    // o primeiro CSV tem prioridade: o que ele já definiu não é substituído pelo segundo
    BpmCsvImporter.Apply(tracks, csvSet);

    if (!string.IsNullOrWhiteSpace(csvSet2) && File.Exists(csvSet2))
        BpmCsvImporter.Apply(tracks, csvSet2);

    var gruposSet = DuplicateDetector.Find(tracks);
    DuplicateDetector.ShareMetadata(gruposSet);

    var copias = gruposSet
        .SelectMany(g => g.Duplicates)
        .Select(d => d.FilePath)
        .ToHashSet();
    var candidatas = tracks.Where(x => !copias.Contains(x.FilePath)).ToList();

    Console.WriteLine($"\n{candidatas.Count(x => x.Bpm is not null)} faixa(s) com BPM disponíveis (de {candidatas.Count}).");

    Console.Write("BPM inicial: ");
    var okInicio = int.TryParse(Console.ReadLine(), out var bpmInicio);
    Console.Write("BPM final: ");
    var okFim = int.TryParse(Console.ReadLine(), out var bpmFim);
    Console.Write("Número de faixas: ");
    var okQtd = int.TryParse(Console.ReadLine(), out var maxFaixas);

    if (!okInicio || !okFim || !okQtd || bpmFim < bpmInicio)
    {
        Console.WriteLine("Valores inválidos.");
        return;
    }

    var pedido = new SetRequest(bpmInicio, bpmFim, maxFaixas);
    var sequencia = SetCurator.Build(candidatas, pedido);

    if (sequencia.Count == 0)
    {
        Console.WriteLine("Nenhuma faixa com BPM nessa faixa de valores.");
        return;
    }

    Console.WriteLine($"\n=== SET ({sequencia.Count} faixa(s)) ===\n");

    for (var i = 0; i < sequencia.Count; i++)
    {
        var item = sequencia[i];
        var anterior = i > 0 ? sequencia[i - 1] : null;
        var detalhe = "";

        if (anterior is not null)
        {
            var ranking = SetCurator.HarmonicRank(anterior.Key, item.Key);
            var harmonia = ranking == 0 ? "tom compatível" : ranking == 1 ? "tom desconhecido" : "tom incompatível";
            detalhe = $"   (+{item.Bpm - anterior.Bpm} BPM, {harmonia})";
        }

        Console.WriteLine($"{i + 1,2}. {item.Bpm} BPM | {item.Key ?? "?"} | {Path.GetFileName(item.FilePath)}{detalhe}");
    }

    var primeiro = sequencia[0].Bpm!.Value;
    var ultimo = sequencia[^1].Bpm!.Value;

    Console.WriteLine($"\nBPM do set: {primeiro} → {ultimo} (pedido: {bpmInicio} → {bpmFim})");

    if (Math.Abs(ultimo - bpmFim) > 2)
        Console.WriteLine($"O set não chegou ao BPM final pedido: a faixa mais próxima ficou em {ultimo} BPM.");

    if (sequencia.Count < maxFaixas)
        Console.WriteLine($"O set tem {sequencia.Count} faixa(s), e não {maxFaixas}: não há uma sequência de {maxFaixas} faixas com saltos de até {pedido.MaxBpmJump} BPM.");

    return;
}

// ===== Detectar BPM e comparar com o CSV (medição) =====
if (opcao == "6")
{
    Console.Write("Caminho do bpm.csv (valores de referência): ");
    var csvDetect = Console.ReadLine()?.Trim('"', ' ');

    if (string.IsNullOrWhiteSpace(csvDetect) || !File.Exists(csvDetect))
    {
        Console.WriteLine("Arquivo não encontrado.");
        return;
    }

    BpmCsvImporter.Apply(tracks, csvDetect);

    var gruposDetect = DuplicateDetector.Find(tracks);
    DuplicateDetector.ShareMetadata(gruposDetect);

    var copiasDetect = gruposDetect
        .SelectMany(g => g.Duplicates)
        .Select(d => d.FilePath)
        .ToHashSet();
    var alvo = tracks.Where(x => x.Bpm is not null && !copiasDetect.Contains(x.FilePath)).ToList();

    Console.WriteLine($"\nDetectando o BPM de {alvo.Count} faixa(s)...\n");

    var contagem = new Dictionary<BpmVerdict, int>();
    var medidas = new List<(bool Certa, double Razao)>();
    var falhas = 0;

    foreach (var faixaAlvo in alvo)
    {
        var nome = Path.GetFileName(faixaAlvo.FilePath);

        if (!nome.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase))
        {
            Console.WriteLine($"PULOU   {nome} (só MP3 por enquanto)");
            falhas++;
            continue;
        }

        try
        {
            var cronometro = System.Diagnostics.Stopwatch.StartNew();
            var (amostras, taxa) = Mp3Decoder.ReadMono(faixaAlvo.FilePath);
            var analise = BpmDetector.Analyze(amostras, taxa, BpmWindow.Min, BpmWindow.Max);
            cronometro.Stop();

            if (analise is null)
            {
                Console.WriteLine($"SEM RESULTADO   {nome}");
                falhas++;
                continue;
            }

            var esperado = faixaAlvo.Bpm!.Value;
            var valor = analise.Bpm;
            var veredito = BpmDetector.Classify(valor, esperado);
            contagem[veredito] = contagem.GetValueOrDefault(veredito) + 1;
            medidas.Add((veredito == BpmVerdict.Ok, analise.AlternativeRatio));

            var segundo = analise.AlternativeBpm is null
                ? "-"
                : $"{analise.AlternativeBpm.Value:F1} ({analise.AlternativeRatio:P0})";

            Console.WriteLine($"{veredito,-6}  esperado {esperado,3}  |  detectado {valor,6:F1}  |  2º {segundo,-14}  |  {cronometro.Elapsed.TotalSeconds:F1}s  |  {nome}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"FALHOU  {nome}: {ex.Message}");
            falhas++;
        }
    }

    var certas = medidas.Where(m => m.Certa).ToList();
    var erradas = medidas.Where(m => !m.Certa).ToList();

    Console.WriteLine($"\nDentro de ±1 BPM: {contagem.GetValueOrDefault(BpmVerdict.Ok)}/{alvo.Count}");
    Console.WriteLine($"Dobro: {contagem.GetValueOrDefault(BpmVerdict.Double)} | Metade: {contagem.GetValueOrDefault(BpmVerdict.Half)} | " +
                      $"Outro: {contagem.GetValueOrDefault(BpmVerdict.Other)} | Sem resultado ou falha: {falhas}");

    Console.WriteLine("\nPontuação do 2º colocado (quanto mais perto de 100%, mais ambíguo):");
    Console.WriteLine($"  certas ({certas.Count}):   " +
                      string.Join(", ", certas.Select(m => m.Razao).OrderByDescending(r => r).Select(r => r.ToString("P0"))));
    Console.WriteLine($"  erradas ({erradas.Count}): " +
                      string.Join(", ", erradas.Select(m => m.Razao).OrderByDescending(r => r).Select(r => r.ToString("P0"))));

    Console.WriteLine();

    foreach (var limite in new[] { 0.80, 0.85, 0.90 })
    {
        var alarmes = certas.Count(m => m.Razao >= limite);
        var pegos = erradas.Count(m => m.Razao >= limite);
        Console.WriteLine($"Limite {limite:P0}: alarmes falsos {alarmes}/{certas.Count} | erros sinalizados {pegos}/{erradas.Count}");
    }

    return;
}

// ===== Detectar BPM da biblioteca e salvar em CSV =====
if (opcao == "7")
{
    Console.Write("Caminho do bpm.csv com valores manuais (Enter para pular): ");
    var csvManual = Console.ReadLine()?.Trim('"', ' ');

    Console.Write("Caminho do CSV de saída (será criado ou continuado): ");
    var csvSaida = Console.ReadLine()?.Trim('"', ' ');

    if (string.IsNullOrWhiteSpace(csvSaida))
    {
        Console.WriteLine("Informe um caminho para o CSV de saída.");
        return;
    }

    // valores manuais têm prioridade; depois entra o que já foi detectado antes
    if (!string.IsNullOrWhiteSpace(csvManual) && File.Exists(csvManual))
        BpmCsvImporter.Apply(tracks, csvManual);

    if (File.Exists(csvSaida))
        BpmCsvImporter.Apply(tracks, csvSaida);

    var gruposBpm = DuplicateDetector.Find(tracks);
    DuplicateDetector.ShareMetadata(gruposBpm);

    var copiasBpm = gruposBpm
        .SelectMany(g => g.Duplicates)
        .Select(d => d.FilePath)
        .ToHashSet();

    var jaTinham = tracks.Count(x => x.Bpm is not null && !copiasBpm.Contains(x.FilePath));
    var semBpm = tracks.Where(x => x.Bpm is null && !copiasBpm.Contains(x.FilePath)).ToList();
    var mp3SemBpm = semBpm.Where(x => x.FilePath.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase)).ToList();
    var outrosFormatos = semBpm.Count - mp3SemBpm.Count;

    Console.WriteLine($"\n{jaTinham} faixa(s) já têm BPM. Detectando {mp3SemBpm.Count} faixa(s) MP3 " +
                      $"({outrosFormatos} em outros formatos serão puladas).\n");

    if (mp3SemBpm.Count == 0)
    {
        Console.WriteLine("Nada a detectar.");
        return;
    }

    var salvas = 0;
    var falhasBpm = 0;
    var nomesInvalidos = 0;
    var indice = 0;

    foreach (var faixaDet in mp3SemBpm)
    {
        indice++;
        var nomeDet = Path.GetFileName(faixaDet.FilePath);
        var posicao = $"[{indice}/{mp3SemBpm.Count}]";

        try
        {
            var (amostrasDet, taxaDet) = Mp3Decoder.ReadMono(faixaDet.FilePath);
            var bpmDet = BpmDetector.Detect(amostrasDet, taxaDet, BpmWindow.Min, BpmWindow.Max);

            if (bpmDet is null)
            {
                Console.WriteLine($"{posicao} SEM RESULTADO  {nomeDet}");
                falhasBpm++;
                continue;
            }

            var valorDet = bpmDet.Value;

            if (!BpmCsvWriter.Append(csvSaida, nomeDet, valorDet))
            {
                Console.WriteLine($"{posicao} NOME NÃO SUPORTADO NO CSV  {nomeDet}");
                nomesInvalidos++;
                continue;
            }

            salvas++;
            Console.WriteLine($"{posicao} {valorDet,6:F1} BPM  {nomeDet}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"{posicao} FALHOU  {nomeDet}: {ex.Message}");
            falhasBpm++;
        }
    }

    Console.WriteLine($"\n{salvas} BPM(s) salvos em {csvSaida}");
    Console.WriteLine($"Sem resultado ou falha: {falhasBpm} | Nome não suportado: {nomesInvalidos}");
    Console.WriteLine("Para usar no curador, informe esse CSV na opção 5.");
    return;
}

// ===== Diagnosticar BPM: mostra os melhores candidatos de cada faixa =====
if (opcao == "8")
{
    Console.WriteLine("Digite um trecho do nome do arquivo (Enter para sair).");

    while (true)
    {
        Console.Write("\nTrecho do nome: ");
        var trecho = Console.ReadLine()?.Trim();

        if (string.IsNullOrWhiteSpace(trecho))
            break;

        var achadas = tracks
            .Where(x => x.FilePath.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase) &&
                        Path.GetFileName(x.FilePath).Contains(trecho, StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (achadas.Count == 0)
        {
            Console.WriteLine("Nenhum MP3 encontrado com esse trecho.");
            continue;
        }

        foreach (var faixaDiag in achadas)
        {
            Console.WriteLine($"\n{Path.GetFileName(faixaDiag.FilePath)}");

            try
            {
                var (amostrasDiag, taxaDiag) = Mp3Decoder.ReadMono(faixaDiag.FilePath);
                var candidatosDiag = BpmDetector.TopCandidates(amostrasDiag, taxaDiag);

                if (candidatosDiag.Count == 0)
                {
                    Console.WriteLine("   sem resultado");
                    continue;
                }

                var melhor = candidatosDiag[0].Score;

                foreach (var candidato in candidatosDiag)
                    Console.WriteLine($"   {candidato.Bpm,6:F1} BPM   {candidato.Score / melhor,4:P0} da melhor");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"   FALHOU: {ex.Message}");
            }
        }
    }

    return;
}

// ===== Listar faixas =====
Console.WriteLine($"\n{tracks.Count} faixas encontradas.");
Console.WriteLine($"{tracks.Count(x => !x.NeedsReview)} ok, {tracks.Count(x => x.NeedsReview)} para revisar.\n");

foreach (var t in tracks)
{
    var arquivo = Path.GetFileName(t.FilePath);
    var marca = t.NeedsReview
        ? $"  [REVISAR: {t.ReviewReasons}]"
        : t.ReviewReasons.HasFlag(ReviewReason.CatalogCode) ? "  (código de catálogo mantido)" : "";
    Console.WriteLine($"[{arquivo}] {t.Artist} - {t.Title}{marca}");
}

// ===== Sugestões da IA (só para faixas sem artista) =====
var semArtista = tracks
    .Where(x => x.ReviewReasons.HasFlag(ReviewReason.MissingArtist))
    .ToList();

if (semArtista.Count > 0)
{
    Console.Write($"\nPedir sugestões da IA para as {semArtista.Count} faixas sem artista? (S/N): ");

    if (Console.ReadLine()?.Trim().ToUpper() == "S")
    {
        using var http = new HttpClient
        {
            BaseAddress = new Uri("http://localhost:11434"),
            Timeout = TimeSpan.FromMinutes(2)
        };
        var suggester = new OllamaTrackSuggester(http);

        foreach (var faixa in semArtista)
        {
            var nomeArquivo = Path.GetFileName(faixa.FilePath);
            try
            {
                var s = await suggester.SuggestAsync(nomeArquivo);
                Console.WriteLine($"\n{nomeArquivo}");

                if (s is null)
                {
                    Console.WriteLine("   → (sem sugestão válida)");
                }
                else
                {
                    var veredito = SuggestionGuard.Validate(nomeArquivo, s);
                    var status = veredito.Accepted ? "ACEITA" : $"REJEITADA: {veredito.Reason}";
                    Console.WriteLine($"   → Artista: \"{s.Artist}\" | Título: \"{s.Title}\"");
                    Console.WriteLine($"   [{status}]");
                }
            }
            catch (HttpRequestException)
            {
                Console.WriteLine("Não consegui falar com o Ollama. Ele está aberto?");
                break;
            }
        }
    }
}

// ===== Revisão manual =====
var pendentes = tracks.Where(x => x.NeedsReview).ToList();

if (pendentes.Count > 0)
{
    Console.Write($"\nRevisar agora as {pendentes.Count} faixas em revisão? (S/N): ");

    if (Console.ReadLine()?.Trim().ToUpper() == "S")
    {
        Console.WriteLine("Enter = pular | s = aprovar como está | 'Artista - Título' = corrigir | q = parar\n");

        var parar = false;

        foreach (var pendente in pendentes)
        {
            if (parar)
                break;

            Console.WriteLine($"[{Path.GetFileName(pendente.FilePath)}]");
            Console.WriteLine($"   atual: {pendente.Artist} - {pendente.Title}  ({pendente.ReviewReasons})");

            while (true)
            {
                Console.Write("   > ");
                var entrada = Console.ReadLine();

                if (entrada?.Trim().ToLower() == "q")
                {
                    parar = true;
                    break;
                }

                var decisao = ManualReview.Parse(entrada, pendente);

                if (decisao.Action == ReviewAction.Invalid)
                {
                    Console.WriteLine("   Entrada inválida. Sem artista, digite 'Artista - Título'.");
                    continue;
                }

                ManualReview.Apply(pendente, decisao);
                Console.WriteLine(decisao.Action == ReviewAction.Skip
                    ? "   (pulada)"
                    : $"   aprovada: {pendente.Artist} - {pendente.Title}");
                break;
            }
        }
    }
}

// ===== Simulação (dry-run) =====
Console.Write("\nDigite a pasta de destino para simular a organização: ");
var destino = Console.ReadLine()?.Trim('"', ' ');

if (string.IsNullOrWhiteSpace(destino))
    return;

var grupos = DuplicateDetector.Find(tracks);
var duplicatas = grupos.SelectMany(g => g.Duplicates).Select(d => d.FilePath).ToHashSet();

if (grupos.Count > 0)
{
    Console.WriteLine($"\n{grupos.Count} grupo(s) de duplicatas encontrado(s):");
    foreach (var g in grupos)
    {
        Console.WriteLine($"   fica:  {Path.GetFileName(g.Keep.FilePath)}");
        foreach (var d in g.Duplicates)
            Console.WriteLine($"   copia: {Path.GetFileName(d.FilePath)}");
    }
}

var plano = LibraryOrganizer.Plan(tracks, destino, duplicatas);

Console.WriteLine("\n=== SIMULAÇÃO (nada será movido) ===\n");

foreach (var move in plano)
{
    var origem = Path.GetFileName(move.Source);
    var relativo = Path.GetRelativePath(destino, move.Destination);
    Console.WriteLine($"{origem}\n   → {relativo}\n");
}

Console.WriteLine($"{plano.Count(m => !m.ToReview && !m.IsDuplicate)} seriam organizadas, " +
                  $"{plano.Count(m => m.ToReview)} iriam para _Revisar, " +
                  $"{plano.Count(m => m.IsDuplicate)} para _Duplicadas.");

// ===== Mover de verdade (com confirmação) =====
Console.Write("\nMover os arquivos de verdade? Digite SIM para confirmar: ");

if (Console.ReadLine()?.Trim() != "SIM")
{
    Console.WriteLine("Nada foi movido.");
    return;
}

var logPath = Path.Combine(destino, $"crateagent-log-{DateTime.Now:yyyyMMdd-HHmmss}.json");
var resultado = LibraryMover.Execute(plano, logPath);

Console.WriteLine($"\n{resultado.Count} arquivos movidos, {resultado.Skipped.Count} ignorados.");
Console.WriteLine($"Log salvo em: {logPath}");