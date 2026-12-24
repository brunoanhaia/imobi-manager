using ImobiManager.Api.Common;
using ImobiManager.Api.Storage;
using Microsoft.Extensions.Options;

namespace ImobiManager.Api.Tests.Unit;

public class LocalDiskStorageTests : IDisposable
{
    private readonly string _baseDir;
    private readonly string _root;
    private readonly LocalDiskStorage _storage;

    public LocalDiskStorageTests()
    {
        _baseDir = Path.Combine(Path.GetTempPath(), $"imobi-storage-{Guid.NewGuid():N}");
        _root = Path.Combine(_baseDir, "storage");
        Directory.CreateDirectory(_root);
        _storage = new LocalDiskStorage(Options.Create(new StorageOptions { LocalRoot = _root }));
    }

    public void Dispose()
    {
        if (Directory.Exists(_baseDir)) Directory.Delete(_baseDir, recursive: true);
        GC.SuppressFinalize(this);
    }

    [Theory]
    [InlineData("../secret.txt")]
    [InlineData("a/../../secret.txt")]
    [InlineData("/etc/passwd")]
    [InlineData("a\\b.txt")]
    [InlineData("a\0b.txt")]
    [InlineData(" ")]
    public async Task RejectsInvalidKeys(string key)
    {
        var ex = await Assert.ThrowsAsync<AppException>(() => _storage.OpenReadAsync(key));
        Assert.Equal(400, ex.StatusCode);

        await Assert.ThrowsAsync<AppException>(() => _storage.DeleteAsync(key));
    }

    [Fact]
    public async Task RejectsSiblingDirectoryWithSharedPrefix()
    {
        // Sibling directory "storage-backup" shares the root prefix without the separator.
        var siblingFile = Path.Combine(_baseDir, "storage-backup", "arquivo.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(siblingFile)!);
        await File.WriteAllTextAsync(siblingFile, "secret");

        await Assert.ThrowsAsync<AppException>(() => _storage.OpenReadAsync(siblingFile));
        await Assert.ThrowsAsync<AppException>(() => _storage.DeleteAsync(siblingFile));
        Assert.True(File.Exists(siblingFile));
    }

    [Fact]
    public async Task SaveAndRead_ValidKey_WorksInsideRoot()
    {
        var key = await _storage.SaveAsync("fotos", "foto.JPG", new MemoryStream([1, 2, 3]), "image/jpeg");

        Assert.StartsWith("fotos/", key);
        Assert.EndsWith(".jpg", key);
        Assert.True(File.Exists(Path.Combine(_root, key)));

        var (stream, contentType) = await _storage.OpenReadAsync(key);
        await using (stream)
        {
            Assert.Equal("image/jpeg", contentType);
            using var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer);
            Assert.Equal([1, 2, 3], buffer.ToArray());
        }

        await _storage.DeleteAsync(key);
        Assert.False(File.Exists(Path.Combine(_root, key)));
    }
}
