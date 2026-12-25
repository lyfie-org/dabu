namespace Dabu.Tests.Support;

public static class FormatFixtures
{
    public static string Folder { get; } = FindFolder();

    public static IEnumerable<string> FormatFolders() => Directory.GetDirectories(Folder).Where(folder => File.Exists(Path.Combine(folder, "format.json"))).Order();

    public static IEnumerable<string> Files() =>
        FormatFolders()
            .SelectMany(folder => Directory.GetFiles(Path.Combine(folder, "fixtures")))
            .Where(file => !file.EndsWith(".expected.json", StringComparison.Ordinal))
            .Order();

    public static string ExpectedFor(string fixture) => Path.ChangeExtension(fixture, null) + ".expected.json";

    private static string FindFolder()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Dabu.slnx")))
        {
            directory = directory.Parent;
        }

        return directory is null
            ? throw new DirectoryNotFoundException("The tests must run inside the repository, next to the formats folder.")
            : Path.Combine(directory.FullName, "formats");
    }
}
