using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Azure.Core;
using Azure.Identity;
using Microsoft.Extensions.Options;
using ValueCheck.Api.Models;

namespace ValueCheck.Api.Services;

public sealed record FoundryParseResult(LegalParseResult Result, string RawJson);

public interface IFoundryParser
{
    bool IsConfigured { get; }
    Task<FoundryParseResult> ParseAsync(string legalDescription, CancellationToken cancellationToken = default);
}

/// <summary>
/// Calls an Azure OpenAI / Foundry chat deployment with strict Structured Outputs to extract
/// legal-description fields. Uses a direct HTTPS call to the data-plane chat/completions endpoint
/// (authenticated with DefaultAzureCredential or an API key) so the exact json_schema payload is
/// sent verbatim. The JSON schema mirrors <see cref="LegalParseResult"/> so the response
/// deserializes directly.
/// </summary>
public sealed class FoundryParser : IFoundryParser
{
    private static readonly string[] Scopes = { "https://cognitiveservices.azure.com/.default" };
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly TimeSpan TokenRefreshBuffer = TimeSpan.FromMinutes(5);

    // Parsed once; backed by a GC-managed document so it stays valid for the app lifetime.
    private static readonly JsonElement SchemaElement = JsonSerializer.Deserialize<JsonElement>(FoundrySchema.JsonSchema);

    private readonly FoundryOptions _options;
    private readonly ILogger<FoundryParser> _logger;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly TokenCredential? _credential;
    private readonly string? _requestUri;
    private readonly SemaphoreSlim _tokenRefreshLock = new(1, 1);
    private readonly object _tokenCacheLock = new();
    private AccessToken? _cachedToken;
    private string? _cachedIdentity;

    public FoundryParser(IOptions<FoundryOptions> options, ILogger<FoundryParser> logger, IHttpClientFactory httpClientFactory)
    {
        _options = options.Value;
        _logger = logger;
        _httpClientFactory = httpClientFactory;

        if (_options.IsConfigured)
        {
            var baseUrl = _options.Endpoint!.TrimEnd('/');
            var apiVersion = string.IsNullOrWhiteSpace(_options.ApiVersion) ? "2024-10-21" : _options.ApiVersion;
            _requestUri = $"{baseUrl}/openai/deployments/{_options.DeploymentName}/chat/completions?api-version={apiVersion}";

            if (string.IsNullOrWhiteSpace(_options.ApiKey))
            {
                try
                {
                    // Authenticate as the Azure CLI identity (az login) which holds the data-plane
                    // role, then fall back to Managed Identity for hosted environments. We avoid the
                    // full DefaultAzureCredential chain: on multi-tenant corporate machines it can
                    // pick a different signed-in identity (e.g. a VS / VS Code corporate account)
                    // that has no access to this resource, yielding a 500 "Unable to get resource
                    // information". An optional TenantId narrows the CLI identity when set.
                    var cliOptions = new AzureCliCredentialOptions();
                    if (!string.IsNullOrWhiteSpace(_options.TenantId))
                    {
                        cliOptions.TenantId = _options.TenantId;
                    }

                    var managedIdentityCredential = string.IsNullOrWhiteSpace(_options.ManagedIdentityClientId)
                        ? new ManagedIdentityCredential()
                        : new ManagedIdentityCredential(_options.ManagedIdentityClientId);

                    _credential = new ChainedTokenCredential(
                        new AzureCliCredential(cliOptions),
                        managedIdentityCredential);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to create Azure credential for Foundry.");
                }
            }
        }
    }

    public bool IsConfigured =>
        _requestUri is not null && (!string.IsNullOrWhiteSpace(_options.ApiKey) || _credential is not null);

