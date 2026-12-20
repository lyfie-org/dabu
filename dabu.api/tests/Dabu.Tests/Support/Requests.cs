using System.Net.Http.Json;

namespace Dabu.Tests.Support;

public static class Requests
{
    public const string Password = "correct horse battery";

    public static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public static Task<HttpResponseMessage> CreateFirstAccount(this HttpClient client, string userName = "asha", string password = Password) =>
        client.PostAsJsonAsync("/api/v1/setup", new { userName, displayName = "Asha", password }, Cancellation);

    public static Task<HttpResponseMessage> CreateMember(this HttpClient client, string userName, string password = Password) =>
        client.PostAsJsonAsync("/api/v1/users", new { userName, displayName = userName, password }, Cancellation);

    public static Task<HttpResponseMessage> SignIn(this HttpClient client, string userName, string password = Password) =>
        client.PostAsJsonAsync("/api/v1/session", new { userName, password }, Cancellation);

    public static Task<HttpResponseMessage> SecondFactor(this HttpClient client, string code) =>
        client.PostAsJsonAsync("/api/v1/session/second-factor", new { code }, Cancellation);

    public static async Task<T> ReadAsync<T>(this HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<T>(Cancellation))!;
}
