namespace Dabu.Data.Storage;

public static class FileSystemProbe
{
    private const string MountInfoPath = "/proc/self/mountinfo";

    private static readonly HashSet<string> NetworkTypes =
    [
        "nfs", "nfs4", "cifs", "smb3", "smbfs", "9p", "ceph", "glusterfs", "afs",
        "fuse.sshfs", "fuse.rclone", "fuse.s3fs", "fuse.davfs2", "fuse.glusterfs",
    ];

    public static string TypeOf(string path) =>
        File.Exists(MountInfoPath) ? TypeOf(path, File.ReadAllText(MountInfoPath)) : "unknown";

    public static string TypeOf(string path, string mountInfo)
    {
        var fullPath = Path.GetFullPath(path);
        var best = (MountPoint: "", Type: "unknown");
        foreach (var line in mountInfo.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var mount = ParseLine(line);
            if (mount is { } found && Contains(found.MountPoint, fullPath) && found.MountPoint.Length >= best.MountPoint.Length)
            {
                best = found;
            }
        }

        return best.Type;
    }

    public static bool IsNetwork(string fileSystemType) => NetworkTypes.Contains(fileSystemType);

    private static (string MountPoint, string Type)? ParseLine(string line)
    {
        var halves = line.Split(" - ", 2);
        if (halves.Length != 2)
        {
            return null;
        }

        var fields = halves[0].Split(' ');
        var type = halves[1].Split(' ')[0];
        return fields.Length < 5 ? null : (Unescape(fields[4]), type);
    }

    private static bool Contains(string mountPoint, string path) =>
        mountPoint == "/" || path == mountPoint || path.StartsWith(mountPoint + "/", StringComparison.Ordinal);

    private static string Unescape(string field) => field
        .Replace("\\040", " ")
        .Replace("\\011", "\t")
        .Replace("\\012", "\n")
        .Replace("\\134", "\\");
}
