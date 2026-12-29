using AccountabilityInformationSystem.Api.Shared.Services.FileStoraging;

namespace AccountabilityInformationSystem.UnitTests.Services;

public sealed class FileSignatureTests
{
    [Theory]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10 }, FileSignature.Jpeg)]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xE1 }, FileSignature.Jpeg)]
    [InlineData(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00 }, FileSignature.Png)]
    [InlineData(new byte[] { 0x25, 0x50, 0x44, 0x46, 0x2D, 0x31, 0x2E, 0x37 }, FileSignature.Pdf)]
    public void Detect_RecognisesRealFiles(byte[] header, string expected)
    {
        Assert.Equal(expected, FileSignature.Detect(header));
    }

    [Theory]
    [InlineData(new byte[] { })]
    [InlineData(new byte[] { 0xFF, 0xD8 })]
    [InlineData(new byte[] { 0x89, 0x50, 0x4E, 0x47 })]
    [InlineData(new byte[] { 0x3C, 0x68, 0x74, 0x6D, 0x6C, 0x3E })] // <html>
    [InlineData(new byte[] { 0x3C, 0x73, 0x76, 0x67 })] // <svg
    [InlineData(new byte[] { 0x4D, 0x5A, 0x90, 0x00 })] // MZ (exe)
    public void Detect_RejectsAnythingElse(byte[] header)
    {
        Assert.Null(FileSignature.Detect(header));
    }

    [Theory]
    [InlineData(FileSignature.Jpeg, ".jpg")]
    [InlineData(FileSignature.Png, ".png")]
    [InlineData(FileSignature.Pdf, ".pdf")]
    [InlineData("text/html", "")]
    public void ExtensionFor_FollowsTheDetectedType(string contentType, string expected)
    {
        Assert.Equal(expected, FileSignature.ExtensionFor(contentType));
    }
}
