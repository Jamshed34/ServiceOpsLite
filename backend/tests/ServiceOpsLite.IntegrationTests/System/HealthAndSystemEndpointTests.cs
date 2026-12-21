using System.Net;
using System.Net.Http.Json;
using ServiceOpsLite.Application.System;
using ServiceOpsLite.IntegrationTests.Fixtures;

namespace ServiceOpsLite.IntegrationTests.System;

public sealed class HealthAndSystemEndpointTests(PostgresApiFactory factory)
    : IClassFixture<PostgresApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task GetHealthLive_ShouldReturnHealthy()
    {
        var response = await _client.GetAsync("/health/live");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", body);
    }

    [Fact]
    public async Task GetHealthReady_ShouldReturnHealthyWhenPostgresIsReachable()
    {
        var response = await _client.GetAsync("/health/ready");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", body);
    }

    [Fact]
    public async Task GetSystemInfo_ShouldReturnMetadataWithoutSecrets()
    {
        var response = await _client.GetAsync("/api/v1/system/info");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var raw = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("testpassword", raw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("ConnectionString", raw, StringComparison.OrdinalIgnoreCase);

        var payload = await response.Content.ReadFromJsonAsync<SystemInfoDto>();
        Assert.NotNull(payload);
        Assert.Equal("ServiceOpsLite.Api", payload.Service);
        Assert.Equal("Testing", payload.Environment);
        Assert.False(string.IsNullOrWhiteSpace(payload.Version));
    }
}
