using System.Text;
using EliteFinanceiro.Shared;
using EliteFinanceiro.Shared.Seguranca;
using EliteSync.Data;
using EliteSync.Sync;

namespace EliteSync.Cli;

public static class EmpresaComando
{
    private const string Ajuda = """
        Uso:
          empresa listar
          empresa salvar    --cnpj <CNPJ> --nome "<Nome>" [--sem-testar]
          empresa testar    --cnpj <CNPJ>
          empresa ativar    --cnpj <CNPJ>
          empresa desativar --cnpj <CNPJ>

        O token é pedido depois (não aparece na tela) e nunca é passado como argumento.
        Para enviar por pipe:  printf '%s' "$TOKEN" | docker compose run --rm -T elitesync empresa salvar ...
        """;

    public static async Task<int> ExecutarAsync(string[] args, IServiceProvider servicos, CancellationToken ct)
    {
        Console.OutputEncoding = Encoding.UTF8;
        if (args.Length < 2)
        {
            Console.WriteLine(Ajuda);
            return 1;
        }

        try
        {
            var repo = servicos.GetRequiredService<EmpresaRepository>();
            return args[1] switch
            {
                "listar" => await ListarAsync(repo, ct),
                "salvar" => await SalvarAsync(args, repo, servicos, ct),
                "testar" => await TestarAsync(args, repo, servicos, ct),
                "ativar" => await DefinirAtivoAsync(args, repo, true, ct),
                "desativar" => await DefinirAtivoAsync(args, repo, false, ct),
                _ => Erro($"Comando desconhecido: {args[1]}\n\n{Ajuda}"),
            };
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or System.Security.Cryptography.CryptographicException)
        {
            return Erro(ex.Message);
        }
    }

    private static async Task<int> ListarAsync(EmpresaRepository repo, CancellationToken ct)
    {
        var lista = await repo.ListarAsync(somenteAtivas: false, ct);
        if (lista.Count == 0)
        {
            Console.WriteLine("Nenhuma empresa cadastrada.");
            return 0;
        }

        Console.WriteLine($"{"ID",-3} {"CNPJ",-18} {"NOME",-30} {"ATIVA",-5} {"TOKEN",-10} {"ÚLTIMO TESTE"}");
        foreach (var e in lista)
        {
            var teste = e.UltimoTesteEm is null ? "-"
                : $"{(e.UltimoTesteOk == true ? "OK" : "FALHOU")} em {e.UltimoTesteEm.Value.ToLocalTime():dd/MM/yyyy HH:mm} — {e.UltimoTesteMensagem}";
            Console.WriteLine($"{e.Id,-3} {Cnpj.Formatar(e.Cnpj),-18} {Cortar(e.Nome, 30),-30} {(e.Ativo ? "sim" : "não"),-5} " +
                              $"{e.TokenFinal ?? "(sem)",-10} {teste}");
        }
        return 0;
    }

    private static async Task<int> SalvarAsync(string[] args, EmpresaRepository repo, IServiceProvider servicos, CancellationToken ct)
    {
        var cnpj = LerCnpj(args);
        var existente = await repo.ObterPorCnpjAsync(cnpj, ct);
        var nome = Opcao(args, "--nome")?.Trim();
        if (string.IsNullOrEmpty(nome)) nome = existente?.Nome;
        if (string.IsNullOrEmpty(nome)) return Erro("Informe --nome \"<Nome da empresa>\".");
        if (nome.Length > 120) return Erro("Nome longo demais (máximo 120 caracteres).");

        var token = LerTokenSecreto();
        CifraToken.ValidarToken(token);

        bool? testeOk = null;
        string? testeMensagem = null;
        if (!args.Contains("--sem-testar"))
        {
            var fabrica = servicos.GetRequiredService<FabricaContextoEmpresa>();
            using var cliente = fabrica.CriarCliente(token);
            Console.WriteLine("Testando o token na Nexus...");
            (testeOk, testeMensagem) = await fabrica.TestarAsync(cliente, ct);
            Console.WriteLine(testeMensagem);
            if (testeOk != true)
                return Erro("Token NÃO salvo. Confira o token ou use --sem-testar se a Nexus estiver fora do ar.");
        }

        var cifra = servicos.GetRequiredService<CifraToken>();
        var id = await repo.SalvarAsync(cnpj, nome, cifra.Cifrar(token, cnpj), CifraToken.FinalVisivel(token),
            testeOk, testeMensagem, ct);

        Console.WriteLine($"{(existente is null ? "Empresa cadastrada" : "Empresa atualizada")}: " +
                          $"{nome} ({Cnpj.Formatar(cnpj)}), id {id}, token {CifraToken.FinalVisivel(token)}.");
        return 0;
    }

    private static async Task<int> TestarAsync(string[] args, EmpresaRepository repo, IServiceProvider servicos, CancellationToken ct)
    {
        var cnpj = LerCnpj(args);
        var empresa = await repo.ObterPorCnpjAsync(cnpj, ct);
        if (empresa is null) return Erro($"CNPJ {Cnpj.Formatar(cnpj)} não cadastrado.");

        var fabrica = servicos.GetRequiredService<FabricaContextoEmpresa>();
        using var ctx = fabrica.Criar(empresa);
        var (ok, mensagem) = await fabrica.TestarERegistrarAsync(ctx, ct);
        Console.WriteLine($"{ctx.Nome}: {mensagem}");
        return ok ? 0 : 1;
    }

    private static async Task<int> DefinirAtivoAsync(string[] args, EmpresaRepository repo, bool ativo, CancellationToken ct)
    {
        var cnpj = LerCnpj(args);
        if (!await repo.DefinirAtivoAsync(cnpj, ativo, ct)) return Erro($"CNPJ {Cnpj.Formatar(cnpj)} não cadastrado.");
        Console.WriteLine($"Empresa {Cnpj.Formatar(cnpj)} {(ativo ? "ativada" : "desativada")}.");
        return 0;
    }

    private static string LerCnpj(string[] args)
    {
        var valor = Opcao(args, "--cnpj") ?? throw new ArgumentException("Informe --cnpj <CNPJ>.");
        if (!Cnpj.Valido(valor)) throw new ArgumentException($"CNPJ inválido: {valor}");
        return Cnpj.Normalizar(valor);
    }

    private static string? Opcao(string[] args, string nome)
    {
        var i = Array.IndexOf(args, nome);
        return i >= 0 && i + 1 < args.Length && !args[i + 1].StartsWith("--") ? args[i + 1] : null;
    }

    private static string LerTokenSecreto()
    {
        if (Console.IsInputRedirected)
            return (Console.In.ReadLine() ?? "").Trim();

        Console.Write("Cole o token da Nexus (não aparece na tela) e tecle Enter: ");
        var sb = new StringBuilder();
        while (true)
        {
            var tecla = Console.ReadKey(intercept: true);
            if (tecla.Key == ConsoleKey.Enter) break;
            if (tecla.Key == ConsoleKey.Backspace)
            {
                if (sb.Length > 0) sb.Length--;
                continue;
            }
            if (!char.IsControl(tecla.KeyChar)) sb.Append(tecla.KeyChar);
        }
        Console.WriteLine();
        return sb.ToString().Trim();
    }

    private static string Cortar(string texto, int max) => texto.Length <= max ? texto : texto[..(max - 1)] + "…";

    private static int Erro(string mensagem)
    {
        Console.Error.WriteLine(mensagem);
        return 1;
    }
}
