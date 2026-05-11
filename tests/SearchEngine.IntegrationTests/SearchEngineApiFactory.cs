using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SearchEngine.Application.Providers;
using SearchEngine.Domain.Common;
using SearchEngine.Domain.Contents;
using SearchEngine.Domain.Providers;
using SearchEngine.Infrastructure.Persistence;
using Testcontainers.PostgreSql;

namespace SearchEngine.IntegrationTests;

public sealed class SearchEngineApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:16-alpine")
        .WithDatabase("search_engine_tests")
        .WithUsername("search_engine")
        .WithPassword("search_engine")
        .Build();

    public TestProviderClientState ProviderClients { get; } = new();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        await ResetDatabaseAsync();
    }

    public async Task ResetDatabaseAsync()
    {
        ProviderClients.Clear();

        await ExecuteDbContextAsync(async dbContext =>
        {
            await dbContext.Database.EnsureDeletedAsync();
            await dbContext.Database.EnsureCreatedAsync();

            dbContext.Providers.AddRange(
                new Provider("JSON Provider", "json-provider", "https://json-provider.test"),
                new Provider("XML Provider", "xml-provider", "https://xml-provider.test"));

            await dbContext.SaveChangesAsync();
        });
    }

    public async Task ExecuteDbContextAsync(Func<SearchEngineDbContext, Task> operation)
    {
        using var scope = Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<SearchEngineDbContext>();
        await operation(dbContext);
    }

    public async Task<TResult> ExecuteDbContextAsync<TResult>(Func<SearchEngineDbContext, Task<TResult>> operation)
    {
        using var scope = Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<SearchEngineDbContext>();
        return await operation(dbContext);
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await _postgres.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<DbContextOptions<SearchEngineDbContext>>();
            services.RemoveAll<IContentProviderClient>();

            services.AddSingleton(ProviderClients);
            services.AddDbContext<SearchEngineDbContext>(options => options.UseNpgsql(_postgres.GetConnectionString()));
            services.AddTransient<IContentProviderClient>(serviceProvider => new TestProviderClient("json-provider", serviceProvider.GetRequiredService<TestProviderClientState>()));
            services.AddTransient<IContentProviderClient>(serviceProvider => new TestProviderClient("xml-provider", serviceProvider.GetRequiredService<TestProviderClientState>()));
        });
    }

    private sealed class TestProviderClient : IContentProviderClient
    {
        private readonly TestProviderClientState _state;

        public TestProviderClient(string providerCode, TestProviderClientState state)
        {
            ProviderCode = providerCode;
            _state = state;
        }

        public string ProviderCode { get; }

        public Task<Result<IReadOnlyList<ProviderContentItem>>> FetchAsync(CancellationToken cancellationToken)
        {
            return Task.FromResult(_state.Dequeue(ProviderCode));
        }
    }
}

public sealed class TestProviderClientState
{
    private readonly Dictionary<string, Queue<Result<IReadOnlyList<ProviderContentItem>>>> _queuedResults = new(StringComparer.OrdinalIgnoreCase);

    public void QueueSuccess(string providerCode, params ProviderContentItem[] items)
    {
        QueueResult(providerCode, Result.Success<IReadOnlyList<ProviderContentItem>>(items));
    }

    public void QueueResult(string providerCode, Result<IReadOnlyList<ProviderContentItem>> result)
    {
        if (!_queuedResults.TryGetValue(providerCode, out var queue))
        {
            queue = new Queue<Result<IReadOnlyList<ProviderContentItem>>>();
            _queuedResults[providerCode] = queue;
        }

        queue.Enqueue(result);
    }

    public Result<IReadOnlyList<ProviderContentItem>> Dequeue(string providerCode)
    {
        if (_queuedResults.TryGetValue(providerCode, out var queue) && queue.Count > 0)
        {
            return queue.Dequeue();
        }

        return Result.Success<IReadOnlyList<ProviderContentItem>>([]);
    }

    public void Clear()
    {
        _queuedResults.Clear();
    }
}
