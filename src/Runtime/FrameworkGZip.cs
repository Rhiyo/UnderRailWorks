// The game's gzip reading as on .NET Framework (#8). The game reads all its compressed data in eoq (the item, character,
// map and dialog files of data\, the world map, saves' bulk storage chunks, config.dat, exported characters):
// DeserializeFromBinaryFileCompressed and DeserializeFromBinaryCompressed, each with new GZipStream(stream, Decompress).
// .NET Framework's GZipStream stops at the end of the first gzip member and ignores what follows. Modern .NET's reads
// on: when the bytes after a member start with 1F 8B (the gzip magic) it parses them as another member, and garbage
// there throws InvalidDataException ("The archive entry was compressed using an unsupported compression method").
// The game does leave bytes after the member: DeserializeFromBinaryFileCompressed copies the file into a pooled buffer
// (dh4.c: the size rounded up to a power of two, contents left from the buffer's last use) and reads the whole buffer;
// bulk storage reads an item from a MemoryStream over its whole chunk. So a file loaded right after another left 1F 8B
// at the wrong place failed (Expedition's spearshaft.item, 396 bytes of gzip in a 512-byte buffer), and stale bytes
// that happen to form a gzip header were decoded as extra data.
//
// The patching (src/Installer/Installer.cs, FrameworkGzip) turns those two `new GZipStream(s, Decompress)` into
// Open(s, Decompress): a real GZipStream (.NET's own decoder and CRC check) over the first member's bytes only. The
// member's end is found by decoding it once as raw deflate (DeflateStream stops at the last block and reads at most
// one buffer further), then finding its trailer (CRC-32 and length of what was decoded) right after. Anything that
// doesn't parse that way (not gzip, truncated, a bad CRC) is read as before: a GZipStream over the same bytes and the
// rest of the stream, so .NET's own error or result is unchanged. Compressing (saves, config.dat) is never touched.
using System;
using System.IO;
using System.IO.Compression;

namespace UnderRailWorks.Internal
{

public static class FrameworkGZip
{
    // Replaces `new GZipStream(source, mode)` in the game's readers. Closing the result closes source, as before.
    public static GZipStream Open(Stream source, CompressionMode mode)
    {
        if (mode != CompressionMode.Decompress || source == null) return new GZipStream(source, mode);
        var read = new Recorder(source);
        int member = FirstMember(read);
        var bytes = read.Bytes;
        return member > 0
            ? new GZipStream(new Replay(bytes, member, null, source), CompressionMode.Decompress)
            : new GZipStream(new Replay(bytes, bytes.Length, source, source), CompressionMode.Decompress);
    }

    // The length of the first gzip member from the start of what read records, or 0 when it isn't a whole member.
    static int FirstMember(Recorder read)
    {
        // Header (RFC 1952): 1F 8B, CM 8 (deflate), FLG, MTIME(4), XFL, OS; FEXTRA, FNAME, FCOMMENT, FHCRC as flagged.
        int id1 = read.ReadByte(), id2 = read.ReadByte(), cm = read.ReadByte(), flags = read.ReadByte();
        if (id1 != 0x1F || id2 != 0x8B || cm != 8 || flags < 0 || (flags & 0xE0) != 0) return 0;
        for (int i = 0; i < 6; i++) if (read.ReadByte() < 0) return 0;
        if ((flags & 4) != 0)
        {
            int lo = read.ReadByte(), hi = read.ReadByte();
            if (hi < 0) return 0;
            for (int i = 0, n = lo | hi << 8; i < n; i++) if (read.ReadByte() < 0) return 0;
        }
        for (int bit = 8; bit <= 16; bit <<= 1)
            if ((flags & bit) != 0) { int b; do b = read.ReadByte(); while (b > 0); if (b < 0) return 0; }
        if ((flags & 2) != 0 && (read.ReadByte() < 0 || read.ReadByte() < 0)) return 0;
        int header = read.Count;

        uint crc = 0xFFFFFFFF, length = 0;
        try
        {
            using (var deflate = new DeflateStream(read, CompressionMode.Decompress, true))
            {
                var buffer = new byte[16384];
                int n;
                while ((n = deflate.Read(buffer, 0, buffer.Length)) > 0)
                {
                    crc = Crc32(crc, buffer, n);
                    length += (uint)n;
                }
            }
        }
        catch (InvalidDataException) { return 0; }
        crc = ~crc;

        // The trailer follows the deflate data, which ended within what was read (DeflateStream may have stopped right at
        // its end: then the 8 bytes are still to come).
        var trailer = new byte[8];
        BitConverter.GetBytes(crc).CopyTo(trailer, 0);
        BitConverter.GetBytes(length).CopyTo(trailer, 4);
        if (!BitConverter.IsLittleEndian) { Array.Reverse(trailer, 0, 4); Array.Reverse(trailer, 4, 4); }
        int at = Find(read.Bytes, read.Count, header, trailer);
        if (at < 0)
        {
            for (int i = 0; i < 8 && read.ReadByte() >= 0; i++) { }
            at = Find(read.Bytes, read.Count, header, trailer);
        }
        return at < 0 ? 0 : at + 8;
    }

