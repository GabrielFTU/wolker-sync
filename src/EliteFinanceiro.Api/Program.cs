using System.Net;
using System.Threading.RateLimiting;
using Dapper;
using EliteFinanceiro.Api.Dados;
using EliteFinanceiro.Api.Endpoints;
using EliteFinanceiro.Api.Infra;
using EliteFinanceiro.Api.Nexus;
using EliteFinanceiro.Api.Seguranca;
using EliteFinanceiro.Shared;
using EliteFinanceiro.Shared.Seguranca;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Npgsql;

DefaultTypeMap.MatchNamesWithUnderscores = true;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddSimpleConsole(o =>
{
    o.SingleLine = true;
    o.TimestampFormat = "dd/MM/yyyy HH:mm:ss ";
});

builder.WebHost.ConfigureKestrel(o =>
{
    o.AddServerHeader = false;
    o.Limits.MaxRequestBodySize = 64 * 1024;
});

var auth = builder.Configuration.GetSection(AuthOptions.Secao).Get<AuthOptions>() ?? new AuthOptions();
auth.ChaveBytes();
builder.Services.AddSingleton(auth);

var nexusOpcoes = builder.Configuration.GetSection(NexusOptions.Secao).Get<NexusOptions>() ?? new NexusOptions();
if (!NexusUrl.Segura(nexusOpcoes.BaseUrl))
    throw new InvalidOperationException("Nexus:BaseUrl precisa ser https.");

builder.Services.Configure<AdminInicialOptions>(builder.Configuration.GetSection(AdminInicialOptions.Secao));
builder.Services.AddSingleton(new CifraToken(builder.Configuration["Seguranca:ChaveTokens"]));

var conexao = builder.Configuration.GetConnectionString("Postgres");
if (string.IsNullOrWhiteSpace(conexao))
    throw new InvalidOperationException("ConnectionStrings:Postgres não configurada.");
var csb = new NpgsqlConnectionStringBuilder(conexao) { ApplicationName = "elite-api", Timezone = "America/Sao_Paulo" };
builder.Services.AddSingleton(NpgsqlDataSource.Create(csb.ConnectionString));

builder.Services.AddMemoryCache();
builder.Services.AddSingleton<UsuarioRepository>();
builder.Services.AddSingleton<EmpresaRepository>();
builder.Services.AddSingleton<ReceberRepository>();
builder.Services.AddSingleton<ServicoSessao>();
builder.Services.AddSingleton<TestadorNexus>();
builder.Services.AddSingleton<InicializadorAdmin>();

builder.Services.AddHttpClient(TestadorNexus.NomeCliente, c =>
    {
        c.BaseAddress = new Uri(nexusOpcoes.BaseUrl.TrimEnd('/') + "/");
        c.Timeout = TimeSpan.FromSeconds(Math.Clamp(nexusOpcoes.TimeoutSegundos, 5, 60));
        c.MaxResponseContentBufferSize = 4 * 1024 * 1024;
        c.DefaultRequestHeaders.Accept.ParseAdd("application/json");
        c.DefaultRequestHeaders.UserAgent.ParseAdd("EliteFinanceiro/1.0");
    })
    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        AutomaticDecompression = DecompressionMethods.All,
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
    });

builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.ForwardLimit = 1;
    o.KnownNetworks.Clear();
    o.KnownProxies.Clear();
});

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false;
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = ServicoSessao.Emissor,
            ValidateAudience = true,
            ValidAudience = ServicoSessao.Audiencia,
            ValidateLifetime = true,
            RequireExpirationTime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(auth.ChaveBytes()),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            NameClaimType = JwtRegisteredClaimNames.Name,
            RoleClaimType = ServicoSessao.ClaimPerfil,
        };
        o.Events = new JwtBearerEvents
        {
            OnMessageReceived = ctx =>
            {
                ctx.Token = ctx.Request.Cookies[ServicoSessao.NomeCookie];
                return Task.CompletedTask;
            },
            OnTokenValidated = async ctx =>
            {
                var sessoes = ctx.HttpContext.RequestServices.GetRequiredService<ServicoSessao>();
                if (!await sessoes.SessaoValidaAsync(ctx.Principal!, ctx.HttpContext.RequestAborted))
                    ctx.Fail("Sessão inválida");
            },
            OnChallenge = async ctx =>
            {
                ctx.HandleResponse();
                ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                await ctx.Response.WriteAsJsonAsync(new { mensagem = "Faça login para continuar." });
            },
            OnForbidden = async ctx =>
            {
                ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                await ctx.Response.WriteAsJsonAsync(new { mensagem = "Seu perfil não tem acesso a esta área." });
            },
        };
    });

builder.Services.AddAuthorizationBuilder()
    .AddPolicy(Politicas.Admin, p => p.RequireAuthenticatedUser().RequireRole("admin"));

builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy(Limites.Login, http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "?",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(5), QueueLimit = 0 }));
    o.AddPolicy(Limites.Nexus, http => RateLimitPartition.GetFixedWindowLimiter(
        http.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value ?? http.Connection.RemoteIpAddress?.ToString() ?? "?",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    o.OnRejected = async (ctx, ct) =>
        await ctx.HttpContext.Response.WriteAsJsonAsync(new { mensagem = "Muitas tentativas seguidas. Aguarde alguns minutos." }, ct);
});

builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase);

var app = builder.Build();

app.UseForwardedHeaders();

app.UseExceptionHandler(e => e.Run(async ctx =>
{
    var erro = ctx.Features.Get<IExceptionHandlerFeature>()?.Error;
    var (status, mensagem) = erro switch
    {
        BadHttpRequestException => (StatusCodes.Status400BadRequest, "Requisição inválida."),
        _ => (StatusCodes.Status500InternalServerError, "Erro interno. Tente de novo; se continuar, avise o suporte."),
    };
    ctx.Response.StatusCode = status;
    await ctx.Response.WriteAsJsonAsync(new { mensagem });
}));

app.Use(async (ctx, next) =>
{
    ctx.Response.Headers.CacheControl = "no-store";
    ctx.Response.Headers.XContentTypeOptions = "nosniff";

    var metodo = ctx.Request.Method;
    if (!HttpMethods.IsGet(metodo) && !HttpMethods.IsHead(metodo) && !HttpMethods.IsOptions(metodo)
        && ctx.Request.Headers["X-Elite"] != "1")
    {
        ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
        await ctx.Response.WriteAsJsonAsync(new { mensagem = "Requisição recusada." });
        return;
    }
    await next();
});

app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

app.MapGet("/api/saude", async (NpgsqlDataSource ds, CancellationToken ct) =>
{
    try
    {
        await using var conn = await ds.OpenConnectionAsync(ct);
        await conn.ExecuteScalarAsync<int>(new CommandDefinition("SELECT 1", cancellationToken: ct));
        return Results.Ok(new { status = "ok" });
    }
    catch (NpgsqlException)
    {
        return Respostas.Erro(StatusCodes.Status503ServiceUnavailable, "Banco de dados indisponível.");
    }
}).AllowAnonymous();

app.MapAuth();
app.MapEmpresas();
app.MapReceber();
app.MapFallback(() => Respostas.Erro(StatusCodes.Status404NotFound, "Rota não encontrada."));

await app.Services.GetRequiredService<InicializadorAdmin>().ExecutarAsync(app.Lifetime.ApplicationStopping);
app.Run();
