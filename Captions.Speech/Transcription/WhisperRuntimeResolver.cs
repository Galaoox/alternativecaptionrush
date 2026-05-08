using Serilog;
using Whisper.net.LibraryLoader;

namespace Captions.Speech.Transcription;

public sealed class WhisperRuntimeResolver
{
    public string ResolveAndConfigure()
    {
        RuntimeOptions.RuntimeLibraryOrder = [RuntimeLibrary.Vulkan, RuntimeLibrary.Cpu];
        Log.Information("Whisper runtime order configured: Vulkan -> CPU");
        return "Vulkan->CPU";
    }
}
