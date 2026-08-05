namespace ValueCheck.Api.Services;

/// <summary>
/// Configuration for the Foundry / Azure OpenAI Structured Outputs parser.
/// Bind from the "Foundry" configuration section or VALUECHECK_FOUNDRY__* env vars.
/// Never store keys in source — prefer DefaultAzureCredential (az login / Managed Identity).
/// </summary>
public sealed class FoundryOptions
{
    public const string SectionName = "Foundry";

    /// <summary>Azure OpenAI / AI Services endpoint, e.g. https://your-resource.openai.azure.com/ </summary>
    public string? Endpoint { get; set; }

    /// <summary>Chat model deployment name that supports Structured Outputs, e.g. gpt-5.4.</summary>
    public string? DeploymentName { get; set; }

    /// <summary>Data-plane REST API version. Defaults to 2024-10-21 (supports strict json_schema).</summary>
    public string? ApiVersion { get; set; }

    /// <summary>
    /// Entra ID tenant to authenticate against. Important on machines signed into multiple
    /// tenants (e.g. a corporate laptop) so DefaultAzureCredential targets the resource's tenant.
    /// </summary>
    public string? TenantId { get; set; }

    /// <summary>User-assigned managed identity client ID for hosted Azure environments.</summary>
    public string? ManagedIdentityClientId { get; set; }

    /// <summary>Optional API key. When empty, DefaultAzureCredential (Entra ID) is used.</summary>
    public string? ApiKey { get; set; }

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(Endpoint) && !string.IsNullOrWhiteSpace(DeploymentName);
}
