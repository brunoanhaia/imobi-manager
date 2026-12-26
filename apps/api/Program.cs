using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Hangfire;
using Hangfire.PostgreSql;
using ImobiManager.Api.Auth;
using ImobiManager.Api.Boletos;
using ImobiManager.Api.Common;
using ImobiManager.Api.Controllers.PublicApi;
using ImobiManager.Api.Data;
using ImobiManager.Api.Feeds;
using ImobiManager.Api.Indices;
using ImobiManager.Api.Jobs;
using ImobiManager.Api.Notificacoes;
using ImobiManager.Api.Ocr;
using ImobiManager.Api.Pdf;
using ImobiManager.Api.Services;
using ImobiManager.Api.Storage;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// ============================================================ segurança: fail-fast (RNF-SEG-01)
// Nenhum segredo tem valor padrão no código: tudo vem de variáveis de ambiente
// (Jwt__Secret, ApiPublica__Token, ApiPublica__TokenFeeds, ConnectionStrings__Database, Seed__* / Bootstrap__*).
var jwtSecret = builder.Configuration["Jwt:Secret"];
if (string.IsNullOrWhiteSpace(jwtSecret) || jwtSecret.Length < 32)
    throw new InvalidOperationException(
        "Jwt:Secret ausente ou curto. Defina a variável de ambiente Jwt__Secret (mínimo 32 caracteres).");

var cs = builder.Configuration.GetConnectionString("Database");
if (string.IsNullOrWhiteSpace(cs))
    throw new InvalidOperationException(
        "ConnectionStrings:Database não configurado. Defina a variável de ambiente ConnectionStrings__Database.");

var publicaToken = builder.Configuration["ApiPublica:Token"];
if (string.IsNullOrWhiteSpace(publicaToken))
    throw new InvalidOperationException(
        "ApiPublica:Token não configurado. Defina a variável de ambiente ApiPublica__Token.");
if (publicaToken.Length < 16)
    throw new InvalidOperationException(
        "ApiPublica:Token muito curto: use pelo menos 16 caracteres.");

var publicaTokenFeeds = builder.Configuration["ApiPublica:TokenFeeds"];
if (string.IsNullOrWhiteSpace(publicaTokenFeeds))
    throw new InvalidOperationException(
        "ApiPublica:TokenFeeds não configurado. Defina a variável de ambiente ApiPublica__TokenFeeds.");
if (publicaTokenFeeds.Length < 16)
    throw new InvalidOperationException(
        "ApiPublica:TokenFeeds muito curto: use pelo menos 16 caracteres.");
if (publicaTokenFeeds == publicaToken)
    throw new InvalidOperationException(
        "ApiPublica:TokenFeeds deve ser diferente de ApiPublica:Token (tokens separados para site e portais).");

if (builder.Environment.IsProduction())
{
    if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ConnectionStrings__Database")))
        throw new InvalidOperationException(
            "Em produção a conexão deve vir da variável de ambiente ConnectionStrings__Database.");
    if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("Jwt__Secret")))
        throw new InvalidOperationException(
            "Em produção o JWT deve vir da variável de ambiente Jwt__Secret.");
    if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ApiPublica__Token")))
        throw new InvalidOperationException(
            "Em produção o token público deve vir da variável de ambiente ApiPublica__Token.");
    if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ApiPublica__TokenFeeds")))
        throw new InvalidOperationException(
            "Em produção o token dos feeds deve vir da variável de ambiente ApiPublica__TokenFeeds.");
    MinioStorage.ValidateProduction(builder.Configuration);
    var origensProducao = builder.Configuration.GetSection("Cors:Origens").Get<string[]>() ?? [];
    if (origensProducao.Length == 0 || origensProducao.Any(o =>
            !Uri.TryCreate(o, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps))
        throw new InvalidOperationException(
            "Em produção Cors:Origens deve listar apenas origens HTTPS (Cors__Origens__0, ...).");
    var allowedHosts = builder.Configuration["AllowedHosts"];
    if (string.IsNullOrWhiteSpace(allowedHosts) || allowedHosts.Trim() == "*")
        throw new InvalidOperationException(
            "Em produção defina AllowedHosts com os hosts permitidos (variável AllowedHosts).");
}

