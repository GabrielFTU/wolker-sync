using EliteSync.Api.Models;
using EliteSync.Data;
using EliteSync.Infra;
using Microsoft.Extensions.Options;

namespace EliteSync.Sync;

public sealed class CargaInicialService(
    CarregadorTitulos carregador,
    SyncControleRepository controle,
    IOptions<SyncOptions> opcoes,
    ILogger<CargaInicialService> log)
{
    private readonly SyncOptions _opcoes = opcoes.Value;

    public static readonly Lado[] Lados = [Lado.Pagar, Lado.Receber];

    public async Task<bool> ExecutarAsync(ContextoEmpresa ctx, CancellationToken ct)
    {
        var execucao = await controle.IniciarExecucaoAsync("carga_inicial", ctx.Id, ct);
        var requisicoesAntes = ctx.Nexus.Requisicoes;
        var total = new ResultadoCarga();
        var erros = new List<string>();

        try
        {
            var meses = Fuso.Meses(_opcoes.DataInicioCarga, Fuso.Hoje).ToList();
            await controle.GarantirMesesAsync(ctx.Id, Lados.Select(EndpointsNexus.Chave), meses, ct);
            var pendentes = await controle.ListarMesesNaoConcluidosAsync(ctx.Id, ct);

            log.LogInformation("Carga inicial: {Pendentes} mês(es)/endpoint pendentes de {Total} ({Inicio:MM/yyyy} a {Fim:MM/yyyy})",
                pendentes.Count, meses.Count * Lados.Length, meses.First(), meses.Last());

            foreach (var p in pendentes)
            {
                ct.ThrowIfCancellationRequested();
                var r = await CarregarMesAsync(ctx, EndpointsNexus.DeChave(p.Endpoint), p.Mes, coletarAmostras: false, ct);
                if (r is not null) total.Somar(r);
                if (r is not { Conferido: true }) erros.Add($"{p.Endpoint} {p.Mes:MM/yyyy}");
            }

            var abertos = await CarregarAbertosAsync(ctx, ct);
            if (abertos is null) erros.Add("títulos em aberto");
            else total.Somar(abertos);

            var ok = erros.Count == 0;
            var mensagem = ok ? null : "Com erro: " + string.Join("; ", erros);
            await controle.FinalizarExecucaoAsync(execucao, ok ? "ok" : "erro",
                ctx.Nexus.Requisicoes - requisicoesAntes, total.Inseridos, total.Atualizados, mensagem);

            if (ok)
                log.LogInformation("Carga inicial concluída: {Inseridos} inseridos, {Atualizados} atualizados, {Req} requisições",
                    total.Inseridos, total.Atualizados, ctx.Nexus.Requisicoes - requisicoesAntes);
            else
                log.LogWarning("Carga inicial terminou com pendências (serão refeitas na próxima execução): {Erros}", mensagem);

            return ok;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            await controle.FinalizarExecucaoAsync(execucao, "cancelado",
                ctx.Nexus.Requisicoes - requisicoesAntes, total.Inseridos, total.Atualizados, "Worker desligado durante a carga");
            throw;
        }
        catch (Exception ex)
        {
            LogErro.Registrar(log, ex, "Carga inicial interrompida");
            await controle.FinalizarExecucaoAsync(execucao, "erro",
                ctx.Nexus.Requisicoes - requisicoesAntes, total.Inseridos, total.Atualizados, ex.Message);
            return false;
        }
    }

    public async Task<ResultadoCarga?> CarregarMesAsync(ContextoEmpresa ctx, Lado lado, DateOnly mes, bool coletarAmostras, CancellationToken ct)
    {
        var chave = EndpointsNexus.Chave(lado);
        var inicio = Fuso.InicioDoMes(mes);
        try
        {
            var r = await carregador.CarregarAsync(ctx, lado,
                EndpointsNexus.FiltroEmissao(inicio, Fuso.FimDoMes(inicio)), coletarAmostras, ct);

            await controle.MarcarMesAsync(ctx.Id, chave, inicio, r.TotalApi, r.Gravados, r.Conferido,
                r.Conferido ? null : r.Divergencia, ct);

            if (r.Conferido)
                log.LogInformation("{Endpoint} {Mes:MM/yyyy}: {Total} títulos OK ({Ins} novos, {Atu} atualizados, {Igu} sem mudança)",
                    chave, inicio, r.Gravados, r.Inseridos, r.Atualizados, r.Inalterados);
            else
                log.LogWarning("{Endpoint} {Mes:MM/yyyy}: divergência. {Divergencia}", chave, inicio, r.Divergencia);

            return r;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (NexusApiException ex) when (ex.ErroDeAutenticacao)
        {
            throw;
        }
        catch (Exception ex)
        {
            LogErro.Registrar(log, ex, $"{chave} {inicio:MM/yyyy}: erro ao carregar o mês");
            await controle.MarcarMesAsync(ctx.Id, chave, inicio, null, 0, ok: false, ex.Message, CancellationToken.None);
            return null;
        }
    }

    public async Task<ResultadoCarga?> CarregarAbertosAsync(ContextoEmpresa ctx, CancellationToken ct)
    {
        try
        {
            var total = new ResultadoCarga();

            var statusPagar = _opcoes.StatusAbertoPagar.Select(s => new KeyValuePair<string, string>("status", s)).ToList();
            var pagar = await carregador.CarregarAsync(ctx, Lado.Pagar, statusPagar, false, ct);
            Registrar("conta-pagar", string.Join(",", _opcoes.StatusAbertoPagar), pagar);
            total.Somar(pagar);

            foreach (var s in _opcoes.StatusAbertoReceber)
            {
                var receber = await carregador.CarregarAsync(ctx, Lado.Receber, [new("status", s)], false, ct);
                Registrar("contareceber", s, receber);
                total.Somar(receber);
            }

            return total.Conferido ? total : null;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (NexusApiException ex) when (ex.ErroDeAutenticacao)
        {
            throw;
        }
        catch (Exception ex)
        {
            LogErro.Registrar(log, ex, "Erro ao carregar os títulos em aberto");
            return null;
        }
    }

    private void Registrar(string endpoint, string status, ResultadoCarga r)
    {
        if (r.Conferido)
            log.LogInformation("{Endpoint} em aberto (status={Status}): {Total} títulos OK ({Ins} novos, {Atu} atualizados)",
                endpoint, status, r.Gravados, r.Inseridos, r.Atualizados);
        else
            log.LogWarning("{Endpoint} em aberto (status={Status}): divergência. {Divergencia}", endpoint, status, r.Divergencia);
    }
}
