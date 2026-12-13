using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace KtcMonitorControl;

public partial class LevelCard : UserControl
{
    private static readonly Brush ErrorBrush = new SolidColorBrush(Color.FromRgb(255, 172, 155));

    private Func<int> read = null!;
    private Func<int, int> write = null!;
    private string device = "";
    private string help = "";
    private Task? pending;
    private int? actual;

    public LevelCard() => InitializeComponent();

    internal void Configure(string name, string device, string accent, string iconBackground, string icon,
        Func<int> read, Func<int, int> write, string help)
    {
        this.read = read;
        this.write = write;
        this.device = device;
        this.help = help;

        var accentBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(accent));
        IconSurface.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(iconBackground));
        Icon.Data = Geometry.Parse(icon);
        Icon.Stroke = accentBrush;
        Level.Foreground = accentBrush;
        ValueLabel.Foreground = accentBrush;
        Apply.Background = accentBrush;
        LevelName.Text = name;
        Status.Text = device;
        AutomationProperties.SetName(Level, name);
        AutomationProperties.SetName(Apply, $"应用{name}");
    }

    internal async Task RefreshLevel()
    {
        while (pending is not null)
            await pending;
        await Run(read);
    }

    private void LevelChanged(object sender, RoutedPropertyChangedEventArgs<double> e) => UpdateControls();

    private async void ApplyClick(object sender, RoutedEventArgs e)
    {
        int requested = (int)Level.Value;
        await Run(() => write(requested), requested);
    }

    private Task Run(Func<int> operation, int? requested = null) => pending = RunAsync(operation, requested);

    private async Task RunAsync(Func<int> operation, int? requested)
    {
        Level.IsEnabled = Apply.IsEnabled = false;
        Status.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
        Status.Text = requested.HasValue ? "正在应用…" : "正在读取…";
        try
        {
            int value = await Task.Run(operation);
            actual = value;
            Level.Value = value;
            Status.Text = requested.HasValue && requested.Value != value
                ? $"设备报告 {value}% · {device}"
                : device;
        }
        catch (Exception error)
        {
            actual = null;
            Status.Foreground = ErrorBrush;
            Status.Text = error is InvalidOperationException ? error.Message : help;
        }
        finally
        {
            pending = null;
            Level.IsEnabled = actual.HasValue;
            UpdateControls();
        }
    }

    private void UpdateControls()
    {
        ValueLabel.Text = actual.HasValue ? ((int)Level.Value).ToString() : "—";
        PercentSign.Visibility = actual.HasValue ? Visibility.Visible : Visibility.Collapsed;
        Apply.IsEnabled = Level.IsEnabled && actual.HasValue && (int)Level.Value != actual.Value;
    }
}
