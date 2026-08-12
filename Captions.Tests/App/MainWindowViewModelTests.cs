using Captions.App.ViewModels;
using Captions.Audio.Devices;
using Captions.Pipeline.Live;
using Captions.Speech.Transcription;
using Captions.Tests.TestDoubles;
using Xunit;

namespace Captions.Tests.App;

public sealed class MainWindowViewModelTests
{
    [Fact]
    public void StartCaptureCommand_WhenDeviceSelected_StartsSessionAndReflectsCapturingState()
    {
        var captureSession = CreateSessionWithDefaultDevice();
        var viewModel = CreateViewModel(captureSession);

        viewModel.StartCaptureCommand.Execute(null);

        Assert.Equal(1, captureSession.StartCount);
        Assert.Equal("Capturing", viewModel.StatusText);
        Assert.False(viewModel.StartCaptureCommand.CanExecute(null));
        Assert.True(viewModel.StopCaptureCommand.CanExecute(null));
    }

    [Fact]
    public async Task StopCaptureCommand_WhenCapturing_StopsSessionAndReturnsToIdleState()
    {
        var captureSession = CreateSessionWithDefaultDevice();
        var viewModel = CreateViewModel(captureSession);
        viewModel.StartCaptureCommand.Execute(null);

        await viewModel.StopCaptureCommand.ExecuteAsync(null);

        Assert.Equal(1, captureSession.StopCount);
        Assert.Equal("Stopped", viewModel.StatusText);
        Assert.True(viewModel.StartCaptureCommand.CanExecute(null));
        Assert.False(viewModel.StopCaptureCommand.CanExecute(null));
    }

    [Fact]
    public void StateChanged_WithNormalizedOutput_UpdatesViewModelThroughDispatcher()
    {
        var captureSession = CreateSessionWithDefaultDevice();
        var dispatcher = new ImmediateUiDispatcher();
        var viewModel = CreateViewModel(captureSession, dispatcher);
        var normalizedPath = Path.Combine(Path.GetTempPath(), "normalized.wav");

        captureSession.PublishNormalizedOutput(normalizedPath);

        Assert.Equal(1, dispatcher.PostCount);
        Assert.Equal(normalizedPath, viewModel.NormalizedOutputPath);
        Assert.Equal("Stopped. Normalized", viewModel.StatusText);
    }

    [Fact]
    public void StartCaptureCommand_WhenSessionThrows_ShowsErrorAndKeepsRecoveryState()
    {
        var captureSession = CreateSessionWithDefaultDevice();
        captureSession.StartException = new InvalidOperationException("device unavailable");
        var viewModel = CreateViewModel(captureSession);

        viewModel.StartCaptureCommand.Execute(null);

        Assert.Equal(1, captureSession.StartCount);
        Assert.Equal("Error: device unavailable", viewModel.StatusText);
        Assert.True(viewModel.StartCaptureCommand.CanExecute(null));
        Assert.False(viewModel.StopCaptureCommand.CanExecute(null));
    }

    [Fact]
    public void StartLiveCaptionsCommand_WhenDeviceSelected_StartsLiveSessionAndUpdatesState()
    {
        var captureSession = CreateSessionWithDefaultDevice();
        var liveSession = new FakeLiveTranscriptionSession();
        var viewModel = CreateViewModel(captureSession, liveSession: liveSession);

        viewModel.StartLiveCaptionsCommand.Execute(null);

        Assert.Equal(1, liveSession.StartCount);
        Assert.True(viewModel.IsLiveCaptionsRunning);
        Assert.Equal("Live captions running...", viewModel.StatusText);
        Assert.False(viewModel.StartLiveCaptionsCommand.CanExecute(null));
        Assert.True(viewModel.StopLiveCaptionsCommand.CanExecute(null));
    }

    [Fact]
    public void SelectedModel_DefaultsToSupportedCatalogOption()
    {
        var viewModel = CreateViewModel(CreateSessionWithDefaultDevice());

        Assert.Equal(WhisperModelCatalog.Supported.Count, viewModel.AvailableModels.Count);
        Assert.Equal(WhisperModelCatalog.Default.Key, viewModel.SelectedModel.Key);
    }

    [Fact]
    public void StartLiveCaptionsCommand_UsesSelectedModelKey()
    {
        var liveSession = new FakeLiveTranscriptionSession();
        var viewModel = CreateViewModel(CreateSessionWithDefaultDevice(), liveSession: liveSession);
        viewModel.SelectedModel = WhisperModelCatalog.GetRequired("large-v3-turbo-q5_0");

        viewModel.StartLiveCaptionsCommand.Execute(null);

        Assert.Equal("large-v3-turbo-q5_0", liveSession.LastModelKey);
    }

    [Fact]
    public async Task TranscribeNormalizedCommand_UsesSelectedModelKey()
    {
        var captureSession = CreateSessionWithDefaultDevice();
        var transcriptionService = new FakeFileTranscriptionService();
        var viewModel = CreateViewModel(captureSession, transcriptionService: transcriptionService);
        var normalizedPath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.wav");
        await File.WriteAllBytesAsync(normalizedPath, [1, 2, 3]);

        try
        {
            captureSession.PublishNormalizedOutput(normalizedPath);
            viewModel.SelectedModel = WhisperModelCatalog.GetRequired("small.en-q5_1");

            await viewModel.TranscribeNormalizedCommand.ExecuteAsync(null);

            Assert.Equal("small.en-q5_1", transcriptionService.LastRequest?.ModelKey);
        }
        finally
        {
            File.Delete(normalizedPath);
        }
    }

