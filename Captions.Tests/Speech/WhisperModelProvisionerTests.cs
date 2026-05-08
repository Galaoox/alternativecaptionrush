using Captions.Speech.Transcription;
using Captions.Tests.TestDoubles;
using Xunit;

namespace Captions.Tests.Speech;

public sealed class WhisperModelProvisionerTests
{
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

        Assert.Equal("network unavailable", exception.Message);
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
}
