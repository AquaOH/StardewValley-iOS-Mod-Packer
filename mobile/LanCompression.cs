using StardewValley.Network.Compress;
using System.Reflection;

namespace XLGIOS;

internal sealed class LanCompression : INetCompression
{
    readonly LanCodec codec = new();
    public byte[] CompressAbove(byte[] data, int threshold) => codec.CompressAbove(data, threshold);
    public byte[] DecompressBytes(byte[] data) => codec.DecompressBytes(data);
    public bool TryDecompressStream(Stream stream, out byte[] result) => codec.TryDecompressStream(stream, out result);

    internal static bool Install()
    {
        var field = typeof(StardewValley.Program).GetField("netCompression",
            BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        if (field?.GetValue(null)?.GetType().FullName != "StardewValley.Network.Compress.LZ4NetCompression")
            return false;
        field.SetValue(null, new LanCompression());
        return field.GetValue(null) is LanCompression;
    }
}
