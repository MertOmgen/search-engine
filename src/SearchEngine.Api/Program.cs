using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using SearchEngine.Api.Health;
using SearchEngine.Application.Contents;
using SearchEngine.Application.Ai;
using SearchEngine.Application.Providers;
using SearchEngine.Domain.Scoring;
using SearchEngine.Infrastructure.Ai;
using SearchEngine.Infrastructure.Caching;
using SearchEngine.Infrastructure.Contents;
using SearchEngine.Infrastructure.Persistence;
using SearchEngine.Infrastructure.Providers;
using System.Reflection;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddRazorPages();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    var xmlPath = Path.Combine(AppContext.BaseDirectory, $"{Assembly.GetExecutingAssembly().GetName().Name}.xml");
    if (File.Exists(xmlPath))
    {
        options.IncludeXmlComments(xmlPath, includeControllerXmlComments: true);
    }
});
builder.Services.AddHealthChecks()
    .AddCheck<SearchEngineDbContextHealthCheck>("postgres");
builder.Services.AddMemoryCache();

builder.Services.AddDbContext<SearchEngineDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Postgres")));

builder.Services.AddScoped<IValidator<SearchContentsRequest>, SearchContentsRequestValidator>();
builder.Services.AddSingleton<IContentScoringStrategy, VideoScoringStrategy>();
builder.Services.AddSingleton<IContentScoringStrategy, ArticleScoringStrategy>();
builder.Services.AddScoped<ContentScoringService>(serviceProvider =>
    new ContentScoringService(
        serviceProvider.GetRequiredService<IEnumerable<IContentScoringStrategy>>(),
        () => DateTimeOffset.UtcNow));
builder.Services.AddScoped<IContentSearchService, ContentSearchService>();
builder.Services.AddScoped<IContentDetailsService, ContentDetailsService>();
builder.Services.AddScoped<IProviderSyncService, ProviderSyncService>();
builder.Services.AddScoped<IProviderSyncRunQueryService, ProviderSyncRunQueryService>();
builder.Services.AddSingleton<ISearchResultCache, MemorySearchResultCache>();
builder.Services.Configure<SemanticSearchOptions>(builder.Configuration.GetSection(SemanticSearchOptions.SectionName));
builder.Services.AddScoped<ISemanticSearchService>(serviceProvider =>
{
    var options = serviceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptions<SemanticSearchOptions>>().Value;
    var generator = serviceProvider.GetService<IEmbeddingGenerator<string, Embedding<float>>>();

    return options.Enabled && generator is not null
        ? ActivatorUtilities.CreateInstance<SemanticSearchService>(serviceProvider, generator)
        : ActivatorUtilities.CreateInstance<NoOpSemanticSearchService>(serviceProvider);
});

builder.Services.AddProviderHttpClient<JsonProviderClient>(
    builder.Configuration,
    "Providers:Json",
    "https://raw.githubusercontent.com/WEG-Technology/mock/refs/heads/main/v2/provider1");
builder.Services.AddProviderHttpClient<XmlProviderClient>(
    builder.Configuration,
    "Providers:Xml",
    "https://raw.githubusercontent.com/WEG-Technology/mock/refs/heads/main/v2/provider2");
builder.Services.AddTransient<IContentProviderClient>(serviceProvider => serviceProvider.GetRequiredService<JsonProviderClient>());
builder.Services.AddTransient<IContentProviderClient>(serviceProvider => serviceProvider.GetRequiredService<XmlProviderClient>());

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();
app.MapRazorPages();
app.MapHealthChecks("/health");

app.Run();

/// <summary>
/// Exposes the application entry point for integration testing.
/// </summary>
public partial class Program
{
}
