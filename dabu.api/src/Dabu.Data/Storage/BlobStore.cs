namespace Dabu.Data.Storage;

public sealed class BlobStore(DataDirectory directory)
{
    public async Task SaveAsync(string sha256, byte[] content, CancellationToken cancellationToken)
    {
        var path = PathOf(sha256);
        if (File.Exists(path))
        {
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var incoming = $"{path}.{Guid.NewGuid():N}.incoming";
        await using (var stream = new FileStream(incoming, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, FileOptions.WriteThrough))
        {
            await stream.WriteAsync(content, cancellationToken);
        }

        try
        {
            File.Move(incoming, path);
        }
        catch (IOException) when (File.Exists(path))
        {
            File.Delete(incoming);
        }
    }

    public Stream OpenRead(string sha256) => new FileStream(PathOf(sha256), FileMode.Open, FileAccess.Read, FileShare.Read);

    public void Delete(string sha256) => File.Delete(PathOf(sha256));

    private string PathOf(string sha256) => Path.Combine(directory.BlobFolder, sha256[..2], sha256);
}