    public async Task<FoundryParseResult> ParseAsync(string legalDescription, CancellationToken cancellationToken = default)
    {
        if (_requestUri is null)
        {
            throw new InvalidOperationException("Foundry parser is not configured. Set Foundry:Endpoint and Foundry:DeploymentName.");
        }

        var payload = new
        {
            messages = new object[]
            {
                new { role = "system", content = FoundrySchema.SystemPrompt },
                new { role = "user", content = $"Legal description:\n\"\"\"\n{legalDescription}\n\"\"\"" },
            },
            response_format = new
            {
                type = "json_schema",
                json_schema = new
                {
                    name = "legal_parse_result",
                    strict = true,
                    schema = SchemaElement,
                },
            },
        };

        var payloadJson = JsonSerializer.Serialize(payload);
        _logger.LogInformation("Foundry model request to {RequestUri}:{NewLine}{PayloadJson}", _requestUri, Environment.NewLine, payloadJson);

        // Acquire credentials once; the token is reused across retries.
        string? bearer = null;
        var identity = "api-key";
        if (string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            (bearer, identity) = await GetBearerTokenAsync(cancellationToken);
        }

        var http = _httpClientFactory.CreateClient("foundry");
        const int maxAttempts = 3;
        Exception? lastError = null;

        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, _requestUri)
            {
                Content = new StringContent(payloadJson, Encoding.UTF8, "application/json"),
            };
            if (bearer is not null)
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
            }
            else
            {
                request.Headers.Add("api-key", _options.ApiKey);
            }

            try
            {
                using var response = await http.SendAsync(request, cancellationToken);
                var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);

                if (response.IsSuccessStatusCode)
                {
                    return BuildResult(responseBody);
                }

                // Retry transient errors (rate limiting / gateway hiccups); fail fast otherwise.
                if (IsTransient(response.StatusCode) && attempt < maxAttempts)
                {
                    lastError = new InvalidOperationException($"Foundry transient {(int)response.StatusCode}: {Truncate(responseBody)}");
                    await Task.Delay(BackoffMs(attempt), cancellationToken);
                    continue;
                }

                throw new InvalidOperationException($"Foundry call failed ({(int)response.StatusCode}) [auth: {identity}]: {Truncate(responseBody)}");
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
            {
                lastError = ex;
                if (attempt >= maxAttempts)
                {
                    throw new InvalidOperationException($"Foundry call failed after {maxAttempts} attempts [auth: {identity}]: {ex.Message}", ex);
                }

                await Task.Delay(BackoffMs(attempt), cancellationToken);
            }
        }

        throw lastError ?? new InvalidOperationException("Foundry call failed.");
    }

    private async Task<(string bearer, string identity)> GetBearerTokenAsync(CancellationToken cancellationToken)
    {
        if (TryGetCachedToken(out var cachedToken, out var cachedIdentity))
        {
            return (cachedToken.Token, cachedIdentity);
        }

        await _tokenRefreshLock.WaitAsync(cancellationToken);
        try
        {
            if (TryGetCachedToken(out cachedToken, out cachedIdentity))
            {
                return (cachedToken.Token, cachedIdentity);
            }

            var token = await _credential!.GetTokenAsync(new TokenRequestContext(Scopes), cancellationToken);
            var identity = DescribeIdentity(token.Token);
            lock (_tokenCacheLock)
            {
                _cachedToken = token;
                _cachedIdentity = identity;
            }

            _logger.LogInformation("Acquired Foundry access token for {Identity}; expires at {ExpiresOn}.", identity, token.ExpiresOn);
            return (token.Token, identity);
        }
        finally
        {
            _tokenRefreshLock.Release();
        }
    }

    private bool TryGetCachedToken(out AccessToken token, out string identity)
    {
        lock (_tokenCacheLock)
        {
            if (_cachedToken is { } cachedToken &&
                cachedToken.ExpiresOn > DateTimeOffset.UtcNow.Add(TokenRefreshBuffer))
            {
                token = cachedToken;
                identity = _cachedIdentity ?? "cached-token";
                return true;
            }
        }

        token = default;
        identity = "unknown";
        return false;
    }

    private static int BackoffMs(int attempt) => 400 * (int)Math.Pow(2, attempt - 1); // 400, 800, 1600 ms

    private static bool IsTransient(System.Net.HttpStatusCode code) =>
        (int)code is 408 or 429 || (int)code >= 500;

    private static FoundryParseResult BuildResult(string responseBody)
    {
        using var doc = JsonDocument.Parse(responseBody);
        if (!doc.RootElement.TryGetProperty("choices", out var choices) || choices.GetArrayLength() == 0)
        {
            throw new InvalidOperationException("Foundry returned no choices.");
        }

        var content = choices[0].GetProperty("message").GetProperty("content").GetString();
        if (string.IsNullOrWhiteSpace(content))
        {
            throw new InvalidOperationException("Foundry returned an empty response.");
        }

        var result = JsonSerializer.Deserialize<LegalParseResult>(content, JsonOptions)
            ?? throw new InvalidOperationException("Foundry response could not be deserialized.");

        result.ParseMethod = "foundry";
        return new FoundryParseResult(result, content);
    }

    private static string Truncate(string value) => value.Length <= 400 ? value : value[..400];

    // Diagnostic: decodes the non-secret identity claims of the acquired token, to confirm
    // which credential/identity is authenticating to Foundry.
    private string DescribeIdentity(string jwt)
    {
        try
        {
            var parts = jwt.Split('.');
            if (parts.Length < 2) return "unknown";
            var p = parts[1].Replace('-', '+').Replace('_', '/');
            p += (p.Length % 4) switch { 2 => "==", 3 => "=", _ => "" };
            using var doc = JsonDocument.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(p)));
            var root = doc.RootElement;
            string Get(string n) => root.TryGetProperty(n, out var v) ? v.GetString() ?? "?" : "?";
            return $"tid={Get("tid")};appid={Get("appid")};upn={Get("upn")}";
        }
        catch
        {
            return "undecodable";
        }
    }
}
