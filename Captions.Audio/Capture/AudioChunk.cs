using NAudio.Wave;

namespace Captions.Audio.Capture;

public sealed record AudioChunk(
    byte[] Buffer,
    int BytesRecorded,
    WaveFormat Format,
    DateTimeOffset Timestamp);
