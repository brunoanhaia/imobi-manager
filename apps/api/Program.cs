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
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// ============================================================ segurança: fail-fast (RNF-SEG-01)
const string devSecret = "dev-apenas-local-nao-use-em-producao-imobi-manager-2026";
const string devPublicToken = "dev-token-imobi";

var jwtSecret = builder.Configuration["Jwt:Secret"];
if (string.IsNullOrWhiteSpace(jwtSecret) || jwtSecret.Length < 32)
{
    if (builder.Environment.IsProduction())
        throw new InvalidOperationException(
            "Jwt:Secret inválido: defina a variável Jwt__Secret com pelo menos 32 caracteres.");
    jwtSecret = devSecret; // apenas desenvolvimento local
}

var cs = builder.Configuration.GetConnectionString("Database")
    ?? throw new InvalidOperationException("ConnectionStrings:Database não configurado.");
if (builder.Environment.IsProduction() && cs.Contains("imobi123", StringComparison.Ordinal))
    throw new InvalidOperationException(
        "ConnectionStrings:Database usa senha padrão. Defina um valor próprio em produção.");

var publicaToken = builder.Configuration["ApiPublica:Token"] ?? string.Empty;
if (builder.Environment.IsProduction() && (string.IsNullOrWhiteSpace(publicaToken) || publicaToken == devPublicToken))
    throw new InvalidOperationException(
        "ApiPublica:Token inválido: defina ApiPublica__Token próprio antes de rodar em produção.");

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
var origens = builder.Configuration.GetSection("Cors:Origens").Get<string[]>()
              ?? ["http://localhost:5173"];
builder.Services.AddCors(o => o.AddPolicy(corsPolicy, p =>
    p.WithOrigins(origens).AllowAnyHeader().AllowAnyMethod()));

// ============================================================ rate limiting (RF-AUT-04, RNF-SEG-02)
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
        RateLimitPartition.GetFixedWindowLimiter(
            ctx.Connection.RemoteIpAddress?.ToString() ?? "anon",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 300, Window = TimeSpan.FromMinutes(1), QueueLimit = 0
            }));
    o.AddPolicy("login", ctx =>
        RateLimitPartition.GetFixedWindowLimiter(
            ctx.Connection.RemoteIpAddress?.ToString() ?? "anon",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0
            }));
    // API pública (RF-APIPUB-01): crawlers dos portais e o site.
    o.AddPolicy("publica", ctx =>
        RateLimitPartition.GetFixedWindowLimiter(
            ctx.Connection.RemoteIpAddress?.ToString() ?? "anon",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 60, Window = TimeSpan.FromMinutes(1), QueueLimit = 0
            }));
});

// ============================================================ uploads (RNF-SEG-03)
builder.Services.Configure<FormOptions>(o => o.MultipartBodyLengthLimit = 64L * 1024 * 1024);
builder.WebHost.ConfigureKestrel(k => k.Limits.MaxRequestBodySize = 64L * 1024 * 1024);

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
builder.Services.AddMemoryCache();
builder.Services.AddScoped<NotificacaoService>();
builder.Services.Configure<IndiceOptions>(builder.Configuration.GetSection("Indices"));
builder.Services.AddHttpClient<IndiceService>();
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

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();               // /openapi/v1.json
    app.MapScalarApiReference();    // /scalar/v1 — documentação interativa
}

app.UseCors(corsPolicy);
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

// Dashboard do Hangfire: apenas Admin (RF-AUT-03)
app.UseHangfireDashboard("/hangfire", new DashboardOptions
{
    Authorization = new[] { new HangfireAuthFilter() }
});

// Banco: cria/migra/semeia ANTES dos jobs recorrentes (jobs escrevem no banco)
await DbInitializer.InitializeAsync(app.Services);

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

app.MapControllers();
app.Run();

/// <summary>Parcial exposta para WebApplicationFactory nos testes de integração.</summary>
public partial class Program { }
