using System.Globalization;
using EliteFinanceiro.Api.Dados;
using EliteFinanceiro.Api.Infra;
using Microsoft.Extensions.Caching.Memory;

namespace EliteFinanceiro.Api.Endpoints;

public static class ReceberEndpoints
{
    private static readonly TimeSpan TempoCache = TimeSpan.FromSeconds(60);
    private static readonly string[] OrdemFaixas = ["A_VENCER", "1_30", "31_60", "61_90", "MAIS_90"];
    private static readonly HashSet<string> TiposValidos =
        ["MANUAL", "DOCUMENTO_FISCAL", "NOTA_CREDITO", "RENEGOCIACAO", "ANTECIPACAO", "ADIANTAMENTO", "CREDENCIADORA", "OUTRO"];
    private const int MaximoDiasRecebimentos = 731;

    public sealed record EmpresaOpcao(short Id, string Nome);
    public sealed record ResumoReceberDto(TotaisReceber Totais, IReadOnlyList<FaixaAtraso> Faixas,
        IReadOnlyList<ClienteDevedor> MaioresDevedores, IReadOnlyList<GrupoSaldo> PorForma, IReadOnlyList<GrupoSaldo> PorEmpresa,
        IReadOnlyList<GrupoSaldo> PorMes, DateTime? UltimaSincronizacao);
    public sealed record PaginaTitulosDto(IReadOnlyList<TituloReceber> Itens, int Total, decimal SomaValor,
        decimal SomaSaldo, IReadOnlyList<SomaMes> Meses, int Pagina, int Tamanho);
    public sealed record DetalheDto(DetalheTituloReceber Titulo, IReadOnlyList<BaixaTitulo> Baixas,
        decimal TotalRecebido, decimal TotalEstornado);
    public sealed record RecebimentosDto(string De, string Ate, TotaisRecebimento Totais, IReadOnlyList<GrupoSaldo> PorMes,
        IReadOnlyList<GrupoSaldo> PorForma, IReadOnlyList<Estorno> Estornos);

    public static void MapReceber(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/filtros/empresas", async (ReceberRepository repo, CancellationToken ct) =>
            Results.Ok((await repo.EmpresasAsync(ct)).Select(e => new EmpresaOpcao(e.Id, e.Nome))))
            .RequireAuthorization();

        app.MapGet("/api/filtros/formas-pagamento-receber", async (ReceberRepository repo, IMemoryCache cache, CancellationToken ct) =>
            Results.Ok(await cache.GetOrCreateAsync("receber:formas", async e =>
            {
                e.AbsoluteExpirationRelativeToNow = TempoCache;
                return await repo.FormasPagamentoAsync(ct);
            })))
            .RequireAuthorization();

        app.MapGet("/api/filtros/tipos-receber", async (ReceberRepository repo, IMemoryCache cache, CancellationToken ct) =>
            Results.Ok(await cache.GetOrCreateAsync("receber:tipos", async e =>
            {
                e.AbsoluteExpirationRelativeToNow = TempoCache;
                return await repo.TiposAsync(ct);
            })))
            .RequireAuthorization();

