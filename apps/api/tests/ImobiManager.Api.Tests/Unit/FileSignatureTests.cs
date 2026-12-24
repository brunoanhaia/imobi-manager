using System.Buffers.Binary;
using System.Text;
using ImobiManager.Api.Common;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace ImobiManager.Api.Tests.Unit;

public class FileSignatureTests
{
    // 1x1 transparent PNG with valid IHDR/IDAT/IEND chunks (CRCs included).
    private const string PngBase64 =
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==";

    private static byte[] Png() => Convert.FromBase64String(PngBase64);

    /// <summary>SOI + APP1/EXIF + DQT + SOS + scan data (stuffed FF) + EOI + appended ZIP (polyglot).</summary>
    private static byte[] JpegWithMetadata()
    {
        using var ms = new MemoryStream();
        ms.Write([0xFF, 0xD8]);
        ms.Write([0xFF, 0xE1, 0x00, 0x10]); // APP1 length 16 = 2 + 14 payload bytes
        ms.Write(Encoding.ASCII.GetBytes("Exif\0\0GPS-data"));
        ms.Write([0xFF, 0xDB, 0x00, 0x04, 0x00, 0x01]); // DQT
        ms.Write([0xFF, 0xDA, 0x00, 0x04, 0x01, 0x02]); // SOS header
        ms.Write([0x12, 0x34, 0xFF, 0x00, 0x56]);       // entropy-coded data (FF00 = literal FF)
        ms.Write([0xFF, 0xD9]);                         // EOI
        ms.Write(Encoding.ASCII.GetBytes("PK\x03\x04 appended zip"));
        return ms.ToArray();
    }

    private static readonly byte[] JpegSanitized =
    [
        0xFF, 0xD8,
        0xFF, 0xDB, 0x00, 0x04, 0x00, 0x01,
        0xFF, 0xDA, 0x00, 0x04, 0x01, 0x02,
        0x12, 0x34, 0xFF, 0x00, 0x56,
        0xFF, 0xD9
    ];

