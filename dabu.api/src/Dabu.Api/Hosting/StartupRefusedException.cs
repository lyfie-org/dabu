namespace Dabu.Api.Hosting;

public sealed class StartupRefusedException(string message) : Exception(message);
