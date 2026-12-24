using System.Buffers.Binary;
using System.Text;

namespace ImobiManager.Api.Common;

public enum FileKind
{
    Pdf,
    Jpeg,
    Png,
    Webp
}

/// <summary>
/// Upload inspection (RNF-SEG-03): the real file signature decides the type, the stored
/// content type is derived from it — never from the client's <c>Content-Type</c> header or
/// file name. Images are re-containerized without metadata (EXIF/GPS/XMP/comments) and
/// anything appended after the image end marker is dropped.
/// </summary>
public static class FileSignature
{
    public static readonly FileKind[] DocumentKinds = [FileKind.Pdf, FileKind.Jpeg, FileKind.Png];
    public static readonly FileKind[] PhotoKinds = [FileKind.Jpeg, FileKind.Png, FileKind.Webp];

    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly byte[] JpegEoi = [0xFF, 0xD9];
    private static readonly string[] PngMetadataChunks = ["eXIf", "tEXt", "zTXt", "iTXt", "tIME"];
    private static readonly string[] WebpMetadataChunks = ["EXIF", "XMP "];

    public static string ContentType(FileKind kind) => kind switch
    {
        FileKind.Pdf => "application/pdf",
        FileKind.Jpeg => "image/jpeg",
        FileKind.Png => "image/png",
        FileKind.Webp => "image/webp",
        _ => "application/octet-stream"
    };

    public static string Extension(FileKind kind) => kind switch
    {
        FileKind.Pdf => ".pdf",
        FileKind.Jpeg => ".jpg",
        FileKind.Png => ".png",
        FileKind.Webp => ".webp",
        _ => string.Empty
    };

    /// <summary>Content type derived from the storage key extension (keys are generated from a validated kind).</summary>
    public static string ContentTypeForKey(string storageKey) =>
        Path.GetExtension(storageKey).ToLowerInvariant() switch
        {
            ".pdf" => "application/pdf",
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".webp" => "image/webp",
            _ => "application/octet-stream"
        };

    public static string ExtensionForContentType(string contentType) => contentType switch
    {
        "application/pdf" => ".pdf",
        "image/png" => ".png",
        "image/jpeg" => ".jpg",
        "image/webp" => ".webp",
        _ => string.Empty
    };

    /// <summary>Magic-byte detection; returns null when the header matches no accepted format.</summary>
    public static FileKind? Detect(ReadOnlySpan<byte> content)
    {
        if (content.StartsWith("%PDF-"u8)) return FileKind.Pdf;
        if (content.Length >= 3 && content[0] == 0xFF && content[1] == 0xD8 && content[2] == 0xFF) return FileKind.Jpeg;
        if (content.StartsWith(PngSignature)) return FileKind.Png;
        if (content.Length >= 12 && content[..4].SequenceEqual("RIFF"u8) && content[8..12].SequenceEqual("WEBP"u8))
            return FileKind.Webp;
        return null;
    }

    /// <summary>
    /// Validates an uploaded file by magic bytes and returns its sanitized bytes and detected kind.
    /// Throws <see cref="ValidationException"/> (HTTP 400) for empty, oversized or disallowed files.
    /// </summary>
    public static async Task<(byte[] Content, FileKind Kind)> ValidateAsync(
        IFormFile file, IReadOnlyCollection<FileKind> allowed, long maxBytes)
    {
        if (file.Length == 0) throw new ValidationException("Arquivo vazio.");
        if (file.Length > maxBytes)
            throw new ValidationException($"Arquivo maior que o limite de {maxBytes / (1024 * 1024)} MB.");

        using var buffer = new MemoryStream();
        await using (var stream = file.OpenReadStream())
        {
            await stream.CopyToAsync(buffer);
        }

        var raw = buffer.ToArray();
        var kind = Detect(raw);
        if (kind is null || !allowed.Contains(kind.Value))
            throw new ValidationException($"Formato inválido. Aceitos: {string.Join(", ", allowed.Select(Label))}.");

        return (kind == FileKind.Pdf ? raw : Sanitize(raw, kind.Value), kind.Value);
    }

    /// <summary>Display-only file name: no directory parts, no control characters, capped at the column size.</summary>
    public static string SafeDisplayName(string? fileName)
    {
        var name = Path.GetFileName((fileName ?? string.Empty).Replace('\\', '/')).Trim();
        name = new string(name.Where(c => !char.IsControl(c)).ToArray());
        if (name.Length == 0) return "arquivo";
        if (name.Length <= 200) return name;
        // Never split a surrogate pair: that produces invalid UTF-16 and a failed DB write.
        var cut = char.IsHighSurrogate(name[199]) ? 199 : 200;
        return name[..cut];
    }

    private static string Label(FileKind kind) => kind switch
    {
        FileKind.Pdf => "PDF",
        FileKind.Jpeg => "JPG",
        FileKind.Png => "PNG",
        FileKind.Webp => "WEBP",
        _ => kind.ToString()
    };

