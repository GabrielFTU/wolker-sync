using System.Diagnostics;
using System.Net;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using EliteSync.Api.Models;
using EliteSync.Infra;
using Microsoft.Extensions.Options;

namespace EliteSync.Api;

public sealed class NexusClient : IDisposable
{
    private static readonly TimeSpan[] Esperas =
        [TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(8), TimeSpan.FromSeconds(16), TimeSpan.FromSeconds(32)];

    private static readonly TimeSpan EsperaMaximaRetryAfter = TimeSpan.FromMinutes(2);

    private const long TamanhoMaximoResposta = 64L * 1024 * 1024;

    public static bool UrlSegura(string baseUrl) =>
        Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback))
        && string.IsNullOrEmpty(uri.UserInfo);

    private readonly HttpClient _http;
    private readonly NexusOptions _opcoes;
    private readonly ILogger<NexusClient> _log;
    private readonly SemaphoreSlim _ritmo = new(1, 1);
    private readonly TimeSpan _intervalo;
    private long _ultimaRequisicao;
    private int _requisicoes;

    public NexusClient(IOptions<NexusOptions> opcoes, ILogger<NexusClient> log)
    {
        _opcoes = opcoes.Value;
        _log = log;
        _intervalo = TimeSpan.FromMilliseconds(Math.Max(0, _opcoes.IntervaloEntreRequisicoesMs));

        _http = new HttpClient(new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            AutomaticDecompression = DecompressionMethods.All,
            AllowAutoRedirect = false,
        })
        {
            BaseAddress = new Uri(_opcoes.BaseUrl.TrimEnd('/') + "/"),
            Timeout = Timeout.InfiniteTimeSpan,
            MaxResponseContentBufferSize = TamanhoMaximoResposta,
        };
        _http.DefaultRequestHeaders.Add("token", _opcoes.Token);
        _http.DefaultRequestHeaders.Accept.ParseAdd("application/json");
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("EliteSync/1.0");
    }

    public int Requisicoes => Volatile.Read(ref _requisicoes);

    public int TamanhoPagina => Math.Clamp(_opcoes.TamanhoPagina, 1, 100);

    public async IAsyncEnumerable<PaginaNexus> PaginarAsync(
        string caminho,
        IReadOnlyList<KeyValuePair<string, string>> filtros,
        [EnumeratorCancellation] CancellationToken ct)
    {
        var pageSize = TamanhoPagina;
        long first = 1;
        while (true)
        {
            var url = MontarUrl(caminho, filtros, first, pageSize);
            var corpo = await EnviarAsync(url, permitir404: false, ct) ?? "";
            var pagina = PaginaNexus.DeJson(corpo);
            yield return pagina;

            if (!pagina.HasMore || pagina.Itens.Count == 0) yield break;
            first += pageSize;
        }
    }

    public ConsultaPaginada Itens(string caminho, IReadOnlyList<KeyValuePair<string, string>> filtros) =>
        new(this, caminho, filtros);

    public async Task<long> ContarAsync(string caminho, IReadOnlyList<KeyValuePair<string, string>> filtros, CancellationToken ct)
    {
        var corpo = await EnviarAsync(MontarUrl(caminho, filtros, 1, 1), permitir404: false, ct) ?? "";
        return PaginaNexus.DeJson(corpo).Total;
    }

    public async Task<string?> ObterJsonAsync(string caminho, CancellationToken ct) =>
        await EnviarAsync(caminho.TrimStart('/'), permitir404: true, ct);

    private async Task<string?> EnviarAsync(string url, bool permitir404, CancellationToken ct)
    {
        for (var tentativa = 1; ; tentativa++)
        {
            await AguardarVezAsync(ct);
            Interlocked.Increment(ref _requisicoes);

            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(Math.Max(5, _opcoes.TimeoutSegundos)));
            var sw = Stopwatch.StartNew();

            TimeSpan? retryAfter = null;
            string motivo;
            try
            {
                using var resposta = await _http.GetAsync(url, cts.Token);
                var corpo = await resposta.Content.ReadAsStringAsync(cts.Token);
                var status = (int)resposta.StatusCode;
                _log.LogDebug("GET {Url} -> {Status} em {Ms} ms ({Bytes} bytes)", url, status, sw.ElapsedMilliseconds, corpo.Length);

                if (resposta.IsSuccessStatusCode) return corpo;
                if (status == 404 && permitir404) return null;

                if (status != 429 && status < 500)
                    throw new NexusApiException(status, NexusApiException.LerMensagem(corpo), url);

                motivo = $"HTTP {status}: {NexusApiException.LerMensagem(corpo)}";
                retryAfter = LerRetryAfter(resposta);
                if (tentativa > Esperas.Length)
                    throw new NexusApiException(status, NexusApiException.LerMensagem(corpo), url);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                motivo = $"timeout após {sw.ElapsedMilliseconds} ms";
                if (tentativa > Esperas.Length) throw new TimeoutException($"Nexus não respondeu em {url} após {tentativa} tentativas");
            }
            catch (HttpRequestException ex)
            {
                motivo = $"falha de rede: {ex.Message}";
                if (tentativa > Esperas.Length) throw;
            }

            var espera = retryAfter ?? Esperas[tentativa - 1];
            _log.LogWarning("GET {Url} falhou ({Motivo}). Nova tentativa {Tentativa}/{Max} em {Espera}s",
                url, motivo, tentativa, Esperas.Length, (int)espera.TotalSeconds);
            await Task.Delay(espera, ct);
        }
    }

    private async Task AguardarVezAsync(CancellationToken ct)
    {
        await _ritmo.WaitAsync(ct);
        try
        {
            if (_ultimaRequisicao != 0)
            {
                var decorrido = Stopwatch.GetElapsedTime(_ultimaRequisicao);
                if (decorrido < _intervalo)
                    await Task.Delay(_intervalo - decorrido, ct);
            }
            _ultimaRequisicao = Stopwatch.GetTimestamp();
        }
        finally
        {
            _ritmo.Release();
        }
    }

    private static TimeSpan? LerRetryAfter(HttpResponseMessage resposta)
    {
        var ra = resposta.Headers.RetryAfter;
        TimeSpan? espera = ra?.Delta ?? (ra?.Date is { } data ? data - DateTimeOffset.UtcNow : null);
        if (espera is null || espera <= TimeSpan.Zero) return null;
        return espera > EsperaMaximaRetryAfter ? EsperaMaximaRetryAfter : espera;
    }

    private static string MontarUrl(string caminho, IReadOnlyList<KeyValuePair<string, string>> filtros, long first, int pageSize)
    {
        var sb = new StringBuilder(caminho.TrimStart('/'));
        sb.Append("?first=").Append(first).Append("&pageSize=").Append(pageSize);
        foreach (var (chave, valor) in filtros)
            sb.Append('&').Append(Uri.EscapeDataString(chave)).Append('=').Append(Uri.EscapeDataString(valor));
        return sb.ToString();
    }

    public void Dispose()
    {
        _http.Dispose();
        _ritmo.Dispose();
    }
}

public sealed class ConsultaPaginada(NexusClient cliente, string caminho, IReadOnlyList<KeyValuePair<string, string>> filtros)
    : IAsyncEnumerable<JsonElement>
{
    public long? Total { get; private set; }

    public async IAsyncEnumerator<JsonElement> GetAsyncEnumerator(CancellationToken ct = default)
    {
        await foreach (var pagina in cliente.PaginarAsync(caminho, filtros, ct))
        {
            Total ??= pagina.Total;
            foreach (var item in pagina.Itens)
                yield return item;
        }
    }
}
