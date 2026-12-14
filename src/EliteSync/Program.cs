using Dapper;
using EliteFinanceiro.Shared.Seguranca;
using EliteSync;
using EliteSync.Api;
using EliteSync.Cli;
using EliteSync.Data;
using EliteSync.Infra;
using EliteSync.Sync;
using Microsoft.Extensions.Logging.Console;
using Npgsql;

var modoComando = args.Length > 0 && args[0] == "empresa";

var builder = Host.CreateApplicationBuilder(modoComando ? [] : args);

builder.Logging.ClearProviders();
builder.Logging.AddSimpleConsole(o =>
{
    o.SingleLine = true;
    o.IncludeScopes = true;
    o.TimestampFormat = "dd/MM/yyyy HH:mm:ss ";
    o.ColorBehavior = LoggerColorBehavior.Disabled;
});
if (modoComando) builder.Logging.SetMinimumLevel(LogLevel.Warning);

builder.Services.AddOptions<NexusOptions>()
    .Bind(builder.Configuration.GetSection(NexusOptions.Secao))
    .Validate(o => NexusClient.UrlSegura(o.BaseUrl), "Nexus:BaseUrl precisa ser https (http só é aceito para localhost) e não pode conter usuário/senha")
    .ValidateOnStart();

builder.Services.AddOptions<SyncOptions>()
    .Bind(builder.Configuration.GetSection(SyncOptions.Secao))
    .PostConfigure(o =>
    {
        if (o.StatusAbertoPagar.Length == 0) o.StatusAbertoPagar = ["A", "P"];
        if (o.StatusAbertoReceber.Length == 0) o.StatusAbertoReceber = ["ABERTA", "PARCIAL"];
    })
    .Validate(o => o.DataInicioCarga <= DateOnly.FromDateTime(DateTime.Today), "Sync:DataInicioCarga está no futuro")
    .ValidateOnStart();

var connectionString = builder.Configuration.GetConnectionString("Postgres");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("ConnectionStrings:Postgres não configurada");

var csb = new NpgsqlConnectionStringBuilder(connectionString)
{
    ApplicationName = modoComando ? "EliteSync-cli" : "EliteSync",
    Timezone = "America/Sao_Paulo",
};
builder.Services.AddSingleton(_ => new NpgsqlDataSourceBuilder(csb.ConnectionString).Build());

var cifra = new CifraToken(builder.Configuration["Seguranca:ChaveTokens"]);
builder.Services.AddSingleton(cifra);

DefaultTypeMap.MatchNamesWithUnderscores = true;

builder.Services.Configure<HostOptions>(o => o.ShutdownTimeout = TimeSpan.FromSeconds(30));

builder.Services.AddSingleton<EmpresaRepository>();
builder.Services.AddSingleton<ContaPagarRepository>();
builder.Services.AddSingleton<ContaReceberRepository>();
builder.Services.AddSingleton<SyncControleRepository>();
builder.Services.AddSingleton<FabricaContextoEmpresa>();
builder.Services.AddSingleton<CarregadorTitulos>();
builder.Services.AddSingleton<CargaInicialService>();
builder.Services.AddSingleton<ModoTesteService>();
if (!modoComando) builder.Services.AddHostedService<Worker>();

var host = builder.Build();

if (modoComando)
{
    using var cts = new CancellationTokenSource();
    Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };
    return await EmpresaComando.ExecutarAsync(args, host.Services, cts.Token);
}

await host.RunAsync();
return Environment.ExitCode;