    private static ValidationException Invalid() => new("Imagem inválida ou corrompida.");

    /// <summary>Rebuilds the image container keeping only structural segments/chunks (metadata dropped).</summary>
    public static byte[] Sanitize(byte[] data, FileKind kind) => kind switch
    {
        FileKind.Jpeg => SanitizeJpeg(data),
        FileKind.Png => SanitizePng(data),
        FileKind.Webp => SanitizeWebp(data),
        _ => data
    };

    private static byte[] SanitizeJpeg(byte[] data)
    {
        using var output = new MemoryStream(data.Length);
        output.Write(data, 0, 2); // SOI
        var i = 2;
        while (i < data.Length)
        {
            if (data[i] != 0xFF) throw Invalid();
            while (i < data.Length && data[i] == 0xFF) i++; // fill bytes
            if (i >= data.Length) throw Invalid();
            var marker = data[i++];

            if (marker == 0xD9) // EOI
            {
                output.Write(JpegEoi);
                return output.ToArray();
            }
            if (marker == 0x01 || marker is >= 0xD0 and <= 0xD7) // TEM / RSTn: no length field
            {
                output.Write([0xFF, marker]);
                continue;
            }
            if (marker < 0xC0 || marker == 0xD8 || i + 2 > data.Length) throw Invalid();

            var length = (data[i] << 8) | data[i + 1];
            if (length < 2 || i + length > data.Length) throw Invalid();

            // APP1..APP15 carry EXIF/XMP/ICC blocks; COM is a free-text comment.
            var metadata = marker is >= 0xE1 and <= 0xEF || marker == 0xFE;
            if (!metadata)
            {
                output.WriteByte(0xFF);
                output.WriteByte(marker);
                output.Write(data, i, length);
            }
            i += length;

            if (marker == 0xDA) // SOS: entropy-coded data follows; keep parsing markers after each scan
            {
                var start = i;
                while (i < data.Length)
                {
                    if (data[i] != 0xFF) { i++; continue; }
                    if (i + 1 >= data.Length) throw Invalid();
                    var next = data[i + 1];
                    // FF 00 is a stuffed literal 0xFF and RST0..RST7 belong to the scan;
                    // anything else is the next marker (EOI, or DHT/SOS/APPn between scans).
                    if (next == 0x00 || next is >= 0xD0 and <= 0xD7) { i += 2; continue; }
                    break;
                }
                if (i >= data.Length) throw Invalid();
                output.Write(data, start, i - start);
            }
        }
        throw Invalid();
    }

    private static byte[] SanitizePng(byte[] data)
    {
        using var output = new MemoryStream(data.Length);
        output.Write(data, 0, PngSignature.Length);
        var i = PngSignature.Length;
        var first = true;
        while (i + 12 <= data.Length)
        {
            var length = BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(i, 4));
            var type = Encoding.ASCII.GetString(data, i + 4, 4);
            if (length < 0 || i + 12L + length > data.Length || !type.All(char.IsAsciiLetter)) throw Invalid();
            if (first && type != "IHDR") throw Invalid();
            first = false;

            if (!PngMetadataChunks.Contains(type)) output.Write(data, i, 12 + length);
            i += 12 + length;
            if (type == "IEND") return output.ToArray();
        }
        throw Invalid();
    }

    private static byte[] SanitizeWebp(byte[] data)
    {
        if (data.Length < 12) throw Invalid();
        var riffSize = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(4, 4));
        // Parse only the declared RIFF payload: trailing bytes after it are dropped.
        if (riffSize < 4 || riffSize > (uint)(data.Length - 8)) throw Invalid();
        var end = 8L + riffSize;

        using var output = new MemoryStream(data.Length);
        output.Write(data, 0, 12); // RIFF header; size patched before returning
        var i = 12L;
        var first = true;
        while (i < end)
        {
            if (i + 8 > end) throw Invalid();
            var at = (int)i;
            var fourcc = Encoding.ASCII.GetString(data, at, 4);
            var length = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(at + 4, 4));
            if (first && fourcc is not ("VP8 " or "VP8L" or "VP8X")) throw Invalid();
            first = false;

            var padded = (long)length + (length & 1);
            if (i + 8 + padded > end) throw Invalid();

            if (!WebpMetadataChunks.Contains(fourcc))
            {
                if (fourcc == "VP8X" && length >= 1)
                {
                    // Clear the EXIF (0x08) and XMP (0x04) flags: those chunks are not written.
                    output.Write(data, at, 8);
                    output.WriteByte((byte)(data[at + 8] & ~0x0C));
                    output.Write(data, at + 9, (int)length - 1);
                }
                else
                {
                    output.Write(data, at, 8 + (int)length);
                }
                if (padded != length) output.WriteByte(0);
            }
            i += 8 + padded;
        }
        if (first) throw Invalid();

        var bytes = output.ToArray();
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(4, 4), bytes.Length - 8);
        return bytes;
    }
}
