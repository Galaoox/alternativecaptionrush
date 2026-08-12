using System.IO;

namespace Captions.Speech.Transcription;

public sealed class WhisperModelPathResolver
{
    private readonly string _modelsDirectory;

    public WhisperModelPathResolver()
        : this(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AlternativeCaptionRush",
            "models"))
    {
    }

    public WhisperModelPathResolver(string modelsDirectory)
    {
        _modelsDirectory = modelsDirectory;
    }

    public string Resolve(string modelKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(modelKey);

        if (modelKey.Contains(Path.DirectorySeparatorChar) || modelKey.Contains(Path.AltDirectorySeparatorChar))
        {
            if (!File.Exists(modelKey))
            {
                throw new FileNotFoundException(
                    $"Model file not found: {modelKey}",
                    modelKey);
            }

            return modelKey;
        }

        var model = WhisperModelCatalog.GetRequired(modelKey);
        var path = Path.Combine(_modelsDirectory, model.ExpectedLocalFileName);
        if (File.Exists(path))
        {
            return path;
        }

        foreach (var fallbackPath in GetLegacyPaths(modelKey))
        {
            if (File.Exists(fallbackPath))
            {
                return fallbackPath;
            }
        }

        throw new FileNotFoundException(
            $"Whisper model '{modelKey}' is not available in {_modelsDirectory}. Retry the download or place {model.ExpectedLocalFileName} in the models folder.",
            path);
    }

    private IEnumerable<string> GetLegacyPaths(string modelKey)
    {
        yield return Path.Combine(_modelsDirectory, $"ggml-{modelKey}.bin");
        yield return Path.Combine(_modelsDirectory, $"{modelKey}.bin");
    }
}
