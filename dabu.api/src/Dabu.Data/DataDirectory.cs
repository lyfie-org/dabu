namespace Dabu.Data;

public sealed record DataDirectory(string Root)
{
    public string DatabaseFile => Path.Combine(Root, "dabu.db");

    public string SnapshotFolder => Path.Combine(Root, "snapshots");

    public string BlobFolder => Path.Combine(Root, "blobs");

    public string SecretKeyFile => Path.Combine(Root, "keys", "secrets.key");
}
