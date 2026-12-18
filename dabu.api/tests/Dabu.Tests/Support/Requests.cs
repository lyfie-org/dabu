using System.Net.Http.Json;

namespace Dabu.Tests.Support;

public static class Requests
{
    public const string Password = "correct horse battery";

    public static Task<HttpResponseMessage> CreateFirstAccount(this HttpClient client, string userName = "asha", string password = Password) =>
        client.PostAsJsonAsync("/api/v1/setup", new { userName, displayName = "Asha", password }, TestContext.Current.CancellationToken);

    public static Task<HttpResponseMessage> SignIn(this HttpClient client, string userName, string password) =>
        client.PostAsJsonAsync("/api/v1/session", new { userName, password }, TestContext.Current.CancellationToken);
}