// ============================================================ persistência
builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseNpgsql(cs, npg => npg.EnableRetryOnFailure(3)));

// ============================================================ auth JWT (RF-AUT-01)
var jwtOptions = new JwtOptions
{
    Secret = jwtSecret,
    Emissor = builder.Configuration["Jwt:Emissor"] ?? "imobi-manager",
    ExpiracaoHoras = builder.Configuration.GetValue("Jwt:ExpiracaoHoras", 8)
};
builder.Services.AddSingleton(jwtOptions);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IJwtTokenService, JwtTokenService>();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtOptions.Emissor,
            ValidateAudience = true,
            ValidAudience = jwtOptions.Emissor,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.Secret))
        };
        // Revocation: re-checks the user's current TokenVersion and active flag on every authenticated request
        // (deactivation, role change, password change) — one lookup per request.
        o.Events = new JwtBearerEvents
        {
            OnTokenValidated = async ctx =>
            {
                var db = ctx.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
                var id = SessionToken.UserId(ctx.Principal);
                var session = id is null
                    ? null
                    : await db.Usuarios.AsNoTracking()
                        .Where(u => u.Id == id)
                        .Select(u => new { u.TokenVersion, u.Ativo })
                        .FirstOrDefaultAsync(ctx.HttpContext.RequestAborted);
                if (session is null || !SessionToken.IsCurrent(ctx.Principal, session.TokenVersion, session.Ativo))
                    ctx.Fail("Session revoked. Sign in again.");
            }
        };
    });
builder.Services.AddAuthorization();
builder.Services.AddCurrentUser();

// ============================================================ API
builder.Services.AddControllers().AddJsonOptions(o =>
{
    o.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase; // RNF-API-02
    o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
});
builder.Services.AddOpenApi(); // .NET 10 OpenAPI nativo

// ============================================================ CORS (RNF-SEG-05)
const string corsPolicy = "web";
var origens = builder.Configuration.GetSection("Cors:Origens").Get<string[]>() ?? [];
if (origens.Length == 0 && builder.Environment.IsDevelopment())
    origens = ["http://localhost:5173"];
builder.Services.AddCors(o => o.AddPolicy(corsPolicy, p =>
{
    if (origens.Length > 0) p.WithOrigins(origens);
    if (builder.Environment.IsProduction())
        p.WithMethods("GET", "POST", "PUT", "DELETE")
            .WithHeaders("Authorization", "Content-Type", "X-Api-Token");
    else
        p.AllowAnyHeader().AllowAnyMethod();
}));

// ============================================================ proxies reversos
// Only loopback proxies are trusted by default; configure
// ForwardedHeaders__KnownProxies__0, __1, ... for non-loopback proxies, and
// ForwardedHeaders__ForwardLimit when chaining an outer TLS proxy before web.
var knownProxies = builder.Configuration.GetSection("ForwardedHeaders:KnownProxies").Get<string[]>() ?? [];
var forwardLimit = int.TryParse(builder.Configuration["ForwardedHeaders:ForwardLimit"], out var parsedLimit) && parsedLimit > 0
    ? parsedLimit
    : 1;
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.ForwardLimit = forwardLimit;
    foreach (var proxy in knownProxies)
        if (IPAddress.TryParse(proxy, out var address))
            o.KnownProxies.Add(address);
});

// ============================================================ rate limiting (RF-AUT-04, RNF-SEG-02)
static string IpPartition(HttpContext ctx) =>
    $"ip:{ctx.Connection.RemoteIpAddress?.ToString() ?? "anon"}";

static string ClientPartition(HttpContext ctx)
{
    if (ctx.User.Identity?.IsAuthenticated == true)
    {
        var userId = ctx.User.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? ctx.User.FindFirst("sub")?.Value
            ?? ctx.User.Identity.Name
            ?? "user";
        return $"user:{userId}";
    }
    return IpPartition(ctx);
}

builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
        RateLimitPartition.GetFixedWindowLimiter(IpPartition(ctx), _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 300, Window = TimeSpan.FromMinutes(1), QueueLimit = 0
        }));
    o.AddPolicy("login", ctx =>
        RateLimitPartition.GetFixedWindowLimiter(IpPartition(ctx), _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0
        }));
    // API pública (RF-APIPUB-01): crawlers dos portais e o site.
    o.AddPolicy("publica", ctx =>
        RateLimitPartition.GetFixedWindowLimiter(IpPartition(ctx), _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 60, Window = TimeSpan.FromMinutes(1), QueueLimit = 0
        }));
    o.AddPolicy("publica-leads", ctx =>
        RateLimitPartition.GetFixedWindowLimiter(IpPartition(ctx), _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 5, Window = TimeSpan.FromMinutes(1), QueueLimit = 0
        }));
    o.AddPolicy("publica-feed", ctx =>
        RateLimitPartition.GetFixedWindowLimiter(IpPartition(ctx), _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 20, Window = TimeSpan.FromMinutes(1), QueueLimit = 0
        }));
    o.AddPolicy("pdf", ctx =>
        RateLimitPartition.GetFixedWindowLimiter(ClientPartition(ctx), _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 20, Window = TimeSpan.FromMinutes(1), QueueLimit = 0
        }));
});

// ============================================================ uploads (RNF-SEG-03)
builder.Services.Configure<FormOptions>(o => o.MultipartBodyLengthLimit = 64L * 1024 * 1024);
builder.WebHost.ConfigureKestrel(k => k.Limits.MaxRequestBodySize = 1L * 1024 * 1024);

// ============================================================ storage (LocalDisk dev / MinIO prod)
var storageOpts = builder.Configuration.GetSection("Storage").Get<StorageOptions>() ?? new();
builder.Services.AddSingleton(storageOpts);
builder.Services.AddSingleton<IFileStorage>(_ =>
    storageOpts.Provider.Equals("Minio", StringComparison.OrdinalIgnoreCase)
        ? new MinioStorage(Options.Create(storageOpts))
        : new LocalDiskStorage(Options.Create(storageOpts)));

// ============================================================ serviços
builder.Services.Configure<EmpresaOptions>(builder.Configuration.GetSection("Empresa"));
builder.Services.Configure<PublicaOptions>(builder.Configuration.GetSection("ApiPublica"));
builder.Services.Configure<SmtpOptions>(builder.Configuration.GetSection("Smtp"));
builder.Services.AddSingleton(builder.Configuration.GetSection("ApiPublica").Get<PublicaOptions>() ?? new PublicaOptions());
builder.Services.AddMemoryCache(o => o.SizeLimit = 1000);
builder.Services.AddSingleton<LoginThrottle>();
builder.Services.AddScoped<NotificacaoService>();
builder.Services.Configure<IndiceOptions>(builder.Configuration.GetSection("Indices"));
builder.Services.AddHttpClient<IndiceService>()
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
builder.Services.Configure<BoletoOptions>(builder.Configuration.GetSection("Boletos"));
builder.Services.AddScoped<CobrancaService>();
builder.Services.Configure<OcrOptions>(builder.Configuration.GetSection("Ocr"));
builder.Services.AddScoped<OcrService>();
builder.Services.AddScoped<ContratoPdfGenerator>();
builder.Services.AddScoped<ReciboPdfGenerator>();
builder.Services.AddScoped<ZapFeedAdapter>();
builder.Services.AddScoped<OlxFeedAdapter>();
builder.Services.AddScoped<FeedService>();
builder.Services.AddScoped<PublicaService>();
builder.Services.AddScoped<LeadService>();
builder.Services.AddScoped<PublicaTokenFilter>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<UsuarioService>();
builder.Services.AddScoped<PessoaService>();
builder.Services.AddScoped<DocumentoService>();
builder.Services.AddScoped<ImovelService>();
builder.Services.AddScoped<ClausulaService>();
builder.Services.AddScoped<ContratoService>();
builder.Services.AddScoped<FinanceiroService>();
builder.Services.AddScoped<PrestacaoService>();
builder.Services.AddScoped<PrestacaoPdfGenerator>();
builder.Services.AddScoped<VistoriaPdfGenerator>();
builder.Services.AddScoped<VistoriaService>();
builder.Services.AddScoped<InformePdfGenerator>();
builder.Services.AddScoped<InformeService>();
builder.Services.AddScoped<DashboardService>();
builder.Services.AddScoped<HangfireJobs>();

