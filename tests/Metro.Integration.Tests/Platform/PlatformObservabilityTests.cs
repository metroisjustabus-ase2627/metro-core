using System.Net;
using Metro.Integration.Tests.Infrastructure;
using Shouldly;

namespace Metro.Integration.Tests.Platform;

[Collection("Integration")]
public class PlatformObservabilityTests : IClassFixture<MetroApiFactory>
{
    private const string CorrelationHeader = "X-Correlation-Id";

    private readonly MetroApiFactory _factory;

    public PlatformObservabilityTests(MetroApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    [Trait("Requirement", "NFR-OBS-02")]
    public async Task Request_WithoutCorrelationId_ResponseCarriesNewCorrelationId()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/health");

        response.Headers.TryGetValues(CorrelationHeader, out var values).ShouldBeTrue();
        var correlationId = values!.Single();
        correlationId.ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    [Trait("Requirement", "NFR-OBS-02")]
    public async Task Request_WithCorrelationId_ResponseEchoesSameCorrelationId()
    {
        using var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/health");
        request.Headers.Add(CorrelationHeader, "test-corr-123");

        var response = await client.SendAsync(request);

        response.Headers.TryGetValues(CorrelationHeader, out var values).ShouldBeTrue();
        values!.Single().ShouldBe("test-corr-123");
    }

    [Fact]
    [Trait("Requirement", "NFR-OBS-03")]
    public async Task Metrics_WithoutAuthentication_ExposesHttpRequestMetrics()
    {
        using var client = _factory.CreateClient();

        // Generate at least one observed request so the HTTP metrics have samples.
        await client.GetAsync("/health");

        var response = await client.GetAsync("/metrics");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.ShouldContain("http_requests_received_total");
        body.ShouldContain("http_request_duration_seconds");
    }
}
