using FluentValidation;
using Microsoft.EntityFrameworkCore;
using SearchEngine.Application.Contents;
using SearchEngine.Application.Providers;
using SearchEngine.Domain.Scoring;
using SearchEngine.Infrastructure.Contents;
using SearchEngine.Infrastructure.Persistence;
using SearchEngine.Infrastructure.Providers;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddRazorPages();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddHealthChecks();
builder.Services.AddMemoryCache();

builder.Services.AddDbContext<SearchEngineDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Postgres")));

builder.Services.AddScoped<IValidator<SearchContentsRequest>, SearchContentsRequestValidator>();
builder.Services.AddSingleton<IContentScoringStrategy, VideoScoringStrategy>();
builder.Services.AddSingleton<IContentScoringStrategy, TextScoringStrategy>();
builder.Services.AddScoped<ContentScoringService>(serviceProvider =>
    new ContentScoringService(
        serviceProvider.GetRequiredService<IEnumerable<IContentScoringStrategy>>(),
        () => DateTimeOffset.UtcNow));
builder.Services.AddScoped<IContentSearchService, ContentSearchService>();
builder.Services.AddScoped<IContentDetailsService, ContentDetailsService>();
builder.Services.AddScoped<IProviderSyncService, ProviderSyncService>();
builder.Services.AddScoped<IProviderSyncRunQueryService, ProviderSyncRunQueryService>();

builder.Services.AddHttpClient<JsonProviderClient>(client =>
{
    client.BaseAddress = new Uri(builder.Configuration["Providers:Json:BaseUrl"] ?? "http://localhost:5011/");
});
builder.Services.AddHttpClient<XmlProviderClient>(client =>
{
    client.BaseAddress = new Uri(builder.Configuration["Providers:Xml:BaseUrl"] ?? "http://localhost:5012/");
});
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
