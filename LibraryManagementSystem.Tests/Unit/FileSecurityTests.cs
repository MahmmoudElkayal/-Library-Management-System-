using System.ComponentModel.DataAnnotations;
using System.Text;
using LibraryManagementSystem.Attributes;
using LibraryManagementSystem.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace LibraryManagementSystem.Tests.Unit;

public class FileSecurityTests : IDisposable
{
    private readonly string _tempRoot;

    public FileSecurityTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"lms_file_tests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempRoot);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    private static IFormFile CreateFormFile(string fileName, byte[] content)
    {
        var stream = new MemoryStream(content);
        return new FormFile(stream, 0, content.Length, "file", fileName);
    }

    [Fact]
    public void AllowedFileExtensions_AcceptsValidJpegPngGif()
    {
        var attr = new AllowedFileExtensionsAttribute();
        var ctx = new ValidationContext(new object());

        var jpeg = CreateFormFile("cover.jpg", new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10 });
        var png = CreateFormFile("cover.png", new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00 });
        var gif = CreateFormFile("cover.gif", Encoding.ASCII.GetBytes("GIF89a\x01\x00\x01\x00"));

        Assert.Equal(ValidationResult.Success, attr.GetValidationResult(jpeg, ctx));
        Assert.Equal(ValidationResult.Success, attr.GetValidationResult(png, ctx));
        Assert.Equal(ValidationResult.Success, attr.GetValidationResult(gif, ctx));
    }

    [Fact]
    public void AllowedFileExtensions_RejectsSpoofedJpgWithPlainText()
    {
        var attr = new AllowedFileExtensionsAttribute();
        var ctx = new ValidationContext(new object());
        var spoofed = CreateFormFile("evil.jpg", Encoding.UTF8.GetBytes("This is not an image"));

        var result = attr.GetValidationResult(spoofed, ctx);

        Assert.NotEqual(ValidationResult.Success, result);
    }

    [Fact]
    public void AllowedFileExtensions_RejectsZeroByteFile()
    {
        var attr = new AllowedFileExtensionsAttribute();
        var ctx = new ValidationContext(new object());
        var empty = CreateFormFile("empty.png", Array.Empty<byte>());

        var result = attr.GetValidationResult(empty, ctx);

        Assert.NotEqual(ValidationResult.Success, result);
    }

    [Fact]
    public void AllowedFileExtensions_RejectsOversizedFile()
    {
        var attr = new AllowedFileExtensionsAttribute();
        var ctx = new ValidationContext(new object());
        var oversizedBytes = new byte[(2 * 1024 * 1024) + 1];
        oversizedBytes[0] = 0x89;
        oversizedBytes[1] = 0x50;
        oversizedBytes[2] = 0x4E;
        oversizedBytes[3] = 0x47;
        oversizedBytes[4] = 0x0D;
        oversizedBytes[5] = 0x0A;
        oversizedBytes[6] = 0x1A;
        oversizedBytes[7] = 0x0A;

        var oversized = CreateFormFile("big.png", oversizedBytes);

        var result = attr.GetValidationResult(oversized, ctx);

        Assert.NotEqual(ValidationResult.Success, result);
    }

    [Theory]
    [InlineData("malware.exe")]
    [InlineData("xss.svg")]
    public void AllowedFileExtensions_RejectsDisallowedExtensions(string fileName)
    {
        var attr = new AllowedFileExtensionsAttribute();
        var ctx = new ValidationContext(new object());
        var file = CreateFormFile(fileName, new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 });

        var result = attr.GetValidationResult(file, ctx);

        Assert.NotEqual(ValidationResult.Success, result);
    }

    [Fact]
    public async Task LocalFileStorageService_SavesValidPngUnderImagesBooks()
    {
        var env = new Mock<IWebHostEnvironment>();
        env.SetupGet(e => e.WebRootPath).Returns(_tempRoot);
        var sut = new LocalFileStorageService(env.Object, NullLogger<LocalFileStorageService>.Instance);

        var pngBytes = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x01, 0x02 };
        var file = CreateFormFile("cover.png", pngBytes);

        var savedName = await sut.SaveImageAsync(file, "books");
        var expectedPath = Path.Combine(_tempRoot, "images", "books", savedName);

        Assert.EndsWith(".png", savedName);
        Assert.True(File.Exists(expectedPath));
        Assert.Equal(pngBytes, await File.ReadAllBytesAsync(expectedPath));
    }

    [Theory]
    [InlineData("..")]
    [InlineData(".")]
    [InlineData("../evil")]
    [InlineData("a/b")]
    public async Task LocalFileStorageService_RejectsPathTraversalSubfolders(string subfolder)
    {
        var env = new Mock<IWebHostEnvironment>();
        env.SetupGet(e => e.WebRootPath).Returns(_tempRoot);
        var sut = new LocalFileStorageService(env.Object, NullLogger<LocalFileStorageService>.Instance);

        var pngBytes = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
        var file = CreateFormFile("cover.png", pngBytes);

        await Assert.ThrowsAsync<InvalidOperationException>(() => sut.SaveImageAsync(file, subfolder));
    }

    [Theory]
    [InlineData("../outside.txt")]
    [InlineData("..")]
    public void LocalFileStorageService_DeleteImage_RefusesTraversalFilenamesWithoutDeletingOutsideFiles(string fileName)
    {
        var imagesRoot = Path.Combine(_tempRoot, "images");
        var booksDir = Path.Combine(imagesRoot, "books");
        Directory.CreateDirectory(booksDir);

        var outsideFile = Path.Combine(imagesRoot, "outside.txt");
        File.WriteAllText(outsideFile, "keep me");

        var env = new Mock<IWebHostEnvironment>();
        env.SetupGet(e => e.WebRootPath).Returns(_tempRoot);
        var sut = new LocalFileStorageService(env.Object, NullLogger<LocalFileStorageService>.Instance);

        sut.DeleteImage(fileName, "books");

        Assert.True(File.Exists(outsideFile));
    }
}
