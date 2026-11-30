using CrateAgent.Core.Models;
using CrateAgent.Core.Services;

namespace CrateAgent.Tests;

public class SetCuratorTests
{
    private static Track T(string nome, int? bpm, string? tom) =>
        new() { FilePath = nome, Bpm = bpm, Key = tom };

    private static List<Track> Biblioteca() =>
        new[] { 133, 134, 136, 137, 138, 139, 140, 141, 142, 143, 144, 145, 146, 148, 150 }
            .Select(b => T($"f{b}.mp3", b, null))
            .ToList();

    [Theory]
    [InlineData("8A", "8A", 0)]
    [InlineData("8A", "9A", 0)]
    [InlineData("8A", "7A", 0)]
    [InlineData("12A", "1A", 0)]
    [InlineData("1A", "12A", 0)]
    [InlineData("8A", "8B", 0)]
    [InlineData("8A", "9B", 2)]
    [InlineData("8A", "10A", 2)]
    [InlineData("8A", null, 1)]
    [InlineData(null, "8A", 1)]
    [InlineData("8A", "?", 1)]
    public void HarmonicRank_SegueARodaCamelot(string? de, string? para, int esperado)
    {
        Assert.Equal(esperado, SetCurator.HarmonicRank(de, para));
    }

    [Fact]
    public void Build_OrdenaPorBpmCrescente()
    {
        var a = T("a.mp3", 140, "8A");
        var b = T("b.mp3", 138, "8A");
        var c = T("c.mp3", 142, "8A");

        var set = SetCurator.Build(new[] { a, b, c }, new SetRequest(138, 146, 10));

        Assert.Equal(new[] { b, a, c }, set);
    }

    [Fact]
    public void Build_IgnoraFaixasSemBpmOuForaDaFaixa()
    {
        var dentro = T("dentro.mp3", 140, "8A");
        var semBpm = T("sem.mp3", null, "8A");
        var baixo = T("baixo.mp3", 120, "8A");
        var alto = T("alto.mp3", 150, "8A");

        var set = SetCurator.Build(new[] { dentro, semBpm, baixo, alto }, new SetRequest(138, 146, 10));

        Assert.Equal(dentro, Assert.Single(set));
    }

    [Fact]
    public void Build_PrefereTomCompativelAoMenorSalto()
    {
        var inicio = T("inicio.mp3", 138, "8A");
        var incompativel = T("incompativel.mp3", 139, "3B");
        var compativel = T("compativel.mp3", 141, "9A");

        var set = SetCurator.Build(new[] { inicio, incompativel, compativel }, new SetRequest(138, 146, 2));

        Assert.Equal(compativel, set[1]);
    }

    [Fact]
    public void Build_ParaQuandoNaoHaFaixaDentroDoSalto()
    {
        var inicio = T("inicio.mp3", 138, "8A");
        var longe = T("longe.mp3", 150, "8A");

        var set = SetCurator.Build(new[] { inicio, longe }, new SetRequest(138, 160, 10));

        Assert.Equal(inicio, Assert.Single(set));
    }

    [Fact]
    public void Build_RespeitaONumeroMaximoDeFaixas()
    {
        var faixas = Enumerable.Range(138, 5).Select(b => T($"f{b}.mp3", b, "8A")).ToList();

        var set = SetCurator.Build(faixas, new SetRequest(138, 146, 2));

        Assert.Equal(2, set.Count);
    }

    [Fact]
    public void Build_SemFaixasComBpm_RetornaVazio()
    {
        var set = SetCurator.Build(new[] { T("a.mp3", null, "8A") }, new SetRequest(138, 146, 10));

        Assert.Empty(set);
    }

    [Fact]
    public void Build_ChegaAoBpmFinalPedido()
    {
        var set = SetCurator.Build(Biblioteca(), new SetRequest(133, 150, 10));

        Assert.Equal(10, set.Count);
        Assert.InRange(set[0].Bpm!.Value, 133, 135);
        Assert.InRange(set[^1].Bpm!.Value, 148, 150);
    }

    [Fact]
    public void Build_BpmNuncaCaiESaltosRespeitamOLimite()
    {
        var set = SetCurator.Build(Biblioteca(), new SetRequest(133, 150, 10));

        for (var i = 1; i < set.Count; i++)
        {
            var salto = set[i].Bpm!.Value - set[i - 1].Bpm!.Value;

            Assert.InRange(salto, 0, 4);
        }
    }

    [Fact]
    public void Build_NaoRepeteFaixas()
    {
        var set = SetCurator.Build(Biblioteca(), new SetRequest(133, 150, 10));

        Assert.Equal(set.Count, set.Select(t => t.FilePath).Distinct().Count());
    }

    [Fact]
    public void Build_ReduzOTamanhoQuandoNaoHaSequenciaDoTamanhoPedido()
    {
        var faixas = new[]
        {
            T("a.mp3", 138, null), T("b.mp3", 140, null), T("c.mp3", 142, null), T("d.mp3", 160, null)
        };

        var set = SetCurator.Build(faixas, new SetRequest(138, 160, 10));

        Assert.Equal(3, set.Count);
        Assert.Equal(142, set[^1].Bpm);
    }

    [Fact]
    public void Build_EscolheTomCompativelEntreFaixasComOMesmoBpm()
    {
        var inicio = T("inicio.mp3", 138, "8A");
        var compativel = T("compativel.mp3", 140, "9A");
        var incompativel = T("incompativel.mp3", 140, "3B");
        var fim = T("fim.mp3", 142, "9A");

        var set = SetCurator.Build(new[] { inicio, incompativel, compativel, fim }, new SetRequest(138, 142, 3));

        Assert.Equal(new[] { inicio, compativel, fim }, set);
    }

    [Fact]
    public void Build_ComUmaFaixaPedida_UsaAMaisPertoDoInicio()
    {
        var perto = T("perto.mp3", 138, null);
        var longe = T("longe.mp3", 140, null);

        var set = SetCurator.Build(new[] { longe, perto }, new SetRequest(138, 146, 1));

        Assert.Equal(perto, Assert.Single(set));
    }
}