using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace KtcMonitorControl;

public partial class LevelCard : UserControl
{
    private static readonly Brush ErrorBrush = new SolidColorBrush(Color.FromRgb(255, 172, 155));

    private readonly DispatcherTimer previewTimer = new() { Interval = TimeSpan.FromMilliseconds(45) };
    private readonly SemaphoreSlim commands = new(1, 1);
    private Func<int> read = null!;
    private Func<int, int> write = null!;
    private string device = "";
    private string help = "";
    private Task? preview;
    private int? applied;
    private bool restoreRequired;

    public LevelCard()
    {
        InitializeComponent();
        previewTimer.Tick += PreviewTick;
    }

    private int Requested => (int)Level.Value;
    private bool IsBusy => commands.CurrentCount == 0;
    private bool HasPreview => restoreRequired || (applied.HasValue && Requested != applied.Value);
    internal bool HasUnfinishedWork => IsBusy || preview is not null || HasPreview;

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
        AutomationProperties.SetName(Restore, $"还原{name}");
    }

    internal Task<bool> RefreshLevel() => RunCommand("正在读取…", "读取失败", async () =>
    {
        await RestoreLevel();
        applied = null;
        applied = await Task.Run(read);
        Level.Value = applied.Value;
        ShowStatus(device);
    });

    internal Task<bool> RestorePreview() => RunCommand("正在还原…", "还原失败", async () =>
    {
        await RestoreLevel();
        ShowStatus(device);
    });

    private void LevelChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!applied.HasValue || IsBusy)
            return;

        UpdateControls();
        ShowStatus(HasPreview ? $"实时预览 · {device}" : device);
        if (preview is null && HasPreview)
            previewTimer.Start();
    }

    // Coalesce slider changes while a write is running. Each control sends only its latest queued value.
    private async void PreviewTick(object? sender, EventArgs e)
    {
        previewTimer.Stop();
        if (IsBusy || preview is not null || !HasPreview)
            return;

        int requested = Requested;
        preview = PreviewLevel(requested);
        await preview;
        preview = null;
        if (IsBusy)
            return;

        UpdateControls();
        if (Requested != requested && HasPreview)
            previewTimer.Start();
    }

    private async Task PreviewLevel(int requested)
    {
        try
        {
            if (!restoreRequired)
                applied = await Task.Run(read);
            if (IsBusy)
                return;

            int value = requested == applied && !restoreRequired ? requested : await WriteLevel(requested);
            if (!IsBusy && Requested == requested)
                ShowStatus(value != requested ? $"预览反馈 {value}% · {device}" : HasPreview ? $"实时预览 · {device}" : device);
        }
        catch (Exception error)
        {
            if (!IsBusy)
                ShowError("预览失败", error);
        }
    }

    private async void ApplyClick(object sender, RoutedEventArgs e)
    {
        int requested = Requested;
        await RunCommand("正在应用…", "应用失败", async () =>
        {
            if (!restoreRequired)
                applied = await Task.Run(read);
            int value = await WriteLevel(requested);
            applied = value;
            restoreRequired = false;
            Level.Value = value;
            ShowStatus(value == requested ? device : $"设备报告 {value}% · {device}");
        });
    }

    private async void RestoreClick(object sender, RoutedEventArgs e) => await RestorePreview();

    private async Task<int> WriteLevel(int requested)
    {
        // A device may accept the write and fail during readback, so keep the rollback point on failure.
        restoreRequired = true;
        int value = await Task.Run(() => write(requested));
        restoreRequired = value != applied;
        return value;
    }

    private async Task RestoreLevel()
    {
        if (applied is not int original)
            return;

        if (restoreRequired && await WriteLevel(original) != original)
            throw new InvalidOperationException($"设备未能还原到 {original}%。");
        Level.Value = original;
    }

    private async Task<bool> RunCommand(string progress, string failure, Func<Task> operation)
    {
        await commands.WaitAsync();
        previewTimer.Stop();
        UpdateControls();
        ShowStatus(progress);
        try
        {
            if (preview is not null)
                await preview;
            await operation();
            return true;
        }
        catch (Exception error)
        {
            ShowError(failure, error);
            return false;
        }
        finally
        {
            commands.Release();
            UpdateControls();
        }
    }

    private void ShowStatus(string message)
    {
        Status.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
        Status.Text = message;
    }

    private void ShowError(string operation, Exception error)
    {
        Status.Foreground = ErrorBrush;
        Status.Text = $"{operation} · {(error is InvalidOperationException ? error.Message : help)}";
    }

    private void UpdateControls()
    {
        ValueLabel.Text = applied.HasValue ? Requested.ToString() : "—";
        PercentSign.Visibility = applied.HasValue ? Visibility.Visible : Visibility.Collapsed;
        Level.IsEnabled = applied.HasValue && !IsBusy;
        Apply.IsEnabled = Restore.IsEnabled = Level.IsEnabled && HasPreview;
    }
}
