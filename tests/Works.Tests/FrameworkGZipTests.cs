// FrameworkGZip (src/Runtime/FrameworkGZip.cs): the game's gzip reads stop at the end of the first member, as on .NET
// Framework, whatever follows it (#8: Expedition's spearshaft.item failed to load on .NET 10).
using System;
using System.IO;
using System.IO.Compression;
using UnderRailWorks.Internal;
using Xunit;

public class FrameworkGZipTests
{
    static byte[] Data(int size, int seed)
    {
        var data = new byte[size];
        var rnd = new Random(seed);
        for (int i = 0; i < size; i++) data[i] = (byte)rnd.Next(0, 16);
        return data;
    }

    static byte[] Gzip(byte[] data)
    {
        var ms = new MemoryStream();
        using (var gz = new GZipStream(ms, CompressionMode.Compress)) gz.Write(data, 0, data.Length);
        return ms.ToArray();
    }

    static byte[] Join(params byte[][] parts)
    {
        var ms = new MemoryStream();
        foreach (var p in parts) ms.Write(p, 0, p.Length);
        return ms.ToArray();
    }

    // As the game's eoq readers do: Read in 4096-byte steps until 0.
    static byte[] ReadAll(Stream gz)
    {
        var output = new MemoryStream();
        var buffer = new byte[4096];
        int n;
        while ((n = gz.Read(buffer, 0, buffer.Length)) != 0) output.Write(buffer, 0, n);
        gz.Dispose();
        return output.ToArray();
    }

    static byte[] Garbage(int size, params byte[] start)
    {
        var b = new byte[size];
        new Random(7).NextBytes(b);
        start.CopyTo(b, 0);
        return b;
    }

    // The case of the report, the way DeserializeFromBinaryFileCompressed reads it: the file (a 24-byte header, then
    // 396 bytes of gzip) copied into a 512-byte pooled buffer whose stale bytes after it start with 1F 8B 08, the
    // MemoryStream over the whole buffer, read from after the header.
    [Fact]
    public void PooledBufferWithStaleGzipMagic()
    {
        var data = Data(686, 1);
        var member = Gzip(data);
        var buffer = Join(new byte[24], member, Garbage(512 - 24 - member.Length, 0x1F, 0x8B, 0x08));
        Assert.Equal(512, buffer.Length);

        // .NET's own GZipStream reads on into the stale bytes (the cause; on .NET Framework this read was fine).
        var plain = new MemoryStream(buffer) { Position = 24 };
        var ex = Assert.Throws<InvalidDataException>(() => ReadAll(new GZipStream(plain, CompressionMode.Decompress)));
        Assert.Contains("unsupported compression method", ex.Message);

        var fixedRead = new MemoryStream(buffer) { Position = 24 };
        Assert.Equal(data, ReadAll(FrameworkGZip.Open(fixedRead, CompressionMode.Decompress)));
    }

    [Theory]
    [InlineData(0)]          // nothing after the member
    [InlineData(1)]          // zeros
    [InlineData(2)]          // bytes that aren't gzip
    [InlineData(3)]          // the start of a stale gzip member (.NET decodes it as more data)
    [InlineData(4)]          // a whole second member (.NET Framework reads only the first)
    [InlineData(5)]          // a lone 1F
    public void OnlyTheFirstMember(int tail)
    {
        var data = Data(686, 2);
        var member = Gzip(data);
        var after = new[] { new byte[0], new byte[116], Garbage(116, 0x5A), Gzip(Data(3000, 3)), Gzip(Data(50, 4)), new byte[] { 0x1F } }[tail];
        if (tail == 3) Array.Resize(ref after, 60);
        Assert.Equal(data, ReadAll(FrameworkGZip.Open(new MemoryStream(Join(member, after)), CompressionMode.Decompress)));
    }

    // A member longer than DeflateStream's read buffer, ending at every offset around a buffer's end (the trailer then
    // not yet read when the deflate data ends), followed by 1F 8B garbage.
    [Fact]
    public void LargeMemberAnyAlignment()
    {
        var rnd = new Random(5);
        var data = new byte[200000];
        rnd.NextBytes(data);                                   // incompressible: stored blocks, a long member
        var member = Gzip(data);
        for (int pad = 0; pad < 24; pad++)
        {
            var buffer = Join(new byte[pad], member, Garbage(40, 0x1F, 0x8B, 0x08));
            var s = new MemoryStream(buffer) { Position = pad };
            Assert.Equal(data, ReadAll(FrameworkGZip.Open(s, CompressionMode.Decompress)));
        }
    }

