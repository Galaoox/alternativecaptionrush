using System.Collections.Concurrent;
using System.IO;
using Serilog;
using Whisper.net;
using Whisper.net.Ggml;

namespace Captions.Speech.Transcription;

public sealed class WhisperModelProvisioner
{
    private readonly string _modelsDirectory;
    private readonly IWhisperModelDownloader _downloader;
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _locks = new();

    public WhisperModelProvisioner()
        : this(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AlternativeCaptionRush",
            "models"))
    {
    }

    public WhisperModelProvisioner(string modelsDirectory)
        : this(modelsDirectory, new WhisperGgmlModelDownloader())
    {
    }

    public WhisperModelProvisioner(string modelsDirectory, IWhisperModelDownloader downloader)
    {
        _modelsDirectory = modelsDirectory;
        _downloader = downloader;
    }

    public async Task EnsureAvailableAsync(string modelKey, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(modelKey);

        if (modelKey.Contains(Path.DirectorySeparatorChar) || modelKey.Contains(Path.AltDirectorySeparatorChar))
        {
            Log.Debug("Model key {ModelKey} looks like a custom path; skipping provisioning", modelKey);
            return;
        }

        var model = WhisperModelCatalog.GetRequired(modelKey);

        var finalPath = Path.Combine(_modelsDirectory, model.ExpectedLocalFileName);

        if (File.Exists(finalPath))
        {
            Log.Information("Model {ModelKey} already exists at {Path}; skipping download", modelKey, finalPath);
            return;
        }

        var semaphore = _locks.GetOrAdd(modelKey, _ => new SemaphoreSlim(1, 1));
        await semaphore.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            if (File.Exists(finalPath))
            {
                Log.Information("Model {ModelKey} was acquired by another download; skipping download", modelKey);
                return;
            }

            Log.Information("Downloading model {ModelKey} to {Path}", modelKey, finalPath);

            string? tempPath = null;

            try
            {
                Directory.CreateDirectory(_modelsDirectory);

                using var stream = await _downloader.DownloadAsync(
                        model.GgmlType,
                        model.Quantization,
                        cancellationToken)
                    .ConfigureAwait(false);

                tempPath = $"{finalPath}.{Guid.NewGuid():N}.tmp";

                await using (var fileStream = new FileStream(
                    tempPath,
                    FileMode.Create,
                    FileAccess.Write,
                    FileShare.None,
                    bufferSize: 81920,
                    useAsync: true))
                {
                    await stream.CopyToAsync(fileStream, cancellationToken).ConfigureAwait(false);
                    await fileStream.FlushAsync(cancellationToken).ConfigureAwait(false);
                }

                if (File.Exists(finalPath))
                {
                    Log.Information("Model {ModelKey} final file appeared during download; treating as success", modelKey);
                    return;
                }

                try
                {
                    File.Move(tempPath, finalPath);
                    Log.Information("Model {ModelKey} promoted from temp to {Path}", modelKey, finalPath);
                }
                catch (IOException)
                {
                    if (File.Exists(finalPath))
                    {
                        Log.Information("Model {ModelKey} final file appeared during promotion; treating as success", modelKey);
                        return;
                    }

                    throw;
                }
            }
            catch (OperationCanceledException)
            {
                Log.Warning("Model {ModelKey} download was cancelled", modelKey);
                throw;
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Failed to provision model {ModelKey} to {Path}", modelKey, finalPath);
                throw new InvalidOperationException(
                    $"Failed to download model '{modelKey}'. Retry the download or place {model.ExpectedLocalFileName} in the models folder.",
                    ex);
            }
            finally
            {
                if (tempPath is not null)
                {
                    SafeDelete(tempPath);
                }
            }
        }
        finally
        {
            semaphore.Release();
        }
    }

    private static void SafeDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to delete temp file {TempPath}", path);
        }
    }
}

public interface IWhisperModelDownloader
{
    Task<Stream> DownloadAsync(
        GgmlType modelType,
        QuantizationType quantization,
        CancellationToken cancellationToken = default);
}

public sealed class WhisperGgmlModelDownloader : IWhisperModelDownloader
{
    public Task<Stream> DownloadAsync(
        GgmlType modelType,
        QuantizationType quantization,
        CancellationToken cancellationToken = default) =>
        WhisperGgmlDownloader.Default.GetGgmlModelAsync(
            modelType,
            quantization,
            cancellationToken);
}
