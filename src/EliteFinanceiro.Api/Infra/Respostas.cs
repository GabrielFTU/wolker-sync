namespace EliteFinanceiro.Api.Infra;

public static class Respostas
{
    public static IResult Erro(int status, string mensagem) =>
        Results.Json(new { mensagem }, statusCode: status);
}