    static int Find(byte[] data, int count, int from, byte[] what)
    {
        for (int i = from; i + what.Length <= count; i++)
        {
            i = Array.IndexOf(data, what[0], i, count - what.Length + 1 - i);
            if (i < 0) return -1;
            int j = 1;
            while (j < what.Length && data[i + j] == what[j]) j++;
            if (j == what.Length) return i;
        }
        return -1;
    }

    // CRC-32 (gzip's), eight bytes a step (slicing-by-8: Table[k] is the CRC of a byte followed by k zero bytes).
    static readonly uint[][] Table = MakeTable();
    static uint[][] MakeTable()
    {
        var t = new uint[8][];
        for (int k = 0; k < 8; k++) t[k] = new uint[256];
        for (uint i = 0; i < 256; i++)
        {
            uint c = i;
            for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1;
            t[0][i] = c;
        }
        for (int i = 0; i < 256; i++)
            for (int k = 1; k < 8; k++) t[k][i] = t[0][t[k - 1][i] & 0xFF] ^ (t[k - 1][i] >> 8);
        return t;
    }
    static uint Crc32(uint crc, byte[] data, int count)
    {
        uint[] t0 = Table[0], t1 = Table[1], t2 = Table[2], t3 = Table[3], t4 = Table[4], t5 = Table[5], t6 = Table[6], t7 = Table[7];
        int i = 0;
        for (; i + 8 <= count; i += 8)
        {
            uint a = crc ^ (uint)(data[i] | data[i + 1] << 8 | data[i + 2] << 16 | data[i + 3] << 24);
            uint b = (uint)(data[i + 4] | data[i + 5] << 8 | data[i + 6] << 16 | data[i + 7] << 24);
            crc = t7[a & 0xFF] ^ t6[(a >> 8) & 0xFF] ^ t5[(a >> 16) & 0xFF] ^ t4[a >> 24]
                ^ t3[b & 0xFF] ^ t2[(b >> 8) & 0xFF] ^ t1[(b >> 16) & 0xFF] ^ t0[b >> 24];
        }
        for (; i < count; i++) crc = t0[(crc ^ data[i]) & 0xFF] ^ (crc >> 8);
        return crc;
    }

    // Reads source and keeps every byte read (Bytes: a copy; Count: how many), for the header, the deflate pass and the replay.
    sealed class Recorder : Stream
    {
        readonly Stream source;
        byte[] kept = new byte[512];
        public int Count;
        public Recorder(Stream source) { this.source = source; }
        public byte[] Bytes { get { var b = new byte[Count]; Buffer.BlockCopy(kept, 0, b, 0, Count); return b; } }
        public override int Read(byte[] buffer, int offset, int count)
        {
            int n = source.Read(buffer, offset, count);
            if (n <= 0) return 0;
            if (Count + n > kept.Length) Array.Resize(ref kept, Math.Max(kept.Length * 2, Count + n));
            Buffer.BlockCopy(buffer, offset, kept, Count, n);
            Count += n;
            return n;
        }
        public override int ReadByte()
        {
            var one = new byte[1];
            return Read(one, 0, 1) == 1 ? one[0] : -1;
        }
        public override bool CanRead { get { return true; } }
        public override bool CanSeek { get { return false; } }
        public override bool CanWrite { get { return false; } }
        public override long Length { get { throw new NotSupportedException(); } }
        public override long Position { get { throw new NotSupportedException(); } set { throw new NotSupportedException(); } }
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) { throw new NotSupportedException(); }
        public override void SetLength(long value) { throw new NotSupportedException(); }
        public override void Write(byte[] buffer, int offset, int count) { throw new NotSupportedException(); }
    }

    // The recorded bytes (the first end of them), then rest (null: nothing more); closing it closes owner.
    sealed class Replay : Stream
    {
        readonly byte[] bytes;
        readonly int end;
        readonly Stream rest, owner;
        int at;
        public Replay(byte[] bytes, int end, Stream rest, Stream owner) { this.bytes = bytes; this.end = end; this.rest = rest; this.owner = owner; }
        public override int Read(byte[] buffer, int offset, int count)
        {
            if (at < end)
            {
                int n = Math.Min(count, end - at);
                Buffer.BlockCopy(bytes, at, buffer, offset, n);
                at += n;
                return n;
            }
            return rest == null ? 0 : rest.Read(buffer, offset, count);
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) owner.Dispose();
            base.Dispose(disposing);
        }
        public override bool CanRead { get { return true; } }
        public override bool CanSeek { get { return false; } }
        public override bool CanWrite { get { return false; } }
        public override long Length { get { throw new NotSupportedException(); } }
        public override long Position { get { throw new NotSupportedException(); } set { throw new NotSupportedException(); } }
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) { throw new NotSupportedException(); }
        public override void SetLength(long value) { throw new NotSupportedException(); }
        public override void Write(byte[] buffer, int offset, int count) { throw new NotSupportedException(); }
    }
}

}