        var g = app.MapGroup("/api/receber").RequireAuthorization();
        g.MapGet("/resumo", ResumoAsync);
        g.MapGet("/titulos", TitulosAsync);
        g.MapGet("/titulos/{id:long:min(1)}", DetalheAsync);
        g.MapGet("/recebimentos", RecebimentosAsync);
    }

    private static bool LerBase(short? empresa, string? forma, string? tipo, out FiltroBase filtro, out string? erro)
    {
        filtro = new FiltroBase(null, null, null);
        erro = null;
        if (empresa is <= 0) { erro = "Empresa inválida."; return false; }

        var f = string.IsNullOrWhiteSpace(forma) ? null : forma;
        if (f is not null && (f.Length > 100 || f.Any(char.IsControl))) { erro = "Forma de pagamento inválida."; return false; }

        var t = string.IsNullOrWhiteSpace(tipo) ? null : tipo.Trim().ToUpperInvariant();
        if (t is not null && !TiposValidos.Contains(t)) { erro = "Tipo de título inválido."; return false; }

        filtro = new FiltroBase(empresa, f, t);
        return true;
    }

    private static async Task<IResult> ResumoAsync(short? empresa, string? forma, string? tipo, ReceberRepository repo,
        IMemoryCache cache, CancellationToken ct)
    {
        if (!LerBase(empresa, forma, tipo, out var filtro, out var erro)) return Respostas.Erro(StatusCodes.Status400BadRequest, erro!);

        var resumo = await cache.GetOrCreateAsync($"receber:resumo:{filtro.EmpresaId}:{filtro.Tipo}:{filtro.Forma}", async entrada =>
        {
            entrada.AbsoluteExpirationRelativeToNow = TempoCache;
            var r = await repo.ResumoAsync(filtro, ct);
            var faixas = OrdemFaixas
                .Select(f => r.Faixas.FirstOrDefault(x => x.Faixa == f) ?? new FaixaAtraso { Faixa = f })
                .ToList();
            return new ResumoReceberDto(r.Totais, faixas, r.Clientes, r.PorForma, r.PorEmpresa, r.PorMes, r.UltimaSync);
        });
        return Results.Ok(resumo);
    }

    private static async Task<IResult> TitulosAsync(short? empresa, string? forma, string? tipo, string? situacao, string? busca,
        string? de, string? ate, string? emissaoDe, string? emissaoAte, string? ordem, bool? agrupar,
        int? pagina, int? tamanho, ReceberRepository repo, CancellationToken ct)
    {
        if (!LerBase(empresa, forma, tipo, out var filtro, out var erro)) return Respostas.Erro(StatusCodes.Status400BadRequest, erro!);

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

        OrdemTitulos? ord = (ordem ?? "vencimento").ToLowerInvariant() switch
        {
            "vencimento" => OrdemTitulos.Vencimento,
            "descricao" => OrdemTitulos.Descricao,
            "cliente" => OrdemTitulos.Cliente,
            "valor" => OrdemTitulos.Valor,
            _ => null,
        };
        if (ord is null) return Respostas.Erro(StatusCodes.Status400BadRequest, "Ordenação inválida.");

        var termo = busca?.Trim();
        if (termo is { Length: > 100 }) return Respostas.Erro(StatusCodes.Status400BadRequest, "Busca longa demais.");

        if (!LerPeriodo(de, ate, out var vencDe, out var vencAte, out erro)) return Respostas.Erro(StatusCodes.Status400BadRequest, erro!);
        if (!LerPeriodo(emissaoDe, emissaoAte, out var emiDe, out var emiAte, out erro)) return Respostas.Erro(StatusCodes.Status400BadRequest, erro!);

        var tam = Math.Clamp(tamanho ?? 50, 10, 100);
        var pag = Math.Clamp(pagina ?? 1, 1, 100_000);

        var (itens, soma, meses) = await repo.TitulosAsync(new FiltroTitulosReceber(filtro, sit.Value,
            string.IsNullOrEmpty(termo) ? null : termo, vencDe, vencAte, emiDe, emiAte, ord.Value, agrupar == true, pag, tam), ct);
        return Results.Ok(new PaginaTitulosDto(itens, soma.Total, soma.Valor, soma.Saldo, meses, pag, tam));
    }

    private static async Task<IResult> DetalheAsync(long id, ReceberRepository repo, CancellationToken ct)
    {
        var (titulo, baixas) = await repo.DetalheAsync(id, ct);
        if (titulo is null) return Respostas.Erro(StatusCodes.Status404NotFound, "Título não encontrado.");
        var valores = baixas.Select(b => b.Total ?? b.Valor ?? 0).ToList();
        return Results.Ok(new DetalheDto(titulo, baixas, valores.Where(v => v > 0).Sum(), valores.Where(v => v < 0).Sum()));
    }

    private static async Task<IResult> RecebimentosAsync(short? empresa, string? forma, string? tipo, string? de, string? ate,
        ReceberRepository repo, IMemoryCache cache, CancellationToken ct)
    {
        if (!LerBase(empresa, forma, tipo, out var filtro, out var erro)) return Respostas.Erro(StatusCodes.Status400BadRequest, erro!);
        if (!LerPeriodo(de, ate, out var dataDe, out var dataAte, out erro)) return Respostas.Erro(StatusCodes.Status400BadRequest, erro!);
        if (dataDe is null || dataAte is null) return Respostas.Erro(StatusCodes.Status400BadRequest, "Informe o período (de e até).");
        if ((dataAte.Value - dataDe.Value).TotalDays > MaximoDiasRecebimentos)
            return Respostas.Erro(StatusCodes.Status400BadRequest, "Período máximo de 2 anos.");

        var chave = $"receber:recebimentos:{filtro.EmpresaId}:{filtro.Tipo}:{dataDe:yyyyMMdd}:{dataAte:yyyyMMdd}:{filtro.Forma}";
        var dto = await cache.GetOrCreateAsync(chave, async entrada =>
        {
            entrada.AbsoluteExpirationRelativeToNow = TempoCache;
            var r = await repo.RecebimentosAsync(filtro, dataDe.Value, dataAte.Value, ct);
            return new RecebimentosDto(dataDe.Value.ToString("yyyy-MM-dd"), dataAte.Value.ToString("yyyy-MM-dd"),
                r.Totais, r.PorMes, r.PorForma, r.Estornos);
        });
        return Results.Ok(dto);
    }

    private static bool LerPeriodo(string? de, string? ate, out DateTime? dataDe, out DateTime? dataAte, out string? erro)
    {
        erro = null;
        dataAte = null;
        if (!LerData(de, out dataDe) || !LerData(ate, out dataAte))
        {
            erro = "Data inválida. Use o formato AAAA-MM-DD.";
            return false;
        }
        if (dataDe is not null && dataAte is not null && dataDe > dataAte)
        {
            erro = "A data inicial é maior que a final.";
            return false;
        }
        return true;
    }

    private static bool LerData(string? texto, out DateTime? data)
    {
        data = null;
        if (string.IsNullOrWhiteSpace(texto)) return true;
        if (!DateTime.TryParseExact(texto, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)) return false;
        if (d.Year is < 1990 or > 2100) return false;
        data = d;
        return true;
    }
}
