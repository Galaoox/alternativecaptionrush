using Captions.Speech.Transcription;
using Whisper.net.Ggml;

namespace Captions.Tests.TestDoubles;

internal sealed class FakeWhisperModelDownloader : IWhisperModelDownloader
{
    private readonly Func<CancellationToken, Task<Stream>> _download;

    public FakeWhisperModelDownloader(Func<CancellationToken, Task<Stream>> download)
    {
        _download = download;
    }

    public int DownloadCount { get; private set; }

    public GgmlType? RequestedModelType { get; private set; }

    public QuantizationType? RequestedQuantization { get; private set; }

    public async Task<Stream> DownloadAsync(
        GgmlType modelType,
        QuantizationType quantization,
        CancellationToken cancellationToken = default)
    {
        DownloadCount++;
        RequestedModelType = modelType;
        RequestedQuantization = quantization;
        return await _download(cancellationToken);
    }
}
