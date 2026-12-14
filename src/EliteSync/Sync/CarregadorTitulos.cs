using System.Text.Json;
using EliteSync.Api;
using EliteSync.Api.Models;
using EliteSync.Data;

namespace EliteSync.Sync;

public enum Lado { Pagar, Receber }

public static class EndpointsNexus
{
    public const string ListaPagar = EliteFinanceiro.Shared.NexusUrl.ListaPagar;
    public const string ListaReceber = EliteFinanceiro.Shared.NexusUrl.ListaReceber;

    public static string Lista(Lado lado) => lado == Lado.Pagar ? ListaPagar : ListaReceber;

    public static string Chave(Lado lado) => lado == Lado.Pagar ? "conta-pagar" : "contareceber";

    public static Lado DeChave(string chave) => chave switch
    {
        "conta-pagar" => Lado.Pagar,
        "contareceber" => Lado.Receber,
        _ => throw new ArgumentOutOfRangeException(nameof(chave), chave, "endpoint desconhecido em sync_carga"),
    };

    public static string DetalhePagar(string uuid) => $"v0/conta-pagar/{Uri.EscapeDataString(uuid)}";
    public static string DetalheReceberV0(string uuid) => $"v0/contareceber/{Uri.EscapeDataString(uuid)}";
    public static string DetalheReceberV1(string uuid) => $"v1/conta-receber/{Uri.EscapeDataString(uuid)}";

    public static IReadOnlyList<KeyValuePair<string, string>> FiltroEmissao(DateOnly de, DateOnly ate) =>
    [
        new("dataEmissaoInicial", Infra.Fuso.Iso(de)),
        new("dataEmissaoFinal", Infra.Fuso.Iso(ate)),
    ];
}

public sealed class ResultadoCarga
{
    public long? TotalApi { get; set; }
    public HashSet<string> Uuids { get; } = new(StringComparer.Ordinal);
    public int Inseridos { get; set; }
    public int Atualizados { get; set; }
    public int Inalterados { get; set; }
    public int FalhasLeitura { get; set; }
    public Amostras? Amostras { get; set; }

    public int Gravados => Uuids.Count;

    public bool Conferido => TotalApi == Gravados && FalhasLeitura == 0;

    public string Divergencia =>
        $"API informou {TotalApi?.ToString() ?? "?"} títulos, gravados {Gravados}, falhas de leitura {FalhasLeitura}";

    public void Somar(ResultadoCarga outro)
    {
        TotalApi = (TotalApi ?? 0) + (outro.TotalApi ?? 0);
        Uuids.UnionWith(outro.Uuids);
        Inseridos += outro.Inseridos;
        Atualizados += outro.Atualizados;
        Inalterados += outro.Inalterados;
        FalhasLeitura += outro.FalhasLeitura;
    }
}

public sealed class Amostras
{
    public string? Primeiro { get; set; }
    public string? PrimeiroUuid { get; set; }
    public string? ComBaixa { get; set; }
    public string? ComBaixaUuid { get; set; }
    public string? ComApropriacao { get; set; }
}

public sealed class CarregadorTitulos(
    ContaPagarRepository pagarRepo,
    ContaReceberRepository receberRepo,
    ILogger<CarregadorTitulos> log)
{
    public async Task<ResultadoCarga> CarregarAsync(
        ContextoEmpresa ctx,
        Lado lado,
        IReadOnlyList<KeyValuePair<string, string>> filtros,
        bool coletarAmostras,
        CancellationToken ct)
    {
        var r = new ResultadoCarga { Amostras = coletarAmostras ? new Amostras() : null };
        var caminho = EndpointsNexus.Lista(lado);

        await foreach (var pagina in ctx.Nexus.PaginarAsync(caminho, filtros, ct))
        {
            r.TotalApi ??= pagina.Total;

            if (lado == Lado.Pagar)
            {
                var lote = Ler(pagina.Itens, ContaPagarNexus.DeJson, r, lado);
                ColetarAmostrasPagar(r.Amostras, lote);
                Acumular(r, await pagarRepo.GravarLoteAsync(ctx.Id, lote, ct), lote.Select(t => t.Uuid));
            }
            else
            {
                var lote = Ler(pagina.Itens, ContaReceberNexus.DeJson, r, lado);
                ColetarAmostrasReceber(r.Amostras, lote);
                Acumular(r, await receberRepo.GravarLoteAsync(ctx.Id, lote, ct), lote.Select(t => t.ContaUuid));
            }
        }

        r.TotalApi ??= 0;
        return r;
    }

    private List<T> Ler<T>(IReadOnlyList<JsonElement> itens, Func<JsonElement, T> mapear, ResultadoCarga r, Lado lado)
    {
        var lote = new List<T>(itens.Count);
        foreach (var item in itens)
        {
            try
            {
                lote.Add(mapear(item));
            }
            catch (Exception ex) when (ex is FormatException or InvalidOperationException or JsonException)
            {
                r.FalhasLeitura++;
                var id = LeituraJson.Texto(item, "uuid") ?? LeituraJson.Texto(item, "contaUuid") ?? "(sem identificador)";
                log.LogWarning("Item de {Lado} ignorado ({Erro}). Identificador: {Id}", lado, ex.Message, id);
            }
        }
        return lote;
    }

    private static void Acumular(ResultadoCarga r, ResultadoGravacao g, IEnumerable<string> uuids)
    {
        r.Inseridos += g.Inseridos;
        r.Atualizados += g.Atualizados;
        r.Inalterados += g.Inalterados;
        r.Uuids.UnionWith(uuids);
    }

    private static void ColetarAmostrasPagar(Amostras? a, List<ContaPagarNexus> lote)
    {
        if (a is null || lote.Count == 0) return;
        if (a.Primeiro is null) { a.Primeiro = lote[0].Raw; a.PrimeiroUuid = lote[0].Uuid; }
        if (a.ComBaixa is null && lote.FirstOrDefault(t => t.Baixas.Count > 0) is { } b) { a.ComBaixa = b.Raw; a.ComBaixaUuid = b.Uuid; }
        if (a.ComApropriacao is null && lote.FirstOrDefault(t => t.Apropriacoes.Any(x => x.CentrosDeCusto.Count > 0)) is { } c) a.ComApropriacao = c.Raw;
    }

    private static void ColetarAmostrasReceber(Amostras? a, List<ContaReceberNexus> lote)
    {
        if (a is null || lote.Count == 0) return;
        if (a.Primeiro is null) { a.Primeiro = lote[0].Raw; a.PrimeiroUuid = lote[0].ContaUuid; }
        if (a.ComBaixa is null && lote.FirstOrDefault(t => t.Baixas.Count > 0) is { } b) { a.ComBaixa = b.Raw; a.ComBaixaUuid = b.ContaUuid; }
    }
}
