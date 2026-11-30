using System.Text.RegularExpressions;
using CrateAgent.Core.Models;

namespace CrateAgent.Core.Services;

public static class SetCurator
{
    // equivalência arbitrária, em "BPM de desvio do ideal": só o ouvido pode dizer se serve
    private const double UnknownKeyPenalty = 1.0;
    private const double IncompatibleKeyPenalty = 3.0;

    private static readonly Regex Camelot =
        new(@"^(?<n>1[0-2]|[1-9])(?<l>[AB])$", RegexOptions.Compiled);

    public static List<Track> Build(IEnumerable<Track> tracks, SetRequest request)
    {
        var pool = tracks
            .Where(t => t.Bpm is not null && t.Bpm >= request.StartBpm && t.Bpm <= request.EndBpm)
            .OrderBy(t => t.Bpm)
            .ThenBy(t => t.FilePath, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (pool.Count == 0 || request.MaxTracks <= 0)
            return new List<Track>();

        var count = pool.Count;
        var bpm = pool.Select(t => t.Bpm!.Value).ToArray();
        var maxJump = request.MaxBpmJump;

        // 1. a maior sequência possível: o BPM nunca cai e cada salto respeita o limite
        var chain = new int[count];
        var longest = 0;

        for (var j = 0; j < count; j++)
        {
            chain[j] = 1;

            for (var p = 0; p < j; p++)
            {
                if (bpm[j] - bpm[p] <= maxJump)
                    chain[j] = Math.Max(chain[j], chain[p] + 1);
            }

            longest = Math.Max(longest, chain[j]);
        }

        // se não existe sequência do tamanho pedido, o set sai menor
        var length = Math.Min(request.MaxTracks, longest);

        // 2. BPM ideal de cada posição: uma rampa do início ao fim
        double Target(int position) =>
            length == 1
                ? request.StartBpm
                : request.StartBpm + (double)(request.EndBpm - request.StartBpm) * position / (length - 1);

        // 3. programação dinâmica: o menor desvio total possível em relação à rampa
        var cost = new double[length, count];
        var previous = new int[length, count];

        for (var j = 0; j < count; j++)
            cost[0, j] = Math.Abs(bpm[j] - Target(0));

        for (var k = 1; k < length; k++)
        {
            for (var j = 0; j < count; j++)
            {
                cost[k, j] = double.PositiveInfinity;
                previous[k, j] = -1;

                for (var p = 0; p < j; p++)
                {
                    if (double.IsPositiveInfinity(cost[k - 1, p]) || bpm[j] - bpm[p] > maxJump)
                        continue;

                    var total = cost[k - 1, p]
                                + Math.Abs(bpm[j] - Target(k))
                                + KeyPenalty(pool[p].Key, pool[j].Key);

                    if (total < cost[k, j])
                    {
                        cost[k, j] = total;
                        previous[k, j] = p;
                    }
                }
            }
        }

        // 4. reconstrói o melhor caminho, de trás para frente
        var last = 0;

        for (var j = 1; j < count; j++)
        {
            if (cost[length - 1, j] < cost[length - 1, last])
                last = j;
        }

        var set = new List<Track>();

        for (var k = length - 1; k >= 0; k--)
        {
            set.Add(pool[last]);
            last = previous[k, last];
        }

        set.Reverse();
        return set;
    }

    private static double KeyPenalty(string? from, string? to) =>
        HarmonicRank(from, to) switch
        {
            0 => 0,
            1 => UnknownKeyPenalty,
            _ => IncompatibleKeyPenalty
        };

    // 0 = compatível, 1 = tom desconhecido, 2 = incompatível
    public static int HarmonicRank(string? from, string? to)
    {
        var a = ParseKey(from);
        var b = ParseKey(to);

        if (a is null || b is null)
            return 1;

        var (n1, l1) = a.Value;
        var (n2, l2) = b.Value;

        if (l1 == l2)
        {
            var diff = Math.Abs(n1 - n2);
            return diff is 0 or 1 or 11 ? 0 : 2;   // 12 e 1 são vizinhos na roda
        }

        return n1 == n2 ? 0 : 2;
    }

    private static (int Number, char Letter)? ParseKey(string? key)
    {
        if (key is null)
            return null;

        var match = Camelot.Match(key.Trim().ToUpperInvariant());

        return match.Success
            ? (int.Parse(match.Groups["n"].Value), match.Groups["l"].Value[0])
            : null;
    }
}