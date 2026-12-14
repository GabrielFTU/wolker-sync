using System.Security.Cryptography;
using System.Text;

namespace EliteFinanceiro.Shared.Seguranca;

public sealed class CifraToken
{
    private const byte Versao = 1;
    private const int TamanhoNonce = 12;
    private const int TamanhoTag = 16;
    private const int TamanhoMaximoToken = 1000;

    private readonly byte[] _chave;

    public CifraToken(string? chaveBase64)
    {
        if (string.IsNullOrWhiteSpace(chaveBase64))
            throw new InvalidOperationException("Chave de criptografia dos tokens não configurada (ELITE_CHAVE_TOKENS).");

        byte[] chave;
        try
        {
            chave = Convert.FromBase64String(chaveBase64.Trim());
        }
        catch (FormatException)
        {
            throw new InvalidOperationException("ELITE_CHAVE_TOKENS não é base64 válido. Gere com: openssl rand -base64 32");
        }

        if (chave.Length != 32)
            throw new InvalidOperationException("ELITE_CHAVE_TOKENS precisa ter 32 bytes (256 bits). Gere com: openssl rand -base64 32");

        _chave = chave;
    }

    public byte[] Cifrar(string token, string cnpj)
    {
        ValidarToken(token);
        var texto = Encoding.UTF8.GetBytes(token);
        var nonce = RandomNumberGenerator.GetBytes(TamanhoNonce);
        var tag = new byte[TamanhoTag];
        var cifrado = new byte[texto.Length];

        using (var aes = new AesGcm(_chave, TamanhoTag))
            aes.Encrypt(nonce, texto, cifrado, tag, DadosAssociados(cnpj));

        CryptographicOperations.ZeroMemory(texto);

        var resultado = new byte[1 + TamanhoNonce + TamanhoTag + cifrado.Length];
        resultado[0] = Versao;
        nonce.CopyTo(resultado, 1);
        tag.CopyTo(resultado, 1 + TamanhoNonce);
        cifrado.CopyTo(resultado, 1 + TamanhoNonce + TamanhoTag);
        return resultado;
    }

    public string Decifrar(byte[] dados, string cnpj)
    {
        if (dados.Length < 1 + TamanhoNonce + TamanhoTag || dados[0] != Versao)
            throw new CryptographicException("Token cifrado em formato desconhecido.");

        var nonce = dados.AsSpan(1, TamanhoNonce);
        var tag = dados.AsSpan(1 + TamanhoNonce, TamanhoTag);
        var cifrado = dados.AsSpan(1 + TamanhoNonce + TamanhoTag);
        var texto = new byte[cifrado.Length];

        try
        {
            using var aes = new AesGcm(_chave, TamanhoTag);
            aes.Decrypt(nonce, cifrado, tag, texto, DadosAssociados(cnpj));
            return Encoding.UTF8.GetString(texto);
        }
        catch (CryptographicException)
        {
            throw new CryptographicException(
                "Não foi possível decifrar o token: a chave ELITE_CHAVE_TOKENS mudou ou o registro foi alterado. Cadastre o token de novo.");
        }
        finally
        {
            CryptographicOperations.ZeroMemory(texto);
        }
    }

    public static string FinalVisivel(string token) =>
        token.Length <= 8 ? "****" : "…" + token[^4..];

    public static void ValidarToken(string token)
    {
        if (string.IsNullOrEmpty(token))
            throw new ArgumentException("Token vazio.");
        if (token.Length > TamanhoMaximoToken)
            throw new ArgumentException("Token longo demais.");
        if (token.Any(c => char.IsControl(c) || char.IsWhiteSpace(c)))
            throw new ArgumentException("Token contém espaços ou caracteres de controle.");
    }

    private static byte[] DadosAssociados(string cnpj) => Encoding.UTF8.GetBytes("elite-token:" + cnpj);
}