    // A source that gives one byte per Read: the deflate pass then stops right at the deflate data's end, and the
    // trailer is read after it.
    [Fact]
    public void TrailerReadAfterTheDeflateData()
    {
        var data = Data(3000, 12);
        var bytes = Join(Gzip(data), Garbage(20, 0x1F, 0x8B, 0x08));
        Assert.Equal(data, ReadAll(FrameworkGZip.Open(new Trickle(bytes), CompressionMode.Decompress)));
    }

    sealed class Trickle : MemoryStream
    {
        public Trickle(byte[] b) : base(b) { }
        public override int Read(byte[] buffer, int offset, int count) { return base.Read(buffer, offset, Math.Min(count, 1)); }
    }

    // A header with the optional fields (FEXTRA, FNAME, FCOMMENT) other gzip writers set.
    [Fact]
    public void HeaderWithOptionalFields()
    {
        var data = Data(1000, 6);
        var member = Gzip(data);
        var header = new byte[] { 0x1F, 0x8B, 8, 4 | 8 | 16, 0, 0, 0, 0, 0, 255, 3, 0, 1, 2, 3, (byte)'a', 0, (byte)'c', 0 };
        var withFields = Join(header, member.AsSpan(10).ToArray(), Garbage(30, 0x1F, 0x8B, 0x08));
        Assert.Equal(data, ReadAll(FrameworkGZip.Open(new MemoryStream(withFields), CompressionMode.Decompress)));
    }

    // Compressed and read back as the game writes and reads its files: unchanged.
    [Fact]
    public void RoundTrip()
    {
        var data = Data(50000, 8);
        var written = new MemoryStream();
        var gz = FrameworkGZip.Open(written, CompressionMode.Compress);
        gz.Write(data, 0, data.Length);
        gz.Dispose();
        Assert.Equal(Gzip(data), written.ToArray());     // the same bytes as GZipStream writes
        Assert.Equal(data, ReadAll(FrameworkGZip.Open(new MemoryStream(written.ToArray()), CompressionMode.Decompress)));
        Assert.Empty(ReadAll(FrameworkGZip.Open(new MemoryStream(Gzip(new byte[0])), CompressionMode.Decompress)));
    }

    // What isn't a whole gzip member is read by .NET's GZipStream as before: the same result or the same error.
    [Fact]
    public void NotGzipAsBefore()
    {
        var notGzip = Garbage(300, 0x42);
        Assert.Throws<InvalidDataException>(() => ReadAll(new GZipStream(new MemoryStream(notGzip), CompressionMode.Decompress)));
        Assert.Throws<InvalidDataException>(() => ReadAll(FrameworkGZip.Open(new MemoryStream(notGzip), CompressionMode.Decompress)));

        var badCrc = Gzip(Data(500, 9));
        badCrc[badCrc.Length - 6] ^= 0xFF;
        Assert.Throws<InvalidDataException>(() => ReadAll(new GZipStream(new MemoryStream(badCrc), CompressionMode.Decompress)));
        Assert.Throws<InvalidDataException>(() => ReadAll(FrameworkGZip.Open(new MemoryStream(badCrc), CompressionMode.Decompress)));

        Assert.Empty(ReadAll(new GZipStream(new MemoryStream(new byte[0]), CompressionMode.Decompress)));
        Assert.Empty(ReadAll(FrameworkGZip.Open(new MemoryStream(new byte[0]), CompressionMode.Decompress)));

        var truncated = Gzip(Data(5000, 10));
        Array.Resize(ref truncated, truncated.Length / 2);
        Assert.Equal(Outcome(() => ReadAll(new GZipStream(new MemoryStream(truncated), CompressionMode.Decompress))),
            Outcome(() => ReadAll(FrameworkGZip.Open(new MemoryStream(truncated), CompressionMode.Decompress))));
    }

    static string Outcome(Func<byte[]> read)
    {
        try { return "read " + Convert.ToBase64String(read()); }
        catch (Exception ex) { return ex.GetType().Name; }
    }

    // Closing the reader closes the stream it was given, as GZipStream does.
    [Fact]
    public void ClosesTheSource()
    {
        var source = new MemoryStream(Gzip(Data(100, 11)));
        ReadAll(FrameworkGZip.Open(source, CompressionMode.Decompress));
        Assert.False(source.CanRead);
    }
}
