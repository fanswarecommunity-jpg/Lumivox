using System.Text;
using System.Threading.RateLimiting;
using Lumivox.Server.Data;
using Lumivox.Server.Hubs;
using Lumivox.Server.Middleware;
using Lumivox.Server.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((ctx, lc) => lc
    .ReadFrom.Configuration(ctx.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .WriteTo.File("logs/lumivox-server-.log", rollingInterval: RollingInterval.Day));

builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection("Jwt"));
builder.Services.Configure<GeminiOptions>(builder.Configuration.GetSection("Gemini"));

var rawConnString = builder.Configuration.GetConnectionString("DefaultConnection");
if (builder.Environment.IsProduction() && string.IsNullOrWhiteSpace(rawConnString))
{
    throw new InvalidOperationException(
        "Production startup blocked: ConnectionStrings:DefaultConnection must be set via environment variable (ConnectionStrings__DefaultConnection).");
}

var (dbProvider, normalizedConnString) = DatabaseConfiguration.Resolve(rawConnString);
builder.Services.AddDbContext<LumivoxDbContext>(opt => DatabaseConfiguration.ConfigureDbContext(opt, rawConnString));

builder.Services.AddScoped<IJwtTokenService, JwtTokenService>();
builder.Services.AddScoped<IRbacService, RbacService>();
builder.Services.AddSingleton<VoiceRoomTracker>();
builder.Services.AddHttpClient<IAiAssistant, GeminiService>();
builder.Services.AddHttpClient();

var jwtOpts = builder.Configuration.GetSection("Jwt").Get<JwtOptions>() ?? new JwtOptions();
if (builder.Environment.IsProduction())
{
    if (string.IsNullOrWhiteSpace(jwtOpts.SecretKey) ||
        jwtOpts.SecretKey.Length < 32 ||
        jwtOpts.SecretKey.Contains("CHANGE_ME", StringComparison.OrdinalIgnoreCase))
    {
        throw new InvalidOperationException(
            "Production startup blocked: Jwt:SecretKey must be set via environment variable (Jwt__SecretKey) to a secure random value of at least 32 characters.");
    }
}

var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOpts.SecretKey));

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtOpts.Issuer,
            ValidAudience = jwtOpts.Audience,
            IssuerSigningKey = signingKey,
            ClockSkew = TimeSpan.FromSeconds(30)
        };

        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var accessToken = context.Request.Query["access_token"];
                var path = context.HttpContext.Request.Path;
                if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs/lumivox"))
                {
                    context.Token = accessToken;
                }
                return Task.CompletedTask;
            }
        };
    });

builder.Services.AddAuthorization();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddFixedWindowLimiter("auth", limiter =>
    {
        limiter.PermitLimit = 10;
        limiter.Window = TimeSpan.FromMinutes(1);
        limiter.QueueLimit = 0;
    });
});

builder.Services.AddSignalR();
builder.Services.AddControllers();

var allowedOrigins = (builder.Configuration["Cors:AllowedOrigins"] ?? string.Empty)
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

builder.Services.AddCors(opt =>
{
    opt.AddDefaultPolicy(p =>
    {
        if (builder.Environment.IsDevelopment())
        {
            p.AllowAnyHeader().AllowAnyMethod().AllowCredentials().SetIsOriginAllowed(_ => true);
        }
        else if (allowedOrigins.Length > 0)
        {
            p.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod().AllowCredentials();
        }
        else
        {
            // No browser origins allowed by default in production; desktop WPF clients do not require CORS.
            p.SetIsOriginAllowed(_ => false);
        }
    });
});

var forwardedOptions = new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
};
forwardedOptions.KnownNetworks.Clear();
forwardedOptions.KnownProxies.Clear();

var app = builder.Build();

app.UseForwardedHeaders(forwardedOptions);
app.UseMiddleware<GlobalExceptionMiddleware>();
app.UseSerilogRequestLogging();
app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHub<LumivoxHub>("/hubs/lumivox");
app.MapGet("/health", async (LumivoxDbContext db, IAiAssistant ai, CancellationToken ct) =>
{
    var canConnect = await db.Database.CanConnectAsync(ct);
    if (!canConnect)
    {
        return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
    }

    return Results.Ok(new
    {
        status = "ok",
        service = "Lumivox.Server",
        db = "connected",
        aiConfigured = ai.IsConfigured
    });
});

using (var scope = app.Services.CreateScope())
{
    var startupLogger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    try
    {
        if (dbProvider == DatabaseProviderKind.Sqlite)
        {
            var csb = new SqliteConnectionStringBuilder(normalizedConnString);
            if (!string.IsNullOrWhiteSpace(csb.DataSource) && csb.DataSource != ":memory:")
            {
                var dbDir = Path.GetDirectoryName(Path.GetFullPath(csb.DataSource));
                if (!string.IsNullOrEmpty(dbDir))
                    Directory.CreateDirectory(dbDir);
            }
        }

        startupLogger.LogInformation("Applying EF Core migrations using {DbTarget}", DatabaseConfiguration.SanitizeForLogging(rawConnString));
        var db = scope.ServiceProvider.GetRequiredService<LumivoxDbContext>();
        await db.Database.MigrateAsync();
        await SeedData.SeedAsync(db);
    }
    catch (Exception ex)
    {
        startupLogger.LogCritical(
            ex,
            "Database initialization/migration failed for {DbTarget}. Verify ConnectionStrings__DefaultConnection and database reachability.",
            DatabaseConfiguration.SanitizeForLogging(rawConnString));
        throw;
    }
}

app.Run();

public partial class Program { }
