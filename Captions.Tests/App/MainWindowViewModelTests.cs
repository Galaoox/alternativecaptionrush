using Captions.App.ViewModels;
using Captions.Audio.Devices;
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
        FakeLiveTranscriptionSession? liveSession = null) =>
        new(
            captureSession,
            liveSession ?? new FakeLiveTranscriptionSession(),
            new FakeFileTranscriptionService(),
            dispatcher ?? new ImmediateUiDispatcher());
}
