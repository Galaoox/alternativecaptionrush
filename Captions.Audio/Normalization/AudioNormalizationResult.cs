using NAudio.Wave;

namespace Captions.Audio.Normalization;

public sealed record AudioNormalizationResult(
    string InputPath,
    string OutputPath,
    WaveFormat InputFormat,
    WaveFormat OutputFormat,
    TimeSpan Duration);
