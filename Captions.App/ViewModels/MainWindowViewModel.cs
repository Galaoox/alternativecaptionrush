using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Captions.Audio.Devices;
using Captions.Pipeline.Capture;
using Captions.Pipeline.Live;
using Captions.Speech.Transcription;
using Serilog;

namespace Captions.App.ViewModels;

public partial class MainWindowViewModel : ObservableObject
{
    private readonly ICaptureSession _captureSession;
    private readonly ILiveTranscriptionSession _liveTranscriptionSession;
    private readonly IFileTranscriptionService _transcriptionService;
    private readonly IUiDispatcher _uiDispatcher;

    [ObservableProperty]
    private ObservableCollection<AudioOutputDevice> _devices = new();

    [ObservableProperty]
    private AudioOutputDevice? _selectedDevice;

    [ObservableProperty]
    private string _statusText = "Idle";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(TranscribeNormalizedCommand))]
    private string? _normalizedOutputPath;

    [ObservableProperty]
    private string _outputDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "AlternativeCaptionRush");

    [ObservableProperty]
    private ObservableCollection<WhisperModelOption> _availableModels = new(WhisperModelCatalog.Supported);

    [ObservableProperty]
    private WhisperModelOption _selectedModel = WhisperModelCatalog.Default;

    [ObservableProperty]
    private ObservableCollection<string> _availableLanguages = new() { "en", "auto" };

    [ObservableProperty]
    private string _selectedLanguage = "en";

    [ObservableProperty]
    private string _transcriptionText = string.Empty;

    [ObservableProperty]
    private string? _liveErrorMessage;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartLiveCaptionsCommand))]
    [NotifyCanExecuteChangedFor(nameof(StopLiveCaptionsCommand))]
    [NotifyCanExecuteChangedFor(nameof(StartCaptureCommand))]
    [NotifyPropertyChangedFor(nameof(IsOverlayVisible))]
    private bool _isLiveCaptionsRunning;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOverlayVisible))]
    private bool _isOverlayEnabled;

    public bool IsOverlayVisible => IsLiveCaptionsRunning && IsOverlayEnabled;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartCaptureCommand))]
    [NotifyCanExecuteChangedFor(nameof(StopCaptureCommand))]
    [NotifyCanExecuteChangedFor(nameof(TranscribeNormalizedCommand))]
    private bool _isTranscribing;

    public MainWindowViewModel(
        ICaptureSession captureSession,
        ILiveTranscriptionSession liveTranscriptionSession,
        IFileTranscriptionService transcriptionService)
        : this(captureSession, liveTranscriptionSession, transcriptionService, new WpfUiDispatcher())
    {
    }

    public MainWindowViewModel(
        ICaptureSession captureSession,
        ILiveTranscriptionSession liveTranscriptionSession,
        IFileTranscriptionService transcriptionService,
        IUiDispatcher uiDispatcher)
    {
        _captureSession = captureSession;
        _liveTranscriptionSession = liveTranscriptionSession;
        _transcriptionService = transcriptionService;
        _uiDispatcher = uiDispatcher;
        _captureSession.StateChanged += (_, _) =>
        {
            _uiDispatcher.Post(() =>
            {
                StatusText = _captureSession.LastStatus ?? StatusText;
                NormalizedOutputPath = _captureSession.NormalizedOutputPath;
                StartCaptureCommand.NotifyCanExecuteChanged();
                StopCaptureCommand.NotifyCanExecuteChanged();
                TranscribeNormalizedCommand.NotifyCanExecuteChanged();
            });
        };
        _liveTranscriptionSession.CaptionUpdated += OnLiveCaptionUpdated;
        _liveTranscriptionSession.StateChanged += OnLiveStateChanged;
        _liveTranscriptionSession.ErrorOccurred += OnLiveErrorOccurred;

        LoadDevices();
    }

    [RelayCommand]
    private void LoadDevices()
    {
        Devices.Clear();
        var devices = _captureSession.GetAvailableDevices();
        foreach (var device in devices)
        {
            Devices.Add(device);
        }

        SelectedDevice = devices.FirstOrDefault(d => d.IsDefault) ?? devices.FirstOrDefault();
        StatusText = Devices.Count > 0 ? $"Found {Devices.Count} device(s)." : "No audio devices found.";
    }

    partial void OnSelectedDeviceChanged(AudioOutputDevice? value)
    {
        StartCaptureCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(CanStartCapture))]
    private void StartCapture()
    {
        if (SelectedDevice == null)
            return;

        try
        {
            NormalizedOutputPath = null;
            TranscriptionText = string.Empty;

            _captureSession.StartCapture(SelectedDevice.Id, OutputDirectory);
            StatusText = _captureSession.LastStatus ?? "Capturing...";
        }
        catch (Exception ex)
        {
            StatusText = $"Error: {ex.Message}";
        }
        finally
        {
            StartCaptureCommand.NotifyCanExecuteChanged();
            StopCaptureCommand.NotifyCanExecuteChanged();
        }
    }

    private bool CanStartCapture() =>
        _captureSession.State == CaptureSessionState.Idle &&
        !IsLiveCaptionsRunning &&
        !IsTranscribing &&
        SelectedDevice != null;

    [RelayCommand(CanExecute = nameof(CanStopCapture))]
    private async Task StopCaptureAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _captureSession.StopCaptureAsync(cancellationToken).ConfigureAwait(true);
            StatusText = _captureSession.LastStatus ?? "Stopped.";
        }
        catch (Exception ex)
        {
            StatusText = $"Error stopping: {ex.Message}";
        }
        finally
        {
            StartCaptureCommand.NotifyCanExecuteChanged();
            StopCaptureCommand.NotifyCanExecuteChanged();
        }
    }

    private bool CanStopCapture() => _captureSession.State == CaptureSessionState.Capturing;

    [RelayCommand(CanExecute = nameof(CanStartLiveCaptions))]
    private void StartLiveCaptions()
    {
        if (SelectedDevice == null)
            return;

        try
        {
            TranscriptionText = string.Empty;
            LiveErrorMessage = null;
            _liveTranscriptionSession.Start(SelectedDevice.Id, SelectedModel.Key, SelectedLanguage);
            ApplyLiveState();
            StatusText = "Live captions running...";
        }
        catch (Exception ex)
        {
            LiveErrorMessage = ex.Message;
            StatusText = $"Live captions error: {ex.Message}";
            ApplyLiveState();
        }
    }

    private bool CanStartLiveCaptions() =>
        _captureSession.State == CaptureSessionState.Idle &&
        _liveTranscriptionSession.State == LiveSessionState.Idle &&
        !IsTranscribing &&
        SelectedDevice != null;

    [RelayCommand(CanExecute = nameof(CanStopLiveCaptions))]
    private async Task StopLiveCaptionsAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _liveTranscriptionSession.StopAsync(cancellationToken).ConfigureAwait(true);
            ApplyLiveState();
            StatusText = LiveErrorMessage == null ? "Live captions stopped." : StatusText;
        }
        catch (OperationCanceledException)
        {
            StatusText = "Live captions cancelled.";
        }
        catch (Exception ex)
        {
            LiveErrorMessage = ex.Message;
            StatusText = $"Live captions stop error: {ex.Message}";
        }
        finally
        {
            StartLiveCaptionsCommand.NotifyCanExecuteChanged();
            StopLiveCaptionsCommand.NotifyCanExecuteChanged();
        }
    }

    private bool CanStopLiveCaptions() =>
        _liveTranscriptionSession.State is LiveSessionState.Running or LiveSessionState.Stopping;

    [RelayCommand(CanExecute = nameof(CanTranscribe))]
    private async Task TranscribeNormalizedAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(NormalizedOutputPath))
            return;

        IsTranscribing = true;
        StatusText = "Transcribing...";
        TranscriptionText = string.Empty;

        try
        {
            var request = new TranscriptionRequest(
                NormalizedOutputPath,
                SelectedModel.Key,
                SelectedLanguage);

            var result = await _transcriptionService.TranscribeAsync(request, cancellationToken)
                .ConfigureAwait(true);

            TranscriptionText = result.Text;
            StatusText = $"Transcription complete ({result.RuntimeUsed}, {result.Elapsed.TotalSeconds:F1}s)";
            Log.Information(
                "Transcription finished. Runtime: {Runtime}, Elapsed: {Elapsed}s",
                result.RuntimeUsed,
                result.Elapsed.TotalSeconds);
        }
        catch (OperationCanceledException)
        {
            StatusText = "Transcription cancelled.";
        }
        catch (Exception ex)
        {
            StatusText = $"Transcription error: {ex.Message}";
            Log.Error(ex, "Transcription failed for file {File}", NormalizedOutputPath);
        }
        finally
        {
            IsTranscribing = false;
        }
    }

    private bool CanTranscribe() =>
        _captureSession.State == CaptureSessionState.Idle &&
        _liveTranscriptionSession.State == LiveSessionState.Idle &&
        !IsTranscribing &&
        !string.IsNullOrEmpty(NormalizedOutputPath) &&
        File.Exists(NormalizedOutputPath);

    private void OnLiveCaptionUpdated(object? sender, LiveCaptionUpdatedEventArgs e)
    {
        _uiDispatcher.Post(() =>
        {
            TranscriptionText = e.Text;
            ApplyLiveState();
        });
    }

    private void OnLiveStateChanged(object? sender, EventArgs e)
    {
        _uiDispatcher.Post(() =>
        {
            ApplyLiveState();
            if (_liveTranscriptionSession.State == LiveSessionState.Running)
            {
                StatusText = "Live captions running...";
            }
            else if (_liveTranscriptionSession.State == LiveSessionState.Stopping)
            {
                StatusText = "Stopping live captions...";
            }
        });
    }

    private void OnLiveErrorOccurred(object? sender, LiveSessionErrorEventArgs e)
    {
        _uiDispatcher.Post(() =>
        {
            LiveErrorMessage = e.Message;
            StatusText = $"Live captions error: {e.Message}";
            ApplyLiveState();
        });
    }

    private void ApplyLiveState()
    {
        IsLiveCaptionsRunning = _liveTranscriptionSession.State is LiveSessionState.Running or LiveSessionState.Stopping;
        LiveErrorMessage = _liveTranscriptionSession.LastError ?? LiveErrorMessage;
        StartLiveCaptionsCommand.NotifyCanExecuteChanged();
        StopLiveCaptionsCommand.NotifyCanExecuteChanged();
        StartCaptureCommand.NotifyCanExecuteChanged();
        StopCaptureCommand.NotifyCanExecuteChanged();
        TranscribeNormalizedCommand.NotifyCanExecuteChanged();
    }
}

public interface IUiDispatcher
{
    void Post(Action action);
}

public sealed class WpfUiDispatcher : IUiDispatcher
{
    public void Post(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher == null)
        {
            action();
            return;
        }

        dispatcher.InvokeAsync(action);
    }
}
