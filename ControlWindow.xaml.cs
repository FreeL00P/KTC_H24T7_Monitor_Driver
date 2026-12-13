using System.Windows;

namespace KtcMonitorControl;

public partial class ControlWindow : Window
{
    public ControlWindow()
    {
        InitializeComponent();
        BrightnessCard.Configure("亮度", "显示器背光", "#FFD084", "#3D3025",
            "M 10,6 A 4,4 0 1 1 10,14 A 4,4 0 1 1 10,6 M 10,1 V 3 M 10,17 V 19 M 1,10 H 3 M 17,10 H 19 M 3.6,3.6 L 5,5 M 15,15 L 16.4,16.4 M 16.4,3.6 L 15,5 M 5,15 L 3.6,16.4",
            MonitorControl.Read, MonitorControl.Write, "请确认显示器已开启，且连接支持 DDC/CI。");
        VolumeCard.Configure("音量", "Windows · H24T7 音频输出", "#BCC8FF", "#2D3553",
            "M 2,7 H 5 L 9,3 V 17 L 5,13 H 2 Z M 12,7 A 4,4 0 0 1 12,13 M 15,4 A 8,8 0 0 1 15,16",
            EndpointVolume.Read, EndpointVolume.Write, "请在 Windows 声音设置中确认 H24T7 音频输出已启用。");
        Loaded += async (_, _) => await RefreshLevels();
    }

    private async void RefreshClick(object sender, RoutedEventArgs e) => await RefreshLevels();

    private async Task RefreshLevels()
    {
        RefreshButton.IsEnabled = false;
        try
        {
            await Task.WhenAll(BrightnessCard.RefreshLevel(), VolumeCard.RefreshLevel());
        }
        finally
        {
            RefreshButton.IsEnabled = true;
        }
    }

    private void MinimizeClick(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void CloseClick(object sender, RoutedEventArgs e) => Close();
}
