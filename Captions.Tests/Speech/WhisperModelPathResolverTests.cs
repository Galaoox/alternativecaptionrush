using Captions.Speech.Transcription;
using Xunit;

namespace Captions.Tests.Speech;

public sealed class WhisperModelPathResolverTests
{
    [Fact]
    public async Task Resolve_WhenExpectedCatalogFileExists_ReturnsExpectedPath()
    {
        using var directory = TemporaryDirectory.Create();
        var expectedPath = Path.Combine(directory.Path, "ggml-small.en-q5_1.bin");
        Directory.CreateDirectory(directory.Path);
        await File.WriteAllBytesAsync(expectedPath, [1, 2, 3]);
        var resolver = new WhisperModelPathResolver(directory.Path);

        var resolvedPath = resolver.Resolve("small.en-q5_1");

        Assert.Equal(expectedPath, resolvedPath);
    }

    [Fact]
    public async Task Resolve_WhenExpectedAndLegacyFilesExist_PrioritizesExpectedCatalogFile()
    {
        using var directory = TemporaryDirectory.Create();
        var expectedPath = Path.Combine(directory.Path, "ggml-small.en-q5_1.bin");
        var legacyPath = Path.Combine(directory.Path, "small.en-q5_1.bin");
        Directory.CreateDirectory(directory.Path);
        await File.WriteAllBytesAsync(expectedPath, [1, 2, 3]);
        await File.WriteAllBytesAsync(legacyPath, [4, 5, 6]);
        var resolver = new WhisperModelPathResolver(directory.Path);

        var resolvedPath = resolver.Resolve("small.en-q5_1");

        Assert.Equal(expectedPath, resolvedPath);
    }

    [Fact]
    public async Task Resolve_WhenOnlyLegacyFileExists_ReturnsLegacyPath()
    {
        using var directory = TemporaryDirectory.Create();
        var legacyPath = Path.Combine(directory.Path, "base.en.bin");
        Directory.CreateDirectory(directory.Path);
        await File.WriteAllBytesAsync(legacyPath, [1, 2, 3]);
        var resolver = new WhisperModelPathResolver(directory.Path);

        var resolvedPath = resolver.Resolve("base.en");

        Assert.Equal(legacyPath, resolvedPath);
    }

    [Fact]
    public void Resolve_WhenModelIsUnsupported_RejectsKey()
    {
        using var directory = TemporaryDirectory.Create();
        var resolver = new WhisperModelPathResolver(directory.Path);

        var exception = Assert.Throws<ArgumentException>(() => resolver.Resolve("medium.en"));

        Assert.Contains("Unsupported Whisper model 'medium.en'", exception.Message);
    }

    [Fact]
    public void Resolve_WhenModelFileIsMissing_ThrowsWithModelAvailabilityError()
    {
        using var directory = TemporaryDirectory.Create();
        var resolver = new WhisperModelPathResolver(directory.Path);

        var exception = Assert.Throws<FileNotFoundException>(() => resolver.Resolve("base.en"));

        Assert.Contains("base.en", exception.Message);
        Assert.Contains("Retry the download", exception.Message);
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        private TemporaryDirectory(string path)
        {
            Path = path;
        }

        public string Path { get; }

        public static TemporaryDirectory Create() =>
            new(System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid().ToString("N")));

        public void Dispose()
        {
            if (Directory.Exists(Path))
            {
                Directory.Delete(Path, recursive: true);
            }
        }
    }
}
