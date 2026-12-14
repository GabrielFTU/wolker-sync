using System.Security.Cryptography;
using System.Text;

namespace EliteFinanceiro.Api.Seguranca;

public static class Senhas
{
    private const string Algoritmo = "pbkdf2-sha256";
    private const int Iteracoes = 600_000;
    private const int TamanhoSal = 16;
    private const int TamanhoHash = 32;
    public const int TamanhoMinimo = 10;
    public const int TamanhoMaximo = 200;

    private static readonly string HashFicticio = Gerar(Convert.ToBase64String(RandomNumberGenerator.GetBytes(24)));

    public static string Gerar(string senha)
    {
        var sal = RandomNumberGenerator.GetBytes(TamanhoSal);
        var hash = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(senha), sal, Iteracoes, HashAlgorithmName.SHA256, TamanhoHash);
        return $"{Algoritmo}${Iteracoes}${Convert.ToBase64String(sal)}${Convert.ToBase64String(hash)}";
    }

    public static bool Conferir(string? senha, string? armazenado)
    {
        var alvo = armazenado ?? HashFicticio;
        var ok = ConferirFormato(senha ?? "", alvo);
        return ok && armazenado is not null;
    }

    private static bool ConferirFormato(string senha, string armazenado)
    {
        var partes = armazenado.Split('$');
        if (partes.Length != 4 || partes[0] != Algoritmo || !int.TryParse(partes[1], out var iteracoes) || iteracoes < 1)
            return false;
        try
        {
            var sal = Convert.FromBase64String(partes[2]);
            var esperado = Convert.FromBase64String(partes[3]);
            var calculado = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(senha), sal, iteracoes, HashAlgorithmName.SHA256, esperado.Length);
            return CryptographicOperations.FixedTimeEquals(calculado, esperado);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    public static string? ProblemaNaNovaSenha(string? senha)
    {
        if (string.IsNullOrEmpty(senha) || senha.Length < TamanhoMinimo)
            return $"A senha precisa ter pelo menos {TamanhoMinimo} caracteres.";
        if (senha.Length > TamanhoMaximo)
            return $"A senha pode ter no máximo {TamanhoMaximo} caracteres.";
        if (senha.Distinct().Count() < 4)
            return "A senha é fraca demais: use caracteres variados.";
        return null;
    }
}
