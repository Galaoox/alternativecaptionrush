using Whisper.net.Ggml;

namespace Captions.Speech.Transcription;

public sealed record WhisperModelOption(
    string Key,
    string DisplayName,
    string Tradeoff,
    GgmlType GgmlType,
    QuantizationType Quantization,
    string ExpectedLocalFileName);

public static class WhisperModelCatalog
{
    public static IReadOnlyList<WhisperModelOption> Supported { get; } =
    [
        new(
            "tiny.en",
            "tiny.en — fastest, lowest accuracy",
            "Fastest, lowest accuracy",
            GgmlType.TinyEn,
            QuantizationType.NoQuantization,
            "ggml-tiny.en.bin"),
        new(
            "base.en",
            "base.en — fast, better accuracy",
            "Fast, better accuracy",
            GgmlType.BaseEn,
            QuantizationType.NoQuantization,
            "ggml-base.en.bin"),
        new(
            "small.en",
            "small.en — balanced quality/cost",
            "Balanced quality/cost",
            GgmlType.SmallEn,
            QuantizationType.NoQuantization,
            "ggml-small.en.bin"),
        new(
            "small.en-q5_1",
            "small.en-q5_1 — smaller download, balanced quality",
            "Smaller download, balanced quality",
            GgmlType.SmallEn,
            QuantizationType.Q5_1,
            "ggml-small.en-q5_1.bin"),
        new(
            "large-v3-turbo-q5_0",
            "large-v3-turbo-q5_0 — best MVP quality, highest cost",
            "Best MVP quality, highest cost",
            GgmlType.LargeV3Turbo,
            QuantizationType.Q5_0,
            "ggml-large-v3-turbo-q5_0.bin"),
    ];

    public static WhisperModelOption Default { get; } = Supported[1];

    public static bool TryGet(string key, out WhisperModelOption option)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        foreach (var supported in Supported)
        {
            if (string.Equals(supported.Key, key, StringComparison.OrdinalIgnoreCase))
            {
                option = supported;
                return true;
            }
        }

        option = null!;
        return false;
    }

    public static WhisperModelOption GetRequired(string key)
    {
        if (TryGet(key, out var option))
        {
            return option;
        }

        throw new ArgumentException(
            $"Unsupported Whisper model '{key}'. Choose one of: {string.Join(", ", Supported.Select(model => model.Key))}.",
            nameof(key));
    }
}
