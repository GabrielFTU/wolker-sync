using EliteSync.Data;
using EliteSync.Infra;
using EliteSync.Sync;
using Microsoft.Extensions.Options;

namespace EliteSync;

public sealed class Worker(
    SyncControleRepository controle,
    CargaInicialService cargaInicial,
    ModoTesteService modoTeste,
    IOptions<SyncOptions> opcoes,
    IHostApplicationLifetime ciclo,
    ILogger<Worker> log) : BackgroundService
{
    private static readonly TimeSpan EsperaSemLock = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan EsperaCargaIncompleta = TimeSpan.FromMinutes(5);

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
                    var fechadas = await controle.FecharExecucoesInterrompidasAsync(ct);
                    if (fechadas > 0) log.LogWarning("{Qtd} execução(ões) interrompida(s) marcada(s) como erro", fechadas);

                    if (!await controle.CargaInicialConcluidaAsync(ct))
                    {
                        if (!await cargaInicial.ExecutarAsync(ct)) espera = EsperaCargaIncompleta;
                    }
                    else
                    {
                        log.LogInformation("Carga inicial concluída. Incremental e carga completa semanal: Fase 3.");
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
                espera = EsperaCargaIncompleta;
            }

            log.LogInformation("Próximo ciclo em {Min} min", (int)espera.TotalMinutes);
            try { await Task.Delay(espera, ct); }
            catch (OperationCanceledException) { break; }
        }

        log.LogInformation("EliteSync encerrado.");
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
            var ok = await modoTeste.ExecutarAsync(ct);
            Environment.ExitCode = ok ? 0 : 1;
            log.LogInformation("Modo teste finalizado ({Resultado}). Encerrando.", ok ? "OK" : "com divergência/erro");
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