// ============================================================ Hangfire (RF-FIN-05) — no próprio PostgreSQL
builder.Services.AddHangfire(cfg => cfg
    .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
    .UseRecommendedSerializerSettings()
    .UseSimpleAssemblyNameTypeSerializer()
    .UsePostgreSqlStorage(o => o.UseNpgsqlConnection(cs)));

// Ambiente "Testing" (integração) não sobe o servidor de jobs: seed + requests são síncronos.
if (!builder.Environment.IsEnvironment("Testing"))
{
    builder.Services.AddHangfireServer();
}

var app = builder.Build();

// ============================================================ pipeline
app.UseAppExceptions(); // ProblemDetails consistente (RNF-API-01) — mais externo possível
app.UseForwardedHeaders();

// RNF-SEG-03: o browser não pode re-interpretar o tipo dos arquivos servidos (fotos, documentos, feeds).
app.Use(async (ctx, next) =>
{
    ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
    await next();
});

if (app.Environment.IsProduction())
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();               // /openapi/v1.json
    app.MapScalarApiReference();    // /scalar/v1 — documentação interativa
}

app.Use(async (ctx, next) =>
{
    ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
    ctx.Response.Headers["X-Frame-Options"] = "DENY";
    ctx.Response.Headers["Referrer-Policy"] = "no-referrer";
    if (app.Environment.IsProduction())
        ctx.Response.Headers["Content-Security-Policy"] = ctx.Request.Path.StartsWithSegments("/hangfire")
            ? "default-src 'self' 'unsafe-inline'; frame-ancestors 'none'"
            : "default-src 'none'; frame-ancestors 'none'";
    if (ctx.Request.Path.StartsWithSegments("/api") &&
        (ctx.Request.Headers.Authorization.Count > 0 || ctx.Request.Path.StartsWithSegments("/api/auth/login")))
        ctx.Response.Headers.CacheControl = "no-store";
    await next();
});
app.UseCors(corsPolicy);
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

// Dashboard do Hangfire: apenas Admin (RF-AUT-03)
app.UseHangfireDashboard("/hangfire", new DashboardOptions
{
    Authorization = new[] { new HangfireAuthFilter() }
});

// Banco: cria/migra/semeia ANTES dos jobs recorrentes (jobs escrevem no banco).
// Demo seed only in Development/Testing (Production: migrations + initial admin bootstrap).
await DbInitializer.InitializeAsync(app.Services, app.Environment);

// Jobs diários: atrasadas às 06:00 e encerramento de expirados às 06:15.
if (!app.Environment.IsEnvironment("Testing"))
{
    using (var scope = app.Services.CreateScope())
    {
        RecurringJob.AddOrUpdate<HangfireJobs>(
            "mensalidades-marcar-atrasadas",
            j => j.MarcarMensalidadesAtrasadasAsync(),
            Cron.Daily(6, 0));

        RecurringJob.AddOrUpdate<HangfireJobs>(
            "contratos-encerrar-expirados",
            j => j.EncerrarContratosExpiradosAsync(),
            Cron.Daily(6, 15));

        // B4 — lembretes de vencimento e avisos de atraso.
        RecurringJob.AddOrUpdate<HangfireJobs>(
            "notificacoes-vencimentos-atrasos",
            j => j.NotificarVencimentosEAtrasosAsync(),
            Cron.Daily(8, 0));
    }
}

app.MapGet("/health", () => Results.Ok(new { status = "ok" }))
    .AllowAnonymous()
    .DisableRateLimiting();

app.MapControllers();
app.Run();

/// <summary>Parcial exposta para WebApplicationFactory nos testes de integração.</summary>
public partial class Program { }
