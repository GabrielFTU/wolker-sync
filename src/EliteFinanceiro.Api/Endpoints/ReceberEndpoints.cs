using System.Globalization;
using EliteFinanceiro.Api.Dados;
using EliteFinanceiro.Api.Infra;
using Microsoft.Extensions.Caching.Memory;

namespace EliteFinanceiro.Api.Endpoints;

public static class ReceberEndpoints
{
    private static readonly TimeSpan TempoCache = TimeSpan.FromSeconds(60);
    private static readonly string[] OrdemFaixas = ["A_VENCER", "1_30", "31_60", "61_90", "MAIS_90"];

    public sealed record EmpresaOpcao(short Id, string Nome);
    public sealed record ResumoReceberDto(TotaisReceber Totais, IReadOnlyList<FaixaAtraso> Faixas,
        IReadOnlyList<ClienteDevedor> MaioresDevedores, DateTime? UltimaSincronizacao);
    public sealed record PaginaTitulosDto(IReadOnlyList<TituloReceber> Itens, int Total, decimal SomaValor,
        decimal SomaSaldo, int Pagina, int Tamanho);

    public static void MapReceber(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/filtros/empresas", async (ReceberRepository repo, CancellationToken ct) =>
            Results.Ok((await repo.EmpresasAsync(ct)).Select(e => new EmpresaOpcao(e.Id, e.Nome))))
            .RequireAuthorization();

        app.MapGet("/api/filtros/formas-pagamento-receber", async (ReceberRepository repo, IMemoryCache cache, CancellationToken ct) =>
            Results.Ok(await cache.GetOrCreateAsync("receber:formas", async entrada =>
            {
                entrada.AbsoluteExpirationRelativeToNow = TempoCache;
                return await repo.FormasPagamentoAsync(ct);
            })))
            .RequireAuthorization();

        var g = app.MapGroup("/api/receber").RequireAuthorization();
        g.MapGet("/resumo", ResumoAsync);
        g.MapGet("/titulos", TitulosAsync);
    }

    private static async Task<IResult> ResumoAsync(short? empresa, string? forma, ReceberRepository repo, IMemoryCache cache, CancellationToken ct)
    {
        if (empresa is <= 0) return Respostas.Erro(StatusCodes.Status400BadRequest, "Empresa inválida.");
        if (!LerForma(forma, out var formaPagamento)) return Respostas.Erro(StatusCodes.Status400BadRequest, "Forma de pagamento inválida.");

        var resumo = await cache.GetOrCreateAsync($"receber:resumo:{empresa}:{formaPagamento}", async entrada =>
        {
            entrada.AbsoluteExpirationRelativeToNow = TempoCache;
            var (totais, faixas, clientes, ultimaSync) = await repo.ResumoAsync(empresa, formaPagamento, ct);
            var completas = OrdemFaixas
                .Select(f => faixas.FirstOrDefault(x => x.Faixa == f) ?? new FaixaAtraso { Faixa = f })
                .ToList();
            return new ResumoReceberDto(totais, completas, clientes, ultimaSync);
        });
        return Results.Ok(resumo);
    }

    private static async Task<IResult> TitulosAsync(short? empresa, string? forma, string? situacao, string? busca, string? de, string? ate,
        int? pagina, int? tamanho, ReceberRepository repo, CancellationToken ct)
    {
        if (empresa is <= 0) return Respostas.Erro(StatusCodes.Status400BadRequest, "Empresa inválida.");
        if (!LerForma(forma, out var formaPagamento)) return Respostas.Erro(StatusCodes.Status400BadRequest, "Forma de pagamento inválida.");

        SituacaoReceber? sit = (situacao ?? "aberto").ToLowerInvariant() switch
        {
            "aberto" => SituacaoReceber.Aberto,
            "vencido" => SituacaoReceber.Vencido,
            "a_vencer" => SituacaoReceber.AVencer,
            "baixado" => SituacaoReceber.Baixado,
            "todos" => SituacaoReceber.Todos,
            _ => null,
        };
        if (sit is null) return Respostas.Erro(StatusCodes.Status400BadRequest, "Situação inválida.");

        var termo = busca?.Trim();
        if (termo is { Length: > 100 }) return Respostas.Erro(StatusCodes.Status400BadRequest, "Busca longa demais.");

        if (!LerData(de, out var dataDe) || !LerData(ate, out var dataAte))
            return Respostas.Erro(StatusCodes.Status400BadRequest, "Data inválida. Use o formato AAAA-MM-DD.");
        if (dataDe is not null && dataAte is not null && dataDe > dataAte)
            return Respostas.Erro(StatusCodes.Status400BadRequest, "A data inicial é maior que a final.");

        var tam = Math.Clamp(tamanho ?? 50, 10, 100);
        var pag = Math.Clamp(pagina ?? 1, 1, 100_000);

        var (itens, soma) = await repo.TitulosAsync(
            new FiltroTitulosReceber(empresa, formaPagamento, sit.Value, string.IsNullOrEmpty(termo) ? null : termo, dataDe, dataAte, pag, tam), ct);
        return Results.Ok(new PaginaTitulosDto(itens, soma.Total, soma.Valor, soma.Saldo, pag, tam));
    }

    private static bool LerForma(string? texto, out string? forma)
    {
        forma = string.IsNullOrWhiteSpace(texto) ? null : texto;
        return forma is null || (forma.Length <= 100 && !forma.Any(char.IsControl));
    }

    private static bool LerData(string? texto, out DateTime? data)
    {
        data = null;
        if (string.IsNullOrWhiteSpace(texto)) return true;
        if (!DateTime.TryParseExact(texto, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)) return false;
        data = d;
        return true;
    }
}
