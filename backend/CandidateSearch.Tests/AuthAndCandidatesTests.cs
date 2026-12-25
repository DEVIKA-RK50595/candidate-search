using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace CandidateSearch.Tests;

public sealed class AuthAndCandidatesTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client;

    public AuthAndCandidatesTests(WebApplicationFactory<Program> factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task CandidatesMe_WithoutToken_ReturnsUnauthorized()
    {
        var response = await _client.GetAsync("/api/candidates/me");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task CandidatesSearch_WithoutToken_ReturnsUnauthorized()
    {
        var response = await _client.GetAsync("/api/candidates?education=B.Tech&location=Kerala");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task CandidatesMe_WithInvalidToken_ReturnsUnauthorized()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/candidates/me");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "invalid.token.here");

        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task LoginAndFetchProfile_ReturnsOkAndCandidateData()
    {
        var loginResponse = await _client.PostAsJsonAsync("/api/auth/login", new
        {
            email = "devika@example.com",
            password = "Password@123"
        });

        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        var auth = await loginResponse.Content.ReadFromJsonAsync<TokenResponse>();
        Assert.NotNull(auth);
        Assert.False(string.IsNullOrWhiteSpace(auth!.Token));

        using var meRequest = new HttpRequestMessage(HttpMethod.Get, "/api/candidates/me");
        meRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);

        var meResponse = await _client.SendAsync(meRequest);
        Assert.Equal(HttpStatusCode.OK, meResponse.StatusCode);

        var body = await meResponse.Content.ReadAsStringAsync();
        Assert.Contains("devika@example.com", body);
        Assert.DoesNotContain("passwordHash", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Register_DuplicateEmail_ReturnsConflict()
    {
        var response = await _client.PostAsJsonAsync("/api/auth/register", new
        {
            email = "devika@example.com",
            password = "Password@123",
            fullName = "Devika Duplicate",
            dateOfBirth = "2003-05-15",
            gender = "Female",
            location = "Kerala",
            education = "B.Tech"
        });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task CandidatesSearch_WithFiltersAndLimit_ReturnsMatchingItems()
    {
        var loginResponse = await _client.PostAsJsonAsync("/api/auth/login", new
        {
            email = "devika@example.com",
            password = "Password@123"
        });
        var auth = await loginResponse.Content.ReadFromJsonAsync<TokenResponse>();

        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            "/api/candidates?education=B.Tech&location=Kerala&limit=1");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", auth!.Token);

        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("devika@example.com", body);
        Assert.Contains("nani@example.com", body);
    }

    [Fact]
    public async Task CandidatesSearch_WithNonExistentLocation_ReturnsEmptyList()
    {
        var loginResponse = await _client.PostAsJsonAsync("/api/auth/login", new
        {
            email = "devika@example.com",
            password = "Password@123"
        });
        var auth = await loginResponse.Content.ReadFromJsonAsync<TokenResponse>();

        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            "/api/candidates?location=NoSuchCityXYZ&limit=10");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", auth!.Token);

        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("devika@example.com", body);
    }

    [Fact]
    public async Task CandidatesSearch_ExcludesSelfAndOtherTenantCandidates()
    {
        var loginResponse = await _client.PostAsJsonAsync("/api/auth/login", new
        {
            email = "devika@example.com",
            password = "Password@123"
        });
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        var auth = await loginResponse.Content.ReadFromJsonAsync<TokenResponse>();
        Assert.NotNull(auth);

        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            "/api/candidates?education=B.Tech&location=Kerala&limit=50");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", auth!.Token);

        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("devika@example.com", body);
        Assert.DoesNotContain("tenantb.candidate@example.com", body);
    }

    private sealed record TokenResponse(string Token);
}