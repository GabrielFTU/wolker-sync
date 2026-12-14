using EliteFinanceiro.Shared.Seguranca;
using EliteSync.Api;
using EliteSync.Api.Models;
using EliteSync.Data;
using EliteSync.Infra;
using Microsoft.Extensions.Options;

namespace EliteSync.Sync;

public sealed class ContextoEmpresa(Empresa empresa, NexusClient nexus) : IDisposable
{
    public Empresa Empresa { get; } = empresa;
    public NexusClient Nexus { get; } = nexus;
    public short Id => Empresa.Id;
    public string Nome => $"{Empresa.Nome} ({EliteFinanceiro.Shared.Cnpj.Formatar(Empresa.Cnpj)})";

    public void Dispose() => Nexus.Dispose();
}

public sealed class FabricaContextoEmpresa(
    IOptions<NexusOptions> opcoes,
    CifraToken cifra,
    EmpresaRepository empresas,
    ILoggerFactory logs)
{
    public NexusClient CriarCliente(string token) =>
        new(opcoes.Value, token, logs.CreateLogger<NexusClient>());

    public ContextoEmpresa Criar(Empresa empresa)
    {
        if (empresa.TokenCifrado is null)
            throw new InvalidOperationException($"A empresa {empresa.Nome} não tem token cadastrado.");
        var token = cifra.Decifrar(empresa.TokenCifrado, empresa.Cnpj);
        return new ContextoEmpresa(empresa, CriarCliente(token));
    }

    public async Task<(bool Ok, string Mensagem)> TestarAsync(NexusClient cliente, CancellationToken ct)
    {
        try
        {
            var pagar = await cliente.ContarAsync(EndpointsNexus.ListaPagar, [], ct);
            var receber = await cliente.ContarAsync(EndpointsNexus.ListaReceber, [], ct);
            return (true, $"Conexão OK: {pagar} títulos a pagar e {receber} a receber");
        }
        catch (NexusApiException ex)
        {
            return (false, ex.ErroDeAutenticacao ? "Token recusado pela Nexus (HTTP " + ex.Status + ")" : ex.Message);
        }
        catch (Exception ex) when (ex is TimeoutException or HttpRequestException)
        {
            return (false, "Nexus inacessível: " + ex.Message);
        }
    }

    public async Task<(bool Ok, string Mensagem)> TestarERegistrarAsync(ContextoEmpresa ctx, CancellationToken ct)
    {
        var r = await TestarAsync(ctx.Nexus, ct);
        await empresas.RegistrarTesteAsync(ctx.Id, r.Ok, r.Mensagem, ct);
        return r;
    }
}
