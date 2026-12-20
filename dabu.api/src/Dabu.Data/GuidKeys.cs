namespace Dabu.Data;

internal static class GuidKeys
{
    public static List<byte[]> Of(IEnumerable<Guid> ids) => ids.Select(id => id.ToByteArray(bigEndian: true)).ToList();
}
