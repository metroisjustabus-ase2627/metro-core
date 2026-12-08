using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Metro.Integration.Tests.Infrastructure;

internal static class ApiTestClient
{
    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static async Task<(HttpResponseMessage Response, Guid? Id)> RegisterAsync(
        HttpClient client,
        string email,
        string password,
        string? role = null)
    {
        object payload = role is null
            ? new { email, password }
            : new { email, password, role };

        var response = await client.PostAsJsonAsync("/api/v1/users", payload);
        Guid? id = null;

        if (response.IsSuccessStatusCode)
        {
            var envelope = await response.Content.ReadFromJsonAsync<ApiEnvelope<CreatedIdDto>>(JsonOptions);
            id = envelope?.Data?.Id;
        }

        return (response, id);
    }

    public static async Task<(HttpResponseMessage Response, LoginDto? Tokens)> LoginAsync(
        HttpClient client,
        string email,
        string password)
    {
        var response = await client.PostAsJsonAsync("/api/v1/login", new { email, password });
        LoginDto? tokens = null;

        if (response.IsSuccessStatusCode)
        {
            var envelope = await response.Content.ReadFromJsonAsync<ApiEnvelope<LoginDto>>(JsonOptions);
            tokens = envelope?.Data;
        }

        return (response, tokens);
    }

    public static void UseBearer(this HttpClient client, string accessToken)
    {
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
    }

    public static void ClearBearer(this HttpClient client)
    {
        client.DefaultRequestHeaders.Authorization = null;
    }

    public sealed record ApiEnvelope<T>(int Status, string Message, T? Data);
    public sealed record CreatedIdDto(Guid Id);
    public sealed record LoginDto(string AccessToken, string RefreshToken, int ExpiresIn);
    public sealed record UserDto(Guid Id, string Email, string Role, bool IsActive);
}
