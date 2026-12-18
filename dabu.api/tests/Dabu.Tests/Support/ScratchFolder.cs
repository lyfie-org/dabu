namespace Dabu.Tests.Support;

public static class ScratchFolder
{
    public static string Create()
    {
        var path = Path.Combine(Path.GetTempPath(), "dabu-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }
}
