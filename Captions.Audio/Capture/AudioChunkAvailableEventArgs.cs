namespace Captions.Audio.Capture;

public sealed class AudioChunkAvailableEventArgs : EventArgs
{
    public required AudioChunk Chunk { get; init; }
}
