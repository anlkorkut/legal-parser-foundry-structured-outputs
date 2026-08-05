using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using ValueCheck.Api.Services;

var builder = WebApplication.CreateBuilder(args);

// Configuration binding (env vars use VALUECHECK_ prefix, e.g. VALUECHECK_Foundry__Endpoint).
builder.Configuration.AddEnvironmentVariables("VALUECHECK_");

builder.Services.Configure<FoundryOptions>(builder.Configuration.GetSection(FoundryOptions.SectionName));
builder.Services.Configure<FileStorageOptions>(builder.Configuration.GetSection(FileStorageOptions.SectionName));
builder.Services.Configure<SqlOptions>(builder.Configuration.GetSection(SqlOptions.SectionName));
var sqlOptions = builder.Configuration.GetSection(SqlOptions.SectionName).Get<SqlOptions>() ?? new SqlOptions();

// Core services.
builder.Services.AddSingleton<InMemoryStore>();
builder.Services.AddSingleton<ISpreadsheetService, SpreadsheetService>();
builder.Services.AddSingleton<IColumnDetector, ColumnDetector>();
builder.Services.AddSingleton<IRegexLegalParser, RegexLegalParser>();
builder.Services.AddSingleton<IFoundryParser, FoundryParser>();
builder.Services.AddSingleton<IFileStorage, FileStorage>();
builder.Services.AddSingleton<IParseOrchestrator, ParseOrchestrator>();

// Named HttpClient used by the Foundry parser for data-plane chat/completions calls.
builder.Services.AddHttpClient("foundry", client =>
{
    client.Timeout = TimeSpan.FromSeconds(100);
});

var healthChecks = builder.Services.AddHealthChecks();
if (sqlOptions.IsConfigured)
{
    healthChecks.AddCheck<SqlConnectivityHealthCheck>("azure_sql", tags: new[] { "sql", "ready" });
}

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddOpenApi();

// CORS for the Next.js frontend.
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? new[] { "http://localhost:3000" };
builder.Services.AddCors(options =>
{
    options.AddPolicy("frontend", policy => policy
        .WithOrigins(allowedOrigins)
        .AllowAnyHeader()
        .AllowAnyMethod());
});

var app = builder.Build();

app.MapOpenApi();
app.UseCors("frontend");
app.MapControllers();

app.MapGet("/", () => Results.Ok(new
{
    service = "Value Check Legal Description Parser API",
    status = "ok",
    endpoints = new[]
    {
        "POST /api/files/upload",
        "POST /api/files/analyze-columns",
        "POST /api/parse",
        "GET  /api/parse/{id}/status",
        "GET  /api/parse/{id}/preview",
        "GET  /api/parse/{id}/download",
    },
}));

app.MapGet("/health", () => Results.Ok(new { status = "healthy" }));
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = registration => registration.Tags.Contains("ready"),
});

app.Run();
