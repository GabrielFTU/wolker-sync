using System.Text.Json;
using EliteFinanceiro.Shared;

namespace EliteFinanceiro.Api.Nexus;

public sealed record ResultadoTeste(bool Ok, string Mensagem);

public sealed class TestadorNexus(IHttpClientFactory fabrica, ILogger<TestadorNexus> log)
{
    public const string NomeCliente = "nexus";

    private sealed class FalhaNexus(string mensagem) : Exception(mensagem);

    public async Task<ResultadoTeste> TestarAsync(string token, CancellationToken ct)
    {
        var http = fabrica.CreateClient(NomeCliente);
        try
        {
            var pagar = await ContarAsync(http, NexusUrl.ListaPagar, token, ct);
            var receber = await ContarAsync(http, NexusUrl.ListaReceber, token, ct);
            return new(true, $"Conexão OK: {pagar} títulos a pagar e {receber} a receber");
        }
        catch (FalhaNexus ex)
        {
            return new(false, ex.Message);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return new(false, "A Nexus não respondeu a tempo. Tente de novo em instantes.");
        }
        catch (HttpRequestException ex)
        {
            log.LogWarning("Falha de rede ao testar token na Nexus: {Erro}", ex.Message);
            return new(false, "Não foi possível conectar à Nexus. Verifique a internet do servidor.");
        }
    }

    private static async Task<long> ContarAsync(HttpClient http, string caminho, string token, CancellationToken ct)
    {
        using var requisicao = new HttpRequestMessage(HttpMethod.Get, caminho + "?first=1&pageSize=1");
        requisicao.Headers.TryAddWithoutValidation("token", token);
        using var resposta = await http.SendAsync(requisicao, ct);
        var status = (int)resposta.StatusCode;

        if (status is 401 or 403) throw new FalhaNexus($"Token recusado pela Nexus (HTTP {status}).");
        if (status == 429) throw new FalhaNexus("A Nexus limitou as requisições deste token. Aguarde 1 minuto e teste de novo.");
        if (!resposta.IsSuccessStatusCode) throw new FalhaNexus($"A Nexus respondeu HTTP {status}. Tente de novo mais tarde.");

        var corpo = await resposta.Content.ReadAsStringAsync(ct);
        try
        {
            using var doc = JsonDocument.Parse(corpo);
            var raiz = doc.RootElement;
            if (raiz.ValueKind == JsonValueKind.Object)
            {
                foreach (var p in raiz.EnumerateObject())
                {
                    if (!p.NameEquals("total") && !string.Equals(p.Name, "total", StringComparison.OrdinalIgnoreCase)) continue;
                    if (p.Value.ValueKind == JsonValueKind.Number && p.Value.TryGetInt64(out var n)) return n;
                    if (p.Value.ValueKind == JsonValueKind.String && long.TryParse(p.Value.GetString(), out var s)) return s;
                }
            }
        }
        catch (JsonException)
        {
        }
        throw new FalhaNexus("A Nexus respondeu num formato inesperado.");
    }
}
