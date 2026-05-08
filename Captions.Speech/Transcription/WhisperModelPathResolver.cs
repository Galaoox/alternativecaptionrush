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

        var path = Path.Combine(_modelsDirectory, $"ggml-{modelKey}.bin");
        if (File.Exists(path))
        {
            return path;
        }

        path = Path.Combine(_modelsDirectory, $"{modelKey}.bin");
        if (File.Exists(path))
        {
            return path;
        }

        throw new FileNotFoundException(
            $"Model '{modelKey}' not found in {_modelsDirectory}. " +
            "Please download the model or place it in the models folder.",
            path);
    }
}
