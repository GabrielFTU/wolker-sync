namespace EliteFinanceiro.Shared;

public static class Cnpj
{
    public static string Normalizar(string? valor) =>
        new((valor ?? "").Where(char.IsAsciiDigit).ToArray());

    public static bool Valido(string? valor)
    {
        var c = Normalizar(valor);
        if (c.Length != 14 || c.Distinct().Count() == 1) return false;

        static int Digito(string baseNumeros, int[] pesos)
        {
            var soma = 0;
            for (var i = 0; i < pesos.Length; i++) soma += (baseNumeros[i] - '0') * pesos[i];
            var resto = soma % 11;
            return resto < 2 ? 0 : 11 - resto;
        }

        int[] pesos1 = [5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2];
        int[] pesos2 = [6, 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2];
        return Digito(c, pesos1) == c[12] - '0' && Digito(c, pesos2) == c[13] - '0';
    }

    public static string Formatar(string? valor)
    {
        var c = Normalizar(valor);
        return c.Length == 14 ? $"{c[..2]}.{c[2..5]}.{c[5..8]}/{c[8..12]}-{c[12..]}" : c;
    }
}