    private static byte[] WebpWithMetadata()
    {
        using var ms = new MemoryStream();
        ms.Write(Encoding.ASCII.GetBytes("RIFF"));
        ms.Write([0, 0, 0, 0]); // patched below
        ms.Write(Encoding.ASCII.GetBytes("WEBP"));
        ms.Write(Encoding.ASCII.GetBytes("VP8X"));
        ms.Write([0x0A, 0, 0, 0]);                        // length 10
        ms.Write([0x0C, 0, 0, 0, 0, 0, 0, 0, 1, 0]);      // EXIF|XMP flags set
        ms.Write(Encoding.ASCII.GetBytes("EXIF"));
        ms.Write([0x04, 0, 0, 0]);
        ms.Write(Encoding.ASCII.GetBytes("GPS\0"));
        ms.Write(Encoding.ASCII.GetBytes("VP8 "));
        ms.Write([0x04, 0, 0, 0]);
        ms.Write([1, 2, 3, 4]);
        var bytes = ms.ToArray();
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(4, 4), bytes.Length - 8);
        return bytes;
    }

    private static IFormFile Upload(byte[] bytes, string fileName, string contentType)
    {
        var file = new FormFile(new MemoryStream(bytes), 0, bytes.Length, "arquivo", fileName);
        file.Headers = new HeaderDictionary { ["Content-Type"] = contentType };
        return file;
    }

    // ------------------------------------------------------------------ magic bytes

    [Fact]
    public void Detect_ReadsRealSignatures()
    {
        Assert.Equal(FileKind.Pdf, FileSignature.Detect("%PDF-1.7\n..."u8));
        Assert.Equal(FileKind.Jpeg, FileSignature.Detect(JpegWithMetadata()));
        Assert.Equal(FileKind.Png, FileSignature.Detect(Png()));
        Assert.Equal(FileKind.Webp, FileSignature.Detect(WebpWithMetadata()));
        Assert.Null(FileSignature.Detect("<html><script>alert(1)</script>"u8));
        Assert.Null(FileSignature.Detect("RIFF0000WAVE"u8));
        Assert.Null(FileSignature.Detect("%PNG-demo"u8));
    }

    [Fact]
    public async Task Validate_RejectsEmptyAndDisallowed()
    {
        await Assert.ThrowsAsync<ValidationException>(() =>
            FileSignature.ValidateAsync(Upload([], "vazio.png", "image/png"), FileSignature.PhotoKinds, 1024));
        await Assert.ThrowsAsync<ValidationException>(() =>
            FileSignature.ValidateAsync(Upload("%PDF-1.7"u8.ToArray(), "doc.pdf", "application/pdf"), FileSignature.PhotoKinds, 1024));
        await Assert.ThrowsAsync<ValidationException>(() =>
            FileSignature.ValidateAsync(Upload(Png(), "foto.png", "image/png"), FileSignature.PhotoKinds, 10));
    }

    [Fact]
    public async Task Validate_DerivesKindFromBytesNotFromClientHeaders()
    {
        var (content, kind) = await FileSignature.ValidateAsync(
            Upload(Png(), "foto.html", "text/html"), FileSignature.PhotoKinds, 1024);

        Assert.Equal(FileKind.Png, kind);
        Assert.Equal("image/png", FileSignature.ContentType(kind));
        Assert.Equal(Png(), content); // valid PNG: nothing stripped
    }

    [Fact]
    public async Task Validate_RejectsDisguisedHtml()
    {
        var file = Upload(Encoding.ASCII.GetBytes("<html><script>alert(1)</script></html>"), "foto.png", "image/png");
        await Assert.ThrowsAsync<ValidationException>(() =>
            FileSignature.ValidateAsync(file, FileSignature.PhotoKinds, 1024));
    }

    [Theory]
    [InlineData("<html>x</html>", "image/png")]
    [InlineData("GIF89a....", "image/gif")]
    [InlineData("RIFF0000WEBP", "image/webp")] // header only, no chunk
    public void Sanitize_RejectsMalformedOrUnsupportedImages(string payload, string _)
    {
        var bytes = Encoding.ASCII.GetBytes(payload);
        var kind = FileSignature.Detect(bytes);
        if (kind is null) return; // not recognised at all: rejected earlier by Detect
        Assert.Throws<ValidationException>(() => FileSignature.Sanitize(bytes, kind.Value));
    }

    // ------------------------------------------------------------------ metadata stripping

    [Fact]
    public async Task Validate_JpegStripsExifAndTrailingPayload()
    {
        var (content, kind) = await FileSignature.ValidateAsync(
            Upload(JpegWithMetadata(), "foto.jpg", "image/jpeg"), FileSignature.PhotoKinds, 1024);

        Assert.Equal(FileKind.Jpeg, kind);
        Assert.Equal(JpegSanitized, content);
        Assert.DoesNotContain("GPS", Encoding.ASCII.GetString(content));
        Assert.DoesNotContain("PK", Encoding.ASCII.GetString(content));
    }

    [Fact]
    public void Sanitize_JpegDropsMetadataAfterTheFirstScan()
    {
        // Baseline JPEG with APP1 inserted between the scan and EOI (plus appended bytes after EOI).
        using var ms = new MemoryStream();
        ms.Write(JpegSanitized, 0, JpegSanitized.Length - 2); // everything except EOI
        ms.Write([0xFF, 0xE1, 0x00, 0x10]);                   // APP1
        ms.Write(Encoding.ASCII.GetBytes("Exif\0\0GPS-data"));
        ms.Write(JpegEoi);
        ms.Write(Encoding.ASCII.GetBytes("trailing"));

        var sanitized = FileSignature.Sanitize(ms.ToArray(), FileKind.Jpeg);

        Assert.Equal(JpegSanitized, sanitized);
    }

    [Fact]
    public void Sanitize_ProgressiveJpegKeepsInterScanStructureAndDropsMetadata()
    {
        var sanitized = FileSignature.Sanitize(ProgressiveJpegWithInterScanMetadata(), FileKind.Jpeg);

        Assert.Equal(ProgressiveJpegSanitized, sanitized);
        Assert.DoesNotContain("GPS", Encoding.ASCII.GetString(sanitized));
        Assert.DoesNotContain("trailing", Encoding.ASCII.GetString(sanitized));
    }

    private static readonly byte[] JpegEoi = [0xFF, 0xD9];

    private static byte[] ProgressiveJpegWithInterScanMetadata()
    {
        using var ms = new MemoryStream();
        ms.Write([0xFF, 0xD8]);                              // SOI
        ms.Write([0xFF, 0xE1, 0x00, 0x10]);                  // APP1 before scans
        ms.Write(Encoding.ASCII.GetBytes("Exif\0\0GPS-data"));
        ms.Write([0xFF, 0xDB, 0x00, 0x04, 0x00, 0x01]);      // DQT
        ms.Write([0xFF, 0xDA, 0x00, 0x04, 0x01, 0x02]);      // SOS scan 1
        ms.Write([0x12, 0xFF, 0x00, 0x34, 0xFF, 0xD0, 0x56]); // entropy: FF00 stuffing + RST0
        ms.Write([0xFF, 0xC4, 0x00, 0x04, 0x00, 0x02]);      // DHT between scans
        ms.Write([0xFF, 0xE1, 0x00, 0x10]);                  // APP1 between scans
        ms.Write(Encoding.ASCII.GetBytes("Exif\0\0GPS-data"));
        ms.Write([0xFF, 0xDA, 0x00, 0x04, 0x03, 0x04]);      // SOS scan 2
        ms.Write([0x78, 0x90]);                              // entropy 2
        ms.Write(JpegEoi);
        ms.Write(Encoding.ASCII.GetBytes("trailing"));
        return ms.ToArray();
    }

    private static readonly byte[] ProgressiveJpegSanitized =
    [
        0xFF, 0xD8,
        0xFF, 0xDB, 0x00, 0x04, 0x00, 0x01,
        0xFF, 0xDA, 0x00, 0x04, 0x01, 0x02,
        0x12, 0xFF, 0x00, 0x34, 0xFF, 0xD0, 0x56,
        0xFF, 0xC4, 0x00, 0x04, 0x00, 0x02,
        0xFF, 0xDA, 0x00, 0x04, 0x03, 0x04,
        0x78, 0x90,
        0xFF, 0xD9
    ];

    [Fact]
    public void Sanitize_PngDropsTextAndExifChunks()
    {
        var original = Png();
        // Inject text and EXIF chunks right before IEND.
        var iend = original.Length - 12;
        var metadata = Chunk("tEXt", Encoding.ASCII.GetBytes("Author\0secret"))
            .Concat(Chunk("eXIf", Encoding.ASCII.GetBytes("GPS 1,2")))
            .ToArray();
        var withMetadata = original[..iend].Concat(metadata).Concat(original[iend..]).ToArray();

        var sanitized = FileSignature.Sanitize(withMetadata, FileKind.Png);

        Assert.Equal(original, sanitized);
    }

    [Fact]
    public void Sanitize_WebpDropsExifAndClearsFlags()
    {
        var sanitized = FileSignature.Sanitize(WebpWithMetadata(), FileKind.Webp);

        Assert.Equal("RIFF", Encoding.ASCII.GetString(sanitized, 0, 4));
        Assert.Equal("WEBP", Encoding.ASCII.GetString(sanitized, 8, 4));
        Assert.Equal(sanitized.Length - 8, BinaryPrimitives.ReadInt32LittleEndian(sanitized.AsSpan(4, 4)));
        Assert.Equal("VP8X", Encoding.ASCII.GetString(sanitized, 12, 4));
        Assert.Equal(0x00, sanitized[12 + 8]); // EXIF/XMP flags cleared
        Assert.Equal("VP8 ", Encoding.ASCII.GetString(sanitized, 30, 4));
        Assert.Equal(30 + 12, sanitized.Length);
    }

    private static byte[] Webp(string fourcc, byte[] payload)
    {
        using var ms = new MemoryStream();
        ms.Write(Encoding.ASCII.GetBytes("RIFF"));
        ms.Write([0, 0, 0, 0]); // patched below
        ms.Write(Encoding.ASCII.GetBytes("WEBP"));
        ms.Write(Encoding.ASCII.GetBytes(fourcc));
        ms.Write([(byte)payload.Length, 0, 0, 0]);
        ms.Write(payload);
        var bytes = ms.ToArray();
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(4, 4), bytes.Length - 8);
        return bytes;
    }

    [Fact]
    public void Sanitize_WebpDropsBytesAfterDeclaredRiffSize()
    {
        var baseWebp = Webp("VP8L", [1, 2, 3, 4]);
        // A 16-byte "JUNK" chunk appended after the declared RIFF boundary.
        var withTrailing = baseWebp
            .Concat(Encoding.ASCII.GetBytes("JUNK"))
            .Concat(new byte[] { 12, 0, 0, 0 })
            .Concat(Encoding.ASCII.GetBytes("trailing"))
            .ToArray();
        Assert.Equal(baseWebp.Length + 16, withTrailing.Length);

        var sanitized = FileSignature.Sanitize(withTrailing, FileKind.Webp);

        Assert.Equal(baseWebp, sanitized);
        Assert.Equal(baseWebp.Length - 8, BinaryPrimitives.ReadInt32LittleEndian(sanitized.AsSpan(4, 4)));
    }

    [Theory]
    [InlineData(0x7FFFFFFFu)]
    [InlineData(0xFFFFFFFFu)]
    [InlineData(0x80000000u)]
    public void Sanitize_WebpRejectsOutOfRangeChunkLength(uint chunkLength)
    {
        var data = Webp("VP8 ", [1, 2, 3, 4]);
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(16, 4), chunkLength);

        Assert.Throws<ValidationException>(() => FileSignature.Sanitize(data, FileKind.Webp));
    }

    [Fact]
    public void Sanitize_WebpRejectsTruncatedContainer()
    {
        var truncated = Webp("VP8L", [1, 2, 3, 4]);
        BinaryPrimitives.WriteInt32LittleEndian(truncated.AsSpan(4, 4), 1000);
        Assert.Throws<ValidationException>(() => FileSignature.Sanitize(truncated, FileKind.Webp));

        var cut = Webp("VP8L", [1, 2, 3, 4])[..^1];
        Assert.Throws<ValidationException>(() => FileSignature.Sanitize(cut, FileKind.Webp));
    }

    // ------------------------------------------------------------------ helpers

    [Fact]
    public void SafeDisplayName_TruncationNeverSplitsSurrogatePair()
    {
        // Code unit 199 is a high surrogate: cutting at 200 would produce invalid UTF-16.
        var splitCandidate = new string('a', 199) + "😀" + new string('b', 10) + ".png";
        var safe = FileSignature.SafeDisplayName(splitCandidate);

        Assert.Equal(199, safe.Length);
        Assert.Equal(new string('a', 199), safe);
        Assert.False(char.IsHighSurrogate(safe[^1]));
        Assert.Equal(safe, Encoding.UTF8.GetString(Encoding.UTF8.GetBytes(safe)));

        // Pair fully inside the first 200 code units is kept intact.
        var inBounds = new string('a', 198) + "😀" + new string('b', 10) + ".png";
        var cut = FileSignature.SafeDisplayName(inBounds);
        Assert.Equal(200, cut.Length);
        Assert.EndsWith("😀", cut);
    }

    [Fact]
    public void SafeDisplayName_RemovesPathsAndControlChars()
    {
        Assert.Equal("rg.pdf", FileSignature.SafeDisplayName("../../../etc/rg.pdf"));
        Assert.Equal("foto.jpg", FileSignature.SafeDisplayName("C:\\temp\\foto.jpg"));
        Assert.Equal("ab.png", FileSignature.SafeDisplayName("ab\n.png"));
        Assert.Equal("arquivo", FileSignature.SafeDisplayName("   "));
        Assert.Equal(200, FileSignature.SafeDisplayName(new string('x', 500)).Length);
    }

    [Theory]
    [InlineData(".pdf", "application/pdf")]
    [InlineData(".JPG", "image/jpeg")]
    [InlineData(".jpeg", "image/jpeg")]
    [InlineData(".png", "image/png")]
    [InlineData(".webp", "image/webp")]
    [InlineData(".bin", "application/octet-stream")]
    public void ContentTypeForKey_MapsStoredExtensions(string extension, string expected)
    {
        Assert.Equal(expected, FileSignature.ContentTypeForKey("documentos/1/abc" + extension));
    }

    private static byte[] Chunk(string type, byte[] data)
    {
        var chunk = new byte[12 + data.Length];
        BinaryPrimitives.WriteInt32BigEndian(chunk.AsSpan(0, 4), data.Length);
        Encoding.ASCII.GetBytes(type).CopyTo(chunk, 4);
        data.CopyTo(chunk, 8);
        return chunk; // CRC left zero: short-circuit check, not a decoder
    }
}
