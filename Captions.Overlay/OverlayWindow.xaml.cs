using System.Windows;
using System.Windows.Data;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;

namespace Captions.Overlay;

public partial class OverlayWindow : Window
{
    public OverlayWindow()
    {
        InitializeComponent();
    }

    private void MoveHandle_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState != MouseButtonState.Pressed)
        {
            return;
        }

        DragMove();
    }

    private void TranscriptionText_TargetUpdated(object sender, DataTransferEventArgs e)
    {
        Dispatcher.InvokeAsync(
            () =>
            {
                CaptionScrollViewer.ScrollToEnd();
                CaptionScrollViewer.UpdateLayout();
                CaptionScrollViewer.ScrollToEnd();
            },
            DispatcherPriority.Background);
    }

    private void ResizeThumb_DragDelta(object sender, DragDeltaEventArgs e)
    {
        Width = Math.Max(MinWidth, Width + e.HorizontalChange);
        Height = Math.Max(MinHeight, Height + e.VerticalChange);
    }
}
