using EliteFinanceiro.Shared;
using EliteSync.Data;
using EliteSync.Infra;
using EliteSync.Sync;
using Microsoft.Extensions.Options;

namespace EliteSync;

public sealed class Worker(
    SyncControleRepository controle,
    EmpresaRepository empresas,
    FabricaContextoEmpresa fabrica,
    CargaInicialService cargaInicial,
    ModoTesteService modoTeste,
    IOptions<SyncOptions> opcoes,
    IHostApplicationLifetime ciclo,
    ILogger<Worker> log) : BackgroundService
{
    public const string ComoCadastrar =
        "pela tela Empresas do site ou com: docker compose run --rm elitesync empresa salvar --cnpj <CNPJ> --nome \"<Nome>\"";

    private static readonly TimeSpan EsperaSemLock = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan EsperaComPendencia = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan EsperaVerificacaoEmpresas = TimeSpan.FromSeconds(30);

    private readonly SyncOptions _opcoes = opcoes.Value;

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await Task.Yield();

        log.LogInformation("EliteSync iniciado. Início da carga: {Inicio:dd/MM/yyyy}. Hoje (São Paulo): {Hoje:dd/MM/yyyy}",
            _opcoes.DataInicioCarga, Fuso.Hoje);

        if (_opcoes.ModoTeste)
        {
            await RodarModoTesteAsync(ct);
            return;
        }

        while (!ct.IsCancellationRequested)
        {
            var espera = TimeSpan.FromMinutes(Math.Max(1, _opcoes.IntervaloIncrementalMinutos));
            DateTime? marcaEmpresas = null;
            try
            {
                await using var bloqueio = await controle.TentarBloquearAsync(ct);
                if (bloqueio is null)
                {
                    log.LogWarning("Outra rotina de sincronização está em execução. Tentando de novo em {Min} min.", EsperaSemLock.TotalMinutes);
                    espera = EsperaSemLock;
                }
                else
                {
                    marcaEmpresas = await empresas.UltimaAlteracaoAsync(ct);
                    var fechadas = await controle.FecharExecucoesInterrompidasAsync(ct);
                    if (fechadas > 0) log.LogWarning("{Qtd} execução(ões) interrompida(s) marcada(s) como erro", fechadas);

                    var lista = await ListarSincronizaveisAsync(null, ct);
                    if (lista.Count == 0)
                    {
                        log.LogWarning("Nenhuma empresa ativa com token. Cadastre {Comando}", ComoCadastrar);
                        espera = EsperaComPendencia;
                    }
                    else
                    {
                        var resultados = await Task.WhenAll(lista.Select(e => SincronizarEmpresaAsync(e, ct)));
                        if (resultados.Any(ok => !ok)) espera = EsperaComPendencia;
                    }
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                log.LogError(ex, "Erro inesperado no ciclo de sincronização");
                espera = EsperaComPendencia;
            }

            log.LogInformation("Próximo ciclo em {Min} min", (int)espera.TotalMinutes);
            try { await AguardarAsync(espera, marcaEmpresas, ct); }
            catch (OperationCanceledException) { break; }
        }

        log.LogInformation("EliteSync encerrado.");
    }

    private async Task AguardarAsync(TimeSpan espera, DateTime? marcaEmpresas, CancellationToken ct)
    {
        var fim = DateTime.UtcNow + espera;
        while (DateTime.UtcNow < fim)
        {
            var passo = fim - DateTime.UtcNow;
            await Task.Delay(passo < EsperaVerificacaoEmpresas ? passo : EsperaVerificacaoEmpresas, ct);
            if (marcaEmpresas is null) continue;
            try
            {
                var atual = await empresas.UltimaAlteracaoAsync(ct);
                if (atual != marcaEmpresas)
                {
                    log.LogInformation("Cadastro de empresas alterado. Iniciando novo ciclo agora.");
                    return;
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogWarning("Não foi possível verificar alterações nas empresas: {Erro}", ex.Message);
            }
        }
    }

    private async Task<bool> SincronizarEmpresaAsync(Empresa empresa, CancellationToken ct)
    {
        using var escopo = log.BeginScope("{Empresa}", empresa.Nome);
        try
        {
            using var ctx = fabrica.Criar(empresa);
            if (!await controle.CargaInicialConcluidaAsync(ctx.Id, ct))
                return await cargaInicial.ExecutarAsync(ctx, ct);

            log.LogInformation("Carga inicial concluída. Incremental e carga completa semanal: Fase 3.");
            return true;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            LogErro.Registrar(log, ex, "Falha ao sincronizar a empresa");
            return false;
        }
    }

    private async Task<IReadOnlyList<Empresa>> ListarSincronizaveisAsync(string? cnpj, CancellationToken ct)
    {
        var ativas = await empresas.ListarAsync(somenteAtivas: true, ct);
        if (cnpj is not null) ativas = ativas.Where(e => e.Cnpj == cnpj).ToList();
        foreach (var semToken in ativas.Where(e => e.TokenCifrado is null))
            log.LogWarning("Empresa {Empresa} está ativa mas sem token; será ignorada.", semToken.Nome);
        return ativas.Where(e => e.TokenCifrado is not null).ToList();
    }

    private async Task RodarModoTesteAsync(CancellationToken ct)
    {
        try
        {
            await using var bloqueio = await controle.TentarBloquearAsync(ct);
            if (bloqueio is null)
            {
                log.LogError("Outra rotina de sincronização está rodando. Pare o serviço elitesync antes de usar o ModoTeste.");
                Environment.ExitCode = 2;
                return;
            }
            await controle.FecharExecucoesInterrompidasAsync(ct);

            var filtro = string.IsNullOrWhiteSpace(_opcoes.ModoTesteCnpj) ? null : Cnpj.Normalizar(_opcoes.ModoTesteCnpj);
            var lista = await ListarSincronizaveisAsync(filtro, ct);
            if (lista.Count == 0)
            {
                log.LogError("Nenhuma empresa ativa com token{Filtro}. Cadastre {Comando}",
                    filtro is null ? "" : $" com CNPJ {Cnpj.Formatar(filtro)}", ComoCadastrar);
                Environment.ExitCode = 2;
                return;
            }

            var tudoOk = true;
            foreach (var empresa in lista)
            {
                using var escopo = log.BeginScope("{Empresa}", empresa.Nome);
                try
                {
                    using var ctx = fabrica.Criar(empresa);
                    tudoOk &= await modoTeste.ExecutarAsync(ctx, ct);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    LogErro.Registrar(log, ex, "Não foi possível testar a empresa");
                    tudoOk = false;
                }
            }

            await modoTeste.ConferirEntreEmpresasAsync(lista.Count, ct);
            Environment.ExitCode = tudoOk ? 0 : 1;
            log.LogInformation("Modo teste finalizado ({Resultado}). Encerrando.", tudoOk ? "OK" : "com divergência/erro");
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Modo teste falhou");
            Environment.ExitCode = 1;
        }
        finally
        {
            ciclo.StopApplication();
        }
    }
}
