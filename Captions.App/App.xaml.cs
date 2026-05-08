using System.IO;
using System.Windows;
using Captions.App.ViewModels;
using Captions.Overlay;
using Captions.Pipeline.Capture;
using Captions.Pipeline.Live;
using Captions.Speech.Transcription;
using Serilog;
using Whisper.net;
using Whisper.net.LibraryLoader;

namespace Captions.App;

public partial class App : Application
{
    private CaptureSession? _captureSession;
    private LiveTranscriptionSession? _liveTranscriptionSession;
    private OverlayWindow? _overlayWindow;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var logPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AlternativeCaptionRush",
            "logs",
            "app-.log");

        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Debug()
            .WriteTo.File(logPath, rollingInterval: RollingInterval.Day)
            .CreateLogger();

        RuntimeOptions.RuntimeLibraryOrder = [RuntimeLibrary.Vulkan, RuntimeLibrary.Cpu];
        Log.Information("Whisper runtime order configured: Vulkan -> CPU");

        _captureSession = new CaptureSession();

        var modelResolver = new WhisperModelPathResolver();
        var runtimeResolver = new WhisperRuntimeResolver();
        var modelProvisioner = new WhisperModelProvisioner();
        var transcriptionService = new WhisperNetFileTranscriptionService(modelResolver, runtimeResolver, modelProvisioner);
        _liveTranscriptionSession = new LiveTranscriptionSession(() =>
            new WhisperStreamingTranscriptionService(modelResolver, runtimeResolver, modelProvisioner));

        var viewModel = new MainWindowViewModel(_captureSession, _liveTranscriptionSession, transcriptionService);
        var mainWindow = new MainWindow(viewModel);
        MainWindow = mainWindow;

        _overlayWindow = new OverlayWindow
        {
            DataContext = viewModel
        };
        _overlayWindow.Closed += (_, _) => _overlayWindow = null;

        mainWindow.Show();
        _overlayWindow.Owner = mainWindow;
        _overlayWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _overlayWindow?.Close();
        _captureSession?.Dispose();
        _liveTranscriptionSession?.Dispose();
        Log.CloseAndFlush();
        base.OnExit(e);
    }
}
