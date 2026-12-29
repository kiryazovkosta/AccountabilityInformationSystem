namespace AccountabilityInformationSystem.Api.Shared.Services.FileStoraging;

/// <summary>
/// AIS-018: the file type comes from the first bytes of the upload, never from the name or the Content-Type the
/// client sends.
/// </summary>
public static class FileSignature
{
    public const string Jpeg = "image/jpeg";
    public const string Png = "image/png";
    public const string Pdf = "application/pdf";

    private static readonly byte[] JpegMagic = [0xFF, 0xD8, 0xFF];
    private static readonly byte[] PngMagic = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly byte[] PdfMagic = "%PDF-"u8.ToArray();

    private const int HeaderLength = 8;

    /// <summary>The content type the bytes really have, or null when they are none of JPEG, PNG or PDF.</summary>
    public static string? Detect(ReadOnlySpan<byte> header)
    {
        if (header.StartsWith(PngMagic))
        {
            return Png;
        }

        if (header.StartsWith(JpegMagic))
        {
            return Jpeg;
        }

        return header.StartsWith(PdfMagic) ? Pdf : null;
    }

    public static string? Detect(IFormFile file)
    {
        ArgumentNullException.ThrowIfNull(file);

        Span<byte> header = stackalloc byte[HeaderLength];
        using Stream stream = file.OpenReadStream();
        int read = stream.ReadAtLeast(header, HeaderLength, throwOnEndOfStream: false);
        return Detect(header[..read]);
    }

    /// <summary>The extension the stored blob gets, so it always matches the real type.</summary>
    public static string ExtensionFor(string contentType) => contentType switch
    {
        Jpeg => ".jpg",
        Png => ".png",
        Pdf => ".pdf",
        _ => string.Empty
    };
}
