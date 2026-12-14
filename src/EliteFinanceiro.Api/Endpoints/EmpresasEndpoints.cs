using System.Security.Claims;
using System.Security.Cryptography;
using EliteFinanceiro.Api.Dados;
using EliteFinanceiro.Api.Infra;
using EliteFinanceiro.Api.Nexus;
using EliteFinanceiro.Api.Seguranca;
using EliteFinanceiro.Shared;
using EliteFinanceiro.Shared.Seguranca;

namespace EliteFinanceiro.Api.Endpoints;

public static class EmpresasEndpoints
{
    private const int TamanhoMaximoNome = 120;

    public sealed record NovaEmpresaRequisicao(string? Cnpj, string? Nome, string? Token);
    public sealed record EditarEmpresaRequisicao(string? Nome, string? Token);
    public sealed record AtivoRequisicao(bool Ativo);

    public sealed record SyncDto(string Tipo, string Status, DateTime Inicio, DateTime? Fim, string? Erro);
    public sealed record CargaDto(int MesesOk, int MesesErro, int MesesTotal);
    public sealed record EmpresaDto(short Id, string Cnpj, string CnpjFormatado, string Nome, bool Ativo,
        string? TokenFinal, DateTime? TokenAtualizadoEm, DateTime? UltimoTesteEm, bool? UltimoTesteOk,
        string? UltimoTesteMensagem, SyncDto? UltimaSincronizacao, CargaDto CargaInicial);

    public static void MapEmpresas(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/empresas").RequireAuthorization(Politicas.Admin);
        g.MapGet("/", ListarAsync);
        g.MapPost("/", CriarAsync).RequireRateLimiting(Limites.Nexus);
        g.MapPut("/{id:int:range(1,32767)}", EditarAsync).RequireRateLimiting(Limites.Nexus);
        g.MapPost("/{id:int:range(1,32767)}/ativo", DefinirAtivoAsync);
        g.MapPost("/{id:int:range(1,32767)}/testar", TestarAsync).RequireRateLimiting(Limites.Nexus);
    }

    private static async Task<IResult> ListarAsync(EmpresaRepository empresas, CancellationToken ct) =>
        Results.Ok((await empresas.ListarAsync(ct)).Select(Dto));

    private static async Task<IResult> CriarAsync(NovaEmpresaRequisicao req, EmpresaRepository empresas, TestadorNexus nexus,
        CifraToken cifra, ClaimsPrincipal eu, ILoggerFactory logs, CancellationToken ct)
    {
        var cnpj = Cnpj.Normalizar(req.Cnpj);
        if (!Cnpj.Valido(cnpj)) return Respostas.Erro(StatusCodes.Status400BadRequest, "CNPJ inválido. Confira os números.");
        if (ProblemaNoNome(req.Nome) is { } problemaNome) return Respostas.Erro(StatusCodes.Status400BadRequest, problemaNome);
        if (ProblemaNoToken(req.Token) is { } problemaToken) return Respostas.Erro(StatusCodes.Status400BadRequest, problemaToken);
        if (await empresas.CnpjExisteAsync(cnpj, ct))
            return Respostas.Erro(StatusCodes.Status409Conflict, "Este CNPJ já está cadastrado. Use Editar para trocar o token.");

        var teste = await nexus.TestarAsync(req.Token!, ct);
        if (!teste.Ok) return Respostas.Erro(StatusCodes.Status422UnprocessableEntity, "Token não salvo. " + teste.Mensagem);

        var id = await empresas.InserirAsync(cnpj, req.Nome!.Trim(), cifra.Cifrar(req.Token!, cnpj),
            CifraToken.FinalVisivel(req.Token!), teste.Mensagem, ct);
        if (id is null)
            return Respostas.Erro(StatusCodes.Status409Conflict, "Este CNPJ já está cadastrado. Use Editar para trocar o token.");

        logs.CreateLogger("Empresas").LogInformation("Empresa {Cnpj} cadastrada pelo usuário {Usuario}", Cnpj.Formatar(cnpj), eu.Id());
        return Results.Created($"/api/empresas/{id}", Dto((await empresas.ObterAsync(id.Value, ct))!));
    }

