using Captions.Speech.Transcription;
using Captions.Tests.TestDoubles;
using Whisper.net.Ggml;
using Xunit;

namespace Captions.Tests.Speech;

public sealed class WhisperModelProvisionerTests
{
    [Fact]
    public void SupportedModels_ExposeMvpCatalogWithDownloaderIdentity()
    {
        var models = WhisperModelCatalog.Supported;

        Assert.Collection(
            models,
            model => AssertModel(model, "tiny.en", GgmlType.TinyEn, QuantizationType.NoQuantization, "ggml-tiny.en.bin"),
            model => AssertModel(model, "base.en", GgmlType.BaseEn, QuantizationType.NoQuantization, "ggml-base.en.bin"),
            model => AssertModel(model, "small.en", GgmlType.SmallEn, QuantizationType.NoQuantization, "ggml-small.en.bin"),
            model => AssertModel(model, "small.en-q5_1", GgmlType.SmallEn, QuantizationType.Q5_1, "ggml-small.en-q5_1.bin"),
            model => AssertModel(model, "large-v3-turbo-q5_0", GgmlType.LargeV3Turbo, QuantizationType.Q5_0, "ggml-large-v3-turbo-q5_0.bin"));
    }

    [Fact]
    public async Task EnsureAvailableAsync_WhenModelIsUnsupported_RejectsBeforeDownload()
    {
        using var directory = TemporaryDirectory.Create();
        var downloader = new FakeWhisperModelDownloader(_ => Task.FromResult<Stream>(new MemoryStream([1, 2, 3])));
        var provisioner = new WhisperModelProvisioner(directory.Path, downloader);

        var exception = await Assert.ThrowsAsync<ArgumentException>(() =>
            provisioner.EnsureAvailableAsync("medium.en"));

        Assert.Contains("Unsupported Whisper model 'medium.en'", exception.Message);
        Assert.Equal(0, downloader.DownloadCount);
    }

    [Fact]
    public async Task EnsureAvailableAsync_WhenModelExists_ReusesFileWithoutDownloading()
    {
        using var directory = TemporaryDirectory.Create();
        var modelPath = Path.Combine(directory.Path, "ggml-base.en.bin");
        Directory.CreateDirectory(directory.Path);
        await File.WriteAllBytesAsync(modelPath, [1, 2, 3]);
        var downloader = new FakeWhisperModelDownloader(_ =>
            throw new InvalidOperationException("download should not run"));
        var provisioner = new WhisperModelProvisioner(directory.Path, downloader);

        await provisioner.EnsureAvailableAsync("base.en");

        Assert.Equal(0, downloader.DownloadCount);
        Assert.True(File.Exists(modelPath));
    }

    [Theory]
    [InlineData("small.en", GgmlType.SmallEn, QuantizationType.NoQuantization, "ggml-small.en.bin")]
    [InlineData("small.en-q5_1", GgmlType.SmallEn, QuantizationType.Q5_1, "ggml-small.en-q5_1.bin")]
    [InlineData("large-v3-turbo-q5_0", GgmlType.LargeV3Turbo, QuantizationType.Q5_0, "ggml-large-v3-turbo-q5_0.bin")]
    public async Task EnsureAvailableAsync_WhenModelIsMissing_DownloadsWithCatalogIdentity(
        string modelKey,
        GgmlType expectedType,
        QuantizationType expectedQuantization,
        string expectedFileName)
    {
        using var directory = TemporaryDirectory.Create();
        var downloader = new FakeWhisperModelDownloader(_ => Task.FromResult<Stream>(new MemoryStream([1, 2, 3])));
        var provisioner = new WhisperModelProvisioner(directory.Path, downloader);

        await provisioner.EnsureAvailableAsync(modelKey);

        Assert.Equal(1, downloader.DownloadCount);
        Assert.Equal(expectedType, downloader.RequestedModelType);
        Assert.Equal(expectedQuantization, downloader.RequestedQuantization);
        Assert.True(File.Exists(Path.Combine(directory.Path, expectedFileName)));
    }

    [Fact]
    public async Task EnsureAvailableAsync_WhenDownloadFails_DoesNotPromoteModelFile()
    {
        using var directory = TemporaryDirectory.Create();
        var modelPath = Path.Combine(directory.Path, "ggml-base.en.bin");
        var downloader = new FakeWhisperModelDownloader(_ =>
            throw new InvalidOperationException("network unavailable"));
        var provisioner = new WhisperModelProvisioner(directory.Path, downloader);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            provisioner.EnsureAvailableAsync("base.en"));

        Assert.Contains("base.en", exception.Message);
        Assert.Contains("Retry the download", exception.Message);
        Assert.Equal("network unavailable", exception.InnerException?.Message);
        Assert.Equal(1, downloader.DownloadCount);
        Assert.False(File.Exists(modelPath));
    }

    [Fact]
    public async Task EnsureAvailableAsync_WhenCancelledDuringDownload_DoesNotPromotePartialFile()
    {
        using var directory = TemporaryDirectory.Create();
        var modelPath = Path.Combine(directory.Path, "ggml-base.en.bin");
        var downloadStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var downloader = new FakeWhisperModelDownloader(async cancellationToken =>
        {
            downloadStarted.SetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return new MemoryStream([1, 2, 3]);
        });
        var provisioner = new WhisperModelProvisioner(directory.Path, downloader);
        using var cancellation = new CancellationTokenSource();

        var provisioning = provisioner.EnsureAvailableAsync("base.en", cancellation.Token);
        await downloadStarted.Task;
        await cancellation.CancelAsync();

        await Assert.ThrowsAsync<TaskCanceledException>(() => provisioning);
        Assert.Equal(1, downloader.DownloadCount);
        Assert.False(File.Exists(modelPath));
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

    private static void AssertModel(
        WhisperModelOption model,
        string expectedKey,
        GgmlType expectedType,
        QuantizationType expectedQuantization,
        string expectedFileName)
    {
        Assert.Equal(expectedKey, model.Key);
        Assert.Equal(expectedType, model.GgmlType);
        Assert.Equal(expectedQuantization, model.Quantization);
        Assert.Equal(expectedFileName, model.ExpectedLocalFileName);
        Assert.Contains(expectedKey, model.DisplayName);
        Assert.False(string.IsNullOrWhiteSpace(model.Tradeoff));
    }
}
