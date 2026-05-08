using System.Diagnostics;
using NAudio.Wave;
using Serilog;

namespace Captions.Audio.Normalization;

public sealed class AudioNormalizer
{
    public AudioNormalizationResult Normalize(string inputPath, string outputPath)
    {
        if (!File.Exists(inputPath))
            throw new FileNotFoundException("Input audio file not found.", inputPath);

        var targetFormat = new WaveFormat(16000, 16, 1);

        Log.Information(
            "Starting audio normalization. Input: {InputPath}, TargetFormat: {TargetFormat}",
            inputPath,
            $"{targetFormat.SampleRate} Hz / {targetFormat.Channels} ch / {targetFormat.BitsPerSample}-bit");

        var stopwatch = Stopwatch.StartNew();

        try
        {
            using var reader = new WaveFileReader(inputPath);

            Log.Information(
                "Input format detected: {InputFormat}",
                $"{reader.WaveFormat.SampleRate} Hz / {reader.WaveFormat.Channels} ch / {reader.WaveFormat.BitsPerSample}-bit ({reader.WaveFormat.Encoding})");

            using var resampler = new MediaFoundationResampler(reader, targetFormat);

            WaveFileWriter.CreateWaveFile(outputPath, resampler);

            stopwatch.Stop();

            Log.Information(
                "Audio normalization completed. Output: {OutputPath}, Duration: {ElapsedMs} ms",
                outputPath,
                stopwatch.ElapsedMilliseconds);

            return new AudioNormalizationResult(
                inputPath,
                outputPath,
                reader.WaveFormat,
                targetFormat,
                stopwatch.Elapsed);
        }
        catch (Exception)
        {
            stopwatch.Stop();

            if (File.Exists(outputPath))
            {
                try
                {
                    File.Delete(outputPath);
                    Log.Information("Deleted partial normalized file after failure: {OutputPath}", outputPath);
                }
                catch (Exception deleteEx)
                {
                    Log.Warning(deleteEx, "Failed to delete partial normalized file: {OutputPath}", outputPath);
                }
            }

            throw;
        }
    }
}
