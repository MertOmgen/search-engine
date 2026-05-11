using System.Net;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SearchEngine.Domain.Common;
using SearchEngine.Infrastructure.Providers;

namespace SearchEngine.UnitTests.Infrastructure.Providers;

public sealed class ProviderHttpClientRegistrationTests
{
    [Fact]
    public async Task AddProviderHttpClient_ShouldRetryTransientStatusCodes()
    {
        var handler = new QueueHttpMessageHandler(
            new HttpResponseMessage(HttpStatusCode.InternalServerError),
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(CreateJsonPayload("retry-video"))
            });
        var provider = BuildServiceProvider(handler, retryCount: 1, requestsPerMinute: 10);
        var client = provider.GetRequiredService<JsonProviderClient>();

        var result = await client.FetchAsync(CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Single().ExternalId.Should().Be("retry-video");
        handler.SendCount.Should().Be(2);
    }

    [Fact]
    public async Task AddProviderHttpClient_ShouldReturnRateLimitedWhenProviderBudgetIsExhausted()
    {
        var handler = new QueueHttpMessageHandler(
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(CreateJsonPayload("first-video"))
            },
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(CreateJsonPayload("second-video"))
            });
        var provider = BuildServiceProvider(handler, retryCount: 1, requestsPerMinute: 1);
        var client = provider.GetRequiredService<JsonProviderClient>();

        var firstResult = await client.FetchAsync(CancellationToken.None);
        var secondResult = await client.FetchAsync(CancellationToken.None);

        firstResult.IsSuccess.Should().BeTrue();
        secondResult.IsFailure.Should().BeTrue();
        secondResult.Error.Type.Should().Be(ErrorType.RateLimited);
        handler.SendCount.Should().Be(1);
    }

    private static ServiceProvider BuildServiceProvider(HttpMessageHandler handler, int retryCount, int requestsPerMinute)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Providers:Json:EndpointUrl"] = "https://provider.test/json",
                ["Providers:Json:RetryCount"] = retryCount.ToString(),
                ["Providers:Json:RetryDelayMilliseconds"] = "1",
                ["Providers:Json:TimeoutSeconds"] = "5",
                ["Providers:Json:RequestsPerMinute"] = requestsPerMinute.ToString()
            })
            .Build();

        var services = new ServiceCollection();
        services
            .AddProviderHttpClient<JsonProviderClient>(
                configuration,
                "Providers:Json",
                "https://provider.test/json")
            .ConfigurePrimaryHttpMessageHandler(() => handler);

        return services.BuildServiceProvider(validateScopes: true);
    }

    private static string CreateJsonPayload(string id)
    {
        return $$"""
        {
          "contents": [
            {
              "id": "{{id}}",
              "type": "video",
              "title": "Retry Video",
              "published_at": "2026-05-12T00:00:00Z",
              "metrics": {
                "views": 10,
                "likes": 2
              },
              "tags": ["devops"]
            }
          ]
        }
        """;
    }

    private sealed class QueueHttpMessageHandler : HttpMessageHandler
    {
        private readonly Queue<HttpResponseMessage> _responses;

        public QueueHttpMessageHandler(params HttpResponseMessage[] responses)
        {
            _responses = new Queue<HttpResponseMessage>(responses);
        }

        public int SendCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            SendCount++;
            var response = _responses.Count > 0
                ? _responses.Dequeue()
                : new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(CreateJsonPayload("fallback-video"))
                };
            response.RequestMessage = request;

            return Task.FromResult(response);
        }
    }
}