    private static async Task<IResult> EditarAsync(int id, EditarEmpresaRequisicao req, EmpresaRepository empresas,
        TestadorNexus nexus, CifraToken cifra, ClaimsPrincipal eu, ILoggerFactory logs, CancellationToken ct)
    {
        var empresaId = (short)id;
        if (ProblemaNoNome(req.Nome) is { } problemaNome) return Respostas.Erro(StatusCodes.Status400BadRequest, problemaNome);
        var atual = await empresas.ObterCifradaAsync(empresaId, ct);
        if (atual is null) return Respostas.Erro(StatusCodes.Status404NotFound, "Empresa não encontrada.");
        var nome = req.Nome!.Trim();
        var log = logs.CreateLogger("Empresas");

        if (string.IsNullOrEmpty(req.Token))
        {
            await empresas.AtualizarNomeAsync(empresaId, nome, ct);
            log.LogInformation("Empresa {Cnpj} renomeada pelo usuário {Usuario}", Cnpj.Formatar(atual.Cnpj), eu.Id());
            return Results.Ok(Dto((await empresas.ObterAsync(empresaId, ct))!));
        }

        if (ProblemaNoToken(req.Token) is { } problemaToken) return Respostas.Erro(StatusCodes.Status400BadRequest, problemaToken);
        var teste = await nexus.TestarAsync(req.Token, ct);
        if (!teste.Ok) return Respostas.Erro(StatusCodes.Status422UnprocessableEntity, "Token não salvo. " + teste.Mensagem);

        await empresas.AtualizarTokenAsync(empresaId, nome, cifra.Cifrar(req.Token, atual.Cnpj),
            CifraToken.FinalVisivel(req.Token), teste.Mensagem, ct);
        log.LogInformation("Token da empresa {Cnpj} trocado pelo usuário {Usuario}", Cnpj.Formatar(atual.Cnpj), eu.Id());
        return Results.Ok(Dto((await empresas.ObterAsync(empresaId, ct))!));
    }

    private static async Task<IResult> DefinirAtivoAsync(int id, AtivoRequisicao req, EmpresaRepository empresas,
        ClaimsPrincipal eu, ILoggerFactory logs, CancellationToken ct)
    {
        var empresaId = (short)id;
        if (!await empresas.DefinirAtivoAsync(empresaId, req.Ativo, ct))
            return Respostas.Erro(StatusCodes.Status404NotFound, "Empresa não encontrada.");
        logs.CreateLogger("Empresas").LogInformation("Empresa {Id} {Acao} pelo usuário {Usuario}",
            empresaId, req.Ativo ? "ativada" : "desativada", eu.Id());
        return Results.Ok(Dto((await empresas.ObterAsync(empresaId, ct))!));
    }

    private static async Task<IResult> TestarAsync(int id, EmpresaRepository empresas, TestadorNexus nexus, CifraToken cifra,
        CancellationToken ct)
    {
        var empresaId = (short)id;
        var atual = await empresas.ObterCifradaAsync(empresaId, ct);
        if (atual is null) return Respostas.Erro(StatusCodes.Status404NotFound, "Empresa não encontrada.");
        if (atual.TokenCifrado is null) return Respostas.Erro(StatusCodes.Status409Conflict, "Esta empresa não tem token cadastrado.");

        ResultadoTeste teste;
        try
        {
            teste = await nexus.TestarAsync(cifra.Decifrar(atual.TokenCifrado, atual.Cnpj), ct);
        }
        catch (CryptographicException ex)
        {
            teste = new ResultadoTeste(false, ex.Message);
        }

        await empresas.RegistrarTesteAsync(empresaId, teste.Ok, teste.Mensagem, ct);
        return Results.Ok(Dto((await empresas.ObterAsync(empresaId, ct))!));
    }

    private static string? ProblemaNoNome(string? nome)
    {
        var n = nome?.Trim() ?? "";
        if (n.Length == 0) return "Informe o nome da empresa.";
        if (n.Length > TamanhoMaximoNome) return $"O nome pode ter no máximo {TamanhoMaximoNome} caracteres.";
        if (n.Any(char.IsControl)) return "O nome contém caracteres inválidos.";
        return null;
    }

    private static string? ProblemaNoToken(string? token)
    {
        try
        {
            CifraToken.ValidarToken(token ?? "");
            return null;
        }
        catch (ArgumentException ex)
        {
            return ex.Message + " Cole o token exatamente como a Nexus forneceu.";
        }
    }

    private static EmpresaDto Dto(EmpresaLinha e) => new(
        e.Id, e.Cnpj, Cnpj.Formatar(e.Cnpj), e.Nome, e.Ativo, e.TokenFinal, e.TokenAtualizadoEm,
        e.UltimoTesteEm, e.UltimoTesteOk, e.UltimoTesteMensagem,
        e.SyncTipo is null ? null : new SyncDto(e.SyncTipo, e.SyncStatus!, e.SyncInicio!.Value, e.SyncFim, e.SyncErro),
        new CargaDto(e.MesesOk, e.MesesErro, e.MesesTotal));
}
