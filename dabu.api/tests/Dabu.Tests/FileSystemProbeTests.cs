using Dabu.Data.Storage;

namespace Dabu.Tests;

public sealed class FileSystemProbeTests
{
    private const string MountInfo = """
        22 1 259:2 / / rw,relatime - ext4 /dev/nvme0n1p2 rw
        40 22 0:41 / /mnt/nas rw,relatime - nfs4 nas:/export rw
        41 22 0:42 / /mnt/my\040share rw,relatime - cifs //nas/share rw
        42 40 259:3 / /mnt/nas/local rw,relatime - xfs /dev/sdb1 rw
        """;

    [Theory]
    [InlineData("/data", "ext4")]
    [InlineData("/mnt/nas/dabu", "nfs4")]
    [InlineData("/mnt/my share/dabu", "cifs")]
    [InlineData("/mnt/nas/local/dabu", "xfs")]
    [InlineData("/mnt/nasty", "ext4")]
    public void TheDeepestMountDecidesTheType(string path, string expected)
    {
        Assert.Equal(expected, FileSystemProbe.TypeOf(path, MountInfo));
    }

    [Theory]
    [InlineData("nfs4", true)]
    [InlineData("cifs", true)]
    [InlineData("fuse.sshfs", true)]
    [InlineData("ext4", false)]
    [InlineData("overlay", false)]
    public void NetworkFileSystemsAreRecognised(string type, bool expected)
    {
        Assert.Equal(expected, FileSystemProbe.IsNetwork(type));
    }
}
