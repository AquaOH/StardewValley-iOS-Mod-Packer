using System.Buffers.Binary;

namespace XLGIOS;

// Stardew 1.6.15 uses raw LZ4 blocks with a 9-byte header, not LZ4 frames.
internal sealed class LanCodec
{
    const int Limit = 64 * 1024 * 1024;
    const byte Marker = 127;
    static InvalidDataException Invalid() => new("Invalid LAN packet");

    public byte[] CompressAbove(byte[] data, int threshold)
    {
        if (data.Length < threshold) return data;
        if (data.Length > Limit) throw Invalid();
        var buffer = new byte[9 + data.Length + data.Length / 255 + 16];
        int pos = 9, anchor = 0;
        void Extra(int length)
        {
            for (; length >= 255; length -= 255) buffer[pos++] = 255;
            if (length >= 0) buffer[pos++] = (byte)length;
        }
        void Sequence(int end, int matchCode)
        {
            int count = end - anchor;
            buffer[pos++] = (byte)((Math.Min(count, 15) << 4) | Math.Min(matchCode, 15));
            Extra(count - 15);
            Buffer.BlockCopy(data, anchor, buffer, pos, count);
            pos += count;
        }
        // Leave the last five bytes literal and start the final match at least 12 bytes before EOF.
        var table = new int[4096];
        for (int i = 0; i <= data.Length - 12; i++)
        {
            uint word = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(i));
            int key = (int)(unchecked(word * 2654435761u) >> 20);
            int prev = table[key] - 1;
            table[key] = i + 1;
            if (prev < 0 || i - prev > 65535 ||
                word != BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(prev))) continue;
            int n = 4;
            while (i + n < data.Length - 5 && data[prev + n] == data[i + n]) n++;
            Sequence(i, n - 4);
            BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(pos), (ushort)(i - prev));
            pos += 2;
            Extra(n - 19);
            anchor = i + n;
            i = anchor - 1;
        }
        Sequence(data.Length, 0);
        buffer[0] = Marker;
        BinaryPrimitives.WriteInt32LittleEndian(buffer.AsSpan(1), pos - 9);
        BinaryPrimitives.WriteInt32LittleEndian(buffer.AsSpan(5), data.Length);
        return buffer[..pos];
    }

    public byte[] DecompressBytes(byte[] data)
    {
        if (data.Length == 0 || data[0] != Marker) return data;
        using var stream = new MemoryStream(data, false);
        TryDecompressStream(stream, out var result);
        return result;
    }

    public bool TryDecompressStream(Stream stream, out byte[] result)
    {
        result = null!;
        long start = stream.Position;
        if (stream.ReadByte() != Marker) {
            stream.Position = start;
            return false;
        }
        Span<byte> header = stackalloc byte[8];
        stream.ReadExactly(header);
        int count = BinaryPrimitives.ReadInt32LittleEndian(header);
        int size = BinaryPrimitives.ReadInt32LittleEndian(header[4..]);
        if (count < 1 || count > Limit + Limit / 255 + 16 || (uint)size > Limit ||
            size > 255L * count || count > stream.Length - stream.Position) throw Invalid();
        var block = new byte[count];
        stream.ReadExactly(block);
        var output = new byte[size];
        int p = 0, written = 0;
        int Length(int n)
        {
            if (n == 15) {
                byte extra;
                do {
                    if (p >= count || n > size) throw Invalid();
                    extra = block[p++];
                    n += extra;
                } while (extra == 255);
            }
            return n;
        }
        while (p < count) {
            int token = block[p++];
            int literals = Length(token >> 4);
            if (literals > count - p || literals > size - written) throw Invalid();
            Buffer.BlockCopy(block, p, output, written, literals);
            p += literals;
            written += literals;
            if (p == count && written == size) {
                result = output;
                return true;
            }
            if (count - p < 2) throw Invalid();
            int offset = BinaryPrimitives.ReadUInt16LittleEndian(block.AsSpan(p));
            p += 2;
            int match = Length(token & 15) + 4;
            if (offset == 0 || offset > written || match > size - written) throw Invalid();
            // Overlapping matches can refer to bytes produced by this same copy.
            for (int j = 0; j < match; j++) {
                output[written] = output[written - offset];
                written++;
            }
        }
        throw Invalid();
    }
}
