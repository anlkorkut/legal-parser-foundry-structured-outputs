using System.Data.Common;

namespace ValueCheck.Api.Services;

/// <summary>
/// Azure SQL connectivity settings for the ValueCheck source-of-truth database.
/// Prefer Entra ID authentication through Azure CLI locally and Managed Identity in Azure.
/// </summary>
public sealed class SqlOptions
{
    public const string SectionName = "Sql";

    public string? Server { get; set; }

    public string? Database { get; set; }

    public string? ManagedIdentityClientId { get; set; }

    public string? ConnectionString { get; set; }

    public int ConnectionTimeoutSeconds { get; set; } = 15;

    public bool TrustServerCertificate { get; set; }

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(ConnectionString) ||
        (!string.IsNullOrWhiteSpace(Server) && !string.IsNullOrWhiteSpace(Database));

    public string BuildConnectionString()
    {
        if (!string.IsNullOrWhiteSpace(ConnectionString))
        {
            return ConnectionString;
        }

        if (string.IsNullOrWhiteSpace(Server) || string.IsNullOrWhiteSpace(Database))
        {
            throw new InvalidOperationException("Set Sql:Server and Sql:Database, or provide Sql:ConnectionString.");
        }

        var builder = new DbConnectionStringBuilder
        {
            ["Server"] = NormalizeServer(Server),
            ["Database"] = Database,
            ["Encrypt"] = "True",
            ["TrustServerCertificate"] = TrustServerCertificate ? "True" : "False",
            ["Connection Timeout"] = Math.Max(1, ConnectionTimeoutSeconds),
        };

        if (string.IsNullOrWhiteSpace(ManagedIdentityClientId))
        {
            builder["Authentication"] = "Active Directory Default";
        }
        else
        {
            builder["Authentication"] = "Active Directory Managed Identity";
            builder["User Id"] = ManagedIdentityClientId;
        }

        return builder.ConnectionString;
    }

    private static string NormalizeServer(string server)
    {
        var trimmed = server.Trim();
        if (trimmed.StartsWith("tcp:", StringComparison.OrdinalIgnoreCase) || trimmed.Contains(','))
        {
            return trimmed;
        }

        return $"tcp:{trimmed},1433";
    }
}