    [Fact]
    public void LiveCaptionUpdated_WhenSessionPublishesText_UpdatesTranscriptionTextThroughDispatcher()
    {
        var liveSession = new FakeLiveTranscriptionSession();
        var dispatcher = new ImmediateUiDispatcher();
        var viewModel = CreateViewModel(
            CreateSessionWithDefaultDevice(),
            dispatcher,
            liveSession);

        viewModel.StartLiveCaptionsCommand.Execute(null);
        liveSession.PublishCaption("hello live captions");

        Assert.Equal("hello live captions", viewModel.TranscriptionText);
        Assert.True(dispatcher.PostCount >= 1);
    }

    [Fact]
    public void OverlayToggle_WhenEnabledBeforeLive_KeepsOverlayHiddenAndPreservesDesiredState()
    {
        var viewModel = CreateViewModel(CreateSessionWithDefaultDevice());

        viewModel.IsOverlayEnabled = true;

        Assert.True(viewModel.IsOverlayEnabled);
        Assert.False(viewModel.IsOverlayVisible);
    }

    [Fact]
    public void OverlayVisibility_WhenLiveRunningAndToggleEnabled_FollowsToggleWithoutStoppingLive()
    {
        var liveSession = new FakeLiveTranscriptionSession();
        var viewModel = CreateViewModel(CreateSessionWithDefaultDevice(), liveSession: liveSession);
        viewModel.IsOverlayEnabled = true;

        viewModel.StartLiveCaptionsCommand.Execute(null);

        Assert.True(viewModel.IsLiveCaptionsRunning);
        Assert.True(viewModel.IsOverlayVisible);

        viewModel.IsOverlayEnabled = false;

        Assert.False(viewModel.IsOverlayVisible);
        Assert.True(viewModel.IsLiveCaptionsRunning);
        Assert.Equal(LiveSessionState.Running, liveSession.State);
    }

    [Fact]
    public async Task OverlayVisibility_WhenLiveStartsAndStopsRepeatedly_StaysSyncedWithLiveState()
    {
        var liveSession = new FakeLiveTranscriptionSession();
        var viewModel = CreateViewModel(CreateSessionWithDefaultDevice(), liveSession: liveSession);
        viewModel.IsOverlayEnabled = true;

        viewModel.StartLiveCaptionsCommand.Execute(null);
        Assert.True(viewModel.IsOverlayVisible);

        await viewModel.StopLiveCaptionsCommand.ExecuteAsync(null);
        Assert.False(viewModel.IsOverlayVisible);

        viewModel.StartLiveCaptionsCommand.Execute(null);
        Assert.True(viewModel.IsOverlayVisible);

        await viewModel.StopLiveCaptionsCommand.ExecuteAsync(null);
        Assert.False(viewModel.IsOverlayVisible);
        Assert.True(viewModel.IsOverlayEnabled);
    }

    [Fact]
    public void OverlayVisibility_WhenLiveOrToggleChanges_NotifiesBinding()
    {
        var viewModel = CreateViewModel(CreateSessionWithDefaultDevice());
        var notificationCount = 0;
        viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainWindowViewModel.IsOverlayVisible))
            {
                notificationCount++;
            }
        };

        viewModel.IsOverlayEnabled = true;
        viewModel.StartLiveCaptionsCommand.Execute(null);

        Assert.Equal(2, notificationCount);
        Assert.True(viewModel.IsOverlayVisible);
    }

    [Fact]
    public void LiveError_WhenSessionPublishesError_StopsLiveControlsAndShowsMessage()
    {
        var liveSession = new FakeLiveTranscriptionSession();
        var viewModel = CreateViewModel(CreateSessionWithDefaultDevice(), liveSession: liveSession);

        viewModel.StartLiveCaptionsCommand.Execute(null);
        liveSession.PublishError("stream failed");

        Assert.False(viewModel.IsLiveCaptionsRunning);
        Assert.Equal("stream failed", viewModel.LiveErrorMessage);
        Assert.Equal("Live captions error: stream failed", viewModel.StatusText);
        Assert.False(viewModel.StopLiveCaptionsCommand.CanExecute(null));
    }

    private static FakeCaptureSession CreateSessionWithDefaultDevice() =>
        new()
        {
            Devices = [new AudioOutputDevice("device-1", "Speakers", true)]
        };

    private static MainWindowViewModel CreateViewModel(
        FakeCaptureSession captureSession,
        ImmediateUiDispatcher? dispatcher = null,
        FakeLiveTranscriptionSession? liveSession = null,
        FakeFileTranscriptionService? transcriptionService = null) =>
        new(
            captureSession,
            liveSession ?? new FakeLiveTranscriptionSession(),
            transcriptionService ?? new FakeFileTranscriptionService(),
            dispatcher ?? new ImmediateUiDispatcher());
}
