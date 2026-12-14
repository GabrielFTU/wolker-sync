using EliteSync.Api.Models;

namespace EliteSync.Infra;

public static class LogErro
{
    public static void Registrar(ILogger log, Exception ex, string contexto)
    {
        if (ex is NexusApiException or TimeoutException or HttpRequestException)
            log.LogError("{Contexto}: {Erro}", contexto, ex.Message);
        else
            log.LogError(ex, "{Contexto}", contexto);
    }
}
