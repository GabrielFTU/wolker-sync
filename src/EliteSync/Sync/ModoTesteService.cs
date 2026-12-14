using System.Text;
using EliteSync.Api.Models;
using EliteSync.Data;
using EliteSync.Infra;
using Microsoft.Extensions.Options;

namespace EliteSync.Sync;

public sealed class ModoTesteService(
    CargaInicialService cargaInicial,
    ContaPagarRepository pagarRepo,
    ContaReceberRepository receberRepo,
    SyncControleRepository controle,
    IOptions<SyncOptions> opcoes,
    ILogger<ModoTesteService> log)
{
    private readonly SyncOptions _opcoes = opcoes.Value;

    public async Task<bool> ExecutarAsync(ContextoEmpresa ctx, CancellationToken ct)
    {
        var mes = Fuso.InicioDoMes(_opcoes.DataInicioCarga);
        var execucao = await controle.IniciarExecucaoAsync("teste", ctx.Id, ct);
        var requisicoesAntes = ctx.Nexus.Requisicoes;
        var resultados = new Dictionary<Lado, ResultadoCarga?>();

        log.LogWarning("MODO TESTE: carregando só {Mes:MM/yyyy} de pagar e receber.", mes);

        try
        {
            foreach (var lado in CargaInicialService.Lados)
                resultados[lado] = await cargaInicial.CarregarMesAsync(ctx, lado, mes, coletarAmostras: true, ct);

            var pagar = resultados[Lado.Pagar];
            var receber = resultados[Lado.Receber];
            var e = ctx.Nome;

            Secao($"{e} — conta-pagar — lista (primeiro item)", pagar?.Amostras?.Primeiro);
            Secao($"{e} — conta-pagar — item com baixas", pagar?.Amostras?.ComBaixa ?? "(nenhum título do mês tem baixas)");
            Secao($"{e} — conta-pagar — item com apropriação e centro de custo", pagar?.Amostras?.ComApropriacao ?? "(nenhum no mês)");
            Secao($"{e} — contareceber — lista (primeiro item)", receber?.Amostras?.Primeiro);
            Secao($"{e} — contareceber — item com baixas", receber?.Amostras?.ComBaixa ?? "(nenhum título do mês tem baixas)");

            var uuidPagar = pagar?.Amostras?.ComBaixaUuid ?? pagar?.Amostras?.PrimeiroUuid;
            var uuidReceber = receber?.Amostras?.ComBaixaUuid ?? receber?.Amostras?.PrimeiroUuid;
            if (uuidPagar is not null)
                Secao($"{e} — GET /{EndpointsNexus.DetalhePagar(uuidPagar)}", await ObterAsync(ctx, EndpointsNexus.DetalhePagar(uuidPagar), ct));
            if (uuidReceber is not null)
            {
                Secao($"{e} — GET /{EndpointsNexus.DetalheReceberV0(uuidReceber)}", await ObterAsync(ctx, EndpointsNexus.DetalheReceberV0(uuidReceber), ct));
                Secao($"{e} — GET /{EndpointsNexus.DetalheReceberV1(uuidReceber)}", await ObterAsync(ctx, EndpointsNexus.DetalheReceberV1(uuidReceber), ct));
            }

            var relatorio = new StringBuilder();
            relatorio.AppendLine($"Empresa: {e}");
            relatorio.AppendLine($"Mês carregado: {mes:MM/yyyy} (por data de emissão)");
            foreach (var (lado, r) in resultados)
            {
                relatorio.AppendLine(r is null
                    ? $"  {EndpointsNexus.Chave(lado),-13} ERRO (veja o log acima)"
                    : $"  {EndpointsNexus.Chave(lado),-13} API={r.TotalApi}  gravados={r.Gravados}  novos={r.Inseridos}  atualizados={r.Atualizados}  " +
                      $"iguais={r.Inalterados}  falhas_leitura={r.FalhasLeitura}  => {(r.Conferido ? "OK" : "DIVERGENTE")}");
            }

            relatorio.AppendLine();
            relatorio.AppendLine("Filtro de status (total informado pela Nexus, sem filtro de data):");
            await ContarFiltroAsync(ctx, relatorio, EndpointsNexus.ListaPagar, "status=A&status=P",
                [new("status", "A"), new("status", "P")], ct);
            foreach (var s in new[] { "ABERTA", "PARCIAL", "A", "P" })
                await ContarFiltroAsync(ctx, relatorio, EndpointsNexus.ListaReceber, $"status={s}", [new("status", s)], ct);
            relatorio.AppendLine($"  (configurado hoje: pagar {string.Join(",", _opcoes.StatusAbertoPagar)}; " +
                                 $"receber {string.Join(",", _opcoes.StatusAbertoReceber)})");

            relatorio.AppendLine();
            relatorio.AppendLine("Mapeamento tipo/status (valor da API -> normalizado). 'OUTRO' = não reconhecido, precisa ajustar:");
            AdicionarContagens(relatorio, "conta_pagar", await pagarRepo.ContarTiposStatusAsync(ctx.Id, ct));
            AdicionarContagens(relatorio, "conta_receber", await receberRepo.ContarTiposStatusAsync(ctx.Id, ct));

            relatorio.AppendLine();
            relatorio.AppendLine($"Requisições à Nexus: {ctx.Nexus.Requisicoes - requisicoesAntes}");
            Secao($"RESUMO DO MODO TESTE — {e}", relatorio.ToString(), json: false);

            var ok = resultados.Values.All(r => r is { Conferido: true });
            await controle.FinalizarExecucaoAsync(execucao, ok ? "ok" : "erro", ctx.Nexus.Requisicoes - requisicoesAntes,
                resultados.Values.Sum(r => r?.Inseridos ?? 0), resultados.Values.Sum(r => r?.Atualizados ?? 0),
                ok ? null : "Modo teste com divergência ou erro");
            return ok;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            await controle.FinalizarExecucaoAsync(execucao, "cancelado", ctx.Nexus.Requisicoes - requisicoesAntes, 0, 0, "Interrompido");
            throw;
        }
        catch (Exception ex)
        {
            LogErro.Registrar(log, ex, "Modo teste falhou");
            await controle.FinalizarExecucaoAsync(execucao, "erro", ctx.Nexus.Requisicoes - requisicoesAntes, 0, 0, ex.Message);
            return false;
        }
    }

    public async Task ConferirEntreEmpresasAsync(int quantidadeEmpresas, CancellationToken ct)
    {
        if (quantidadeEmpresas < 2) return;
        var (pagar, receber) = await receberRepo.ContarUuidsRepetidosEntreEmpresasAsync(ct);
        var texto = pagar == 0 && receber == 0
            ? "OK: nenhum título aparece em mais de uma empresa. Cada token enxerga só os títulos do próprio CNPJ."
            : $"ATENÇÃO: {pagar} títulos a pagar e {receber} a receber aparecem em mais de uma empresa.\n" +
              "Os tokens provavelmente enxergam a mesma base. Os totais consolidados ficariam duplicados.\n" +
              "Não suba a sincronização completa antes de conversarmos sobre isso.";
        Secao("CONFERÊNCIA ENTRE EMPRESAS", texto, json: false);
    }

    private static async Task<string> ObterAsync(ContextoEmpresa ctx, string caminho, CancellationToken ct)
    {
        try
        {
            return await ctx.Nexus.ObterJsonAsync(caminho, ct) ?? "(404 — não encontrado)";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return $"(erro: {ex.Message})";
        }
    }

    private static async Task ContarFiltroAsync(ContextoEmpresa ctx, StringBuilder sb, string caminho, string descricao,
        IReadOnlyList<KeyValuePair<string, string>> filtros, CancellationToken ct)
    {
        try
        {
            var total = await ctx.Nexus.ContarAsync(caminho, filtros, ct);
            sb.AppendLine($"  {caminho,-16} {descricao,-20} total={total}");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            sb.AppendLine($"  {caminho,-16} {descricao,-20} ERRO: {ex.Message}");
        }
    }

    private static void AdicionarContagens(StringBuilder sb, string tabela, IReadOnlyList<ContagemTipoStatus> linhas)
    {
        foreach (var l in linhas)
            sb.AppendLine($"  {tabela,-14} {l.Campo,-7} {l.ValorApi ?? "(nulo)",-28} -> {l.Normalizado,-18} {l.Quantidade,8}" +
                          (l.Normalizado == "OUTRO" ? "   <== NÃO RECONHECIDO" : ""));
    }

    private static void Secao(string titulo, string? conteudo, bool json = true)
    {
        var texto = conteudo ?? "(sem dados)";
        if (json && texto.StartsWith('{'))
        {
            try { texto = LeituraJson.Indentar(texto); } catch { }
        }
        var linha = new string('=', 78);
        Console.Out.WriteLine();
        Console.Out.WriteLine(linha);
        Console.Out.WriteLine($"== {titulo}");
        Console.Out.WriteLine(linha);
        Console.Out.WriteLine(texto);
        Console.Out.Flush();
    }
}
