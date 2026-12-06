using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Lumivox.Server.Data;

public enum DatabaseProviderKind
{
    Sqlite,
    PostgreSql
}

public static class DatabaseConfiguration
{
    public static (DatabaseProviderKind Provider, string NormalizedConnectionString) Resolve(string? rawConnectionString)
    {
        if (string.IsNullOrWhiteSpace(rawConnectionString))
        {
            return (DatabaseProviderKind.Sqlite, "Data Source=lumivox.db");
        }

        var trimmed = rawConnectionString.Trim();

        if (trimmed.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
        {
            return (DatabaseProviderKind.PostgreSql, ConvertPostgresUriToConnectionString(trimmed));
        }

        if (IsPostgresKeyValueConnectionString(trimmed))
        {
            var builder = new NpgsqlConnectionStringBuilder(trimmed);
            if (!trimmed.Contains("SSL Mode", StringComparison.OrdinalIgnoreCase) &&
                !trimmed.Contains("SslMode", StringComparison.OrdinalIgnoreCase))
            {
                builder.SslMode = SslMode.Require;
            }
            return (DatabaseProviderKind.PostgreSql, builder.ConnectionString);
        }

        return (DatabaseProviderKind.Sqlite, trimmed);
    }

    public static void ConfigureDbContext(DbContextOptionsBuilder options, string? rawConnectionString)
    {
        var (provider, normalized) = Resolve(rawConnectionString);
        if (provider == DatabaseProviderKind.PostgreSql)
        {
            options.UseNpgsql(normalized, npgsql =>
            {
                npgsql.EnableRetryOnFailure(maxRetryCount: 3, maxRetryDelay: TimeSpan.FromSeconds(5), errorCodesToAdd: null);
            });
        }
        else
        {
            options.UseSqlite(normalized);
        }
    }

    public static string SanitizeForLogging(string? rawConnectionString)
    {
        if (string.IsNullOrWhiteSpace(rawConnectionString))
            return "<empty>";

        try
        {
            var (provider, normalized) = Resolve(rawConnectionString);
            if (provider == DatabaseProviderKind.PostgreSql)
            {
                var b = new NpgsqlConnectionStringBuilder(normalized);
                return $"PostgreSQL(Host={b.Host}, Port={b.Port}, Database={b.Database}, SslMode={b.SslMode})";
            }

            return $"SQLite({normalized})";
        }
        catch
        {
            return "<invalid connection string>";
        }
    }

    private static bool IsPostgresKeyValueConnectionString(string cs)
        => cs.Contains("Host=", StringComparison.OrdinalIgnoreCase) ||
           (cs.Contains("Server=", StringComparison.OrdinalIgnoreCase) &&
            cs.Contains("Database=", StringComparison.OrdinalIgnoreCase));

    private static string ConvertPostgresUriToConnectionString(string uriString)
    {
        var uri = new Uri(uriString);
        var userInfoParts = uri.UserInfo.Split(':', 2);
        var username = userInfoParts.Length > 0 ? Uri.UnescapeDataString(userInfoParts[0]) : string.Empty;
        var password = userInfoParts.Length > 1 ? Uri.UnescapeDataString(userInfoParts[1]) : string.Empty;

        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.Port > 0 ? uri.Port : 5432,
            Database = uri.AbsolutePath.TrimStart('/'),
            Username = username,
            Password = password,
            SslMode = SslMode.Require,
            Pooling = true
        };

        if (!string.IsNullOrWhiteSpace(uri.Query))
        {
            var pairs = uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries);
            foreach (var pair in pairs)
            {
                var kv = pair.Split('=', 2);
                if (kv.Length != 2) continue;

                var key = Uri.UnescapeDataString(kv[0]).ToLowerInvariant();
                var val = Uri.UnescapeDataString(kv[1]);

                switch (key)
                {
                    case "sslmode":
                        if (Enum.TryParse<SslMode>(val.Replace("-", ""), ignoreCase: true, out var sslMode))
                            builder.SslMode = sslMode;
                        break;
                    case "pooling":
                        if (bool.TryParse(val, out var pooling))
                            builder.Pooling = pooling;
                        break;
                }
            }
        }

        return builder.ConnectionString;
    }
}
