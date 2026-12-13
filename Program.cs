namespace KtcMonitorControl;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new ControlWindow());
    }
}

internal sealed class ControlWindow : Form
{
    private readonly Button refresh = new() { Text = "重新读取", AutoSize = true, Anchor = AnchorStyles.Left };
    private readonly LevelControl brightness = new("亮度", MonitorControl.Read, MonitorControl.Write, "显示器背光",
        "请确认显示器已开启，且连接支持 DDC/CI。");
    private readonly LevelControl volume = new("音量", EndpointVolume.Read, EndpointVolume.Write,
        "Windows · H24T7 音频输出", "请在 Windows 声音设置中确认 H24T7 音频输出已启用。");

    internal ControlWindow()
    {
        Text = "KTC H24T7 调节";
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = SystemFonts.MessageBoxFont!;
        ClientSize = new Size(490, 255);
        MinimumSize = new Size(490, 290);
        StartPosition = FormStartPosition.CenterScreen;

        var layout = new TableLayoutPanel
        {
            ColumnCount = 1,
            Dock = DockStyle.Fill,
            Padding = new Padding(16),
            RowCount = 4
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 8));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(brightness, 0, 0);
        layout.Controls.Add(volume, 0, 1);
        layout.Controls.Add(refresh, 0, 3);
        Controls.Add(layout);

        Shown += async (_, _) => await RefreshLevels();
        refresh.Click += async (_, _) => await RefreshLevels();
    }

    private async Task RefreshLevels()
    {
        refresh.Enabled = false;
        await Task.WhenAll(brightness.RefreshLevel(), volume.RefreshLevel());
        if (!IsDisposed)
            refresh.Enabled = true;
    }

    private sealed class LevelControl : GroupBox
    {
        private readonly Func<int> read;
        private readonly Func<int, int> write;
        private readonly string device;
        private readonly string help;
        private readonly TrackBar slider = new()
        {
            Dock = DockStyle.Fill, Minimum = 0, Maximum = 100, TickStyle = TickStyle.None,
            SmallChange = 1, LargeChange = 5, AutoSize = false, Margin = new Padding(0, 3, 8, 3)
        };
        private readonly Label percent = new() { Text = "—", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        private readonly Button apply = new() { Text = "应用", Dock = DockStyle.Fill };
        private readonly Label status = new()
        {
            Dock = DockStyle.Fill, TextAlign = ContentAlignment.TopLeft, AutoEllipsis = true
        };
        private Task? pending;
        private int? actual;

        internal LevelControl(string name, Func<int> read, Func<int, int> write, string device, string help)
        {
            this.read = read;
            this.write = write;
            this.device = device;
            this.help = help;
            Text = name;
            Dock = DockStyle.Fill;
            Padding = new Padding(10, 6, 10, 4);
            slider.AccessibleName = name;
            apply.AccessibleName = $"应用{name}";
            slider.Enabled = apply.Enabled = false;

            var row = new TableLayoutPanel { ColumnCount = 3, RowCount = 2, Dock = DockStyle.Fill };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 48));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 66));
            row.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            row.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            row.Controls.Add(slider, 0, 0);
            row.Controls.Add(percent, 1, 0);
            row.Controls.Add(apply, 2, 0);
            row.Controls.Add(status, 0, 1);
            row.SetColumnSpan(status, 3);
            Controls.Add(row);

            slider.ValueChanged += (_, _) => UpdateControls();
            apply.Click += async (_, _) =>
            {
                int requested = slider.Value;
                await Run(() => write(requested), requested);
            };
        }

        internal async Task RefreshLevel()
        {
            while (pending is not null)
                await pending;
            if (!IsDisposed)
                await Run(read);
        }

        private Task Run(Func<int> operation, int? requested = null)
        {
            return pending = RunAsync(operation, requested);
        }

        private async Task RunAsync(Func<int> operation, int? requested)
        {
            slider.Enabled = apply.Enabled = false;
            status.Text = requested.HasValue ? "正在应用…" : "正在读取…";
            try
            {
                int value = await Task.Run(operation);
                if (IsDisposed)
                    return;

                actual = value;
                slider.Value = value;
                status.Text = requested.HasValue && requested.Value != value
                    ? $"设备报告 {value}% · {device}"
                    : device;
            }
            catch (Exception error)
            {
                if (IsDisposed)
                    return;

                actual = null;
                status.Text = error is InvalidOperationException ? error.Message : help;
            }
            finally
            {
                pending = null;
                if (!IsDisposed)
                {
                    slider.Enabled = actual.HasValue;
                    UpdateControls();
                }
            }
        }

        private void UpdateControls()
        {
            percent.Text = actual.HasValue ? $"{slider.Value}%" : "—";
            apply.Enabled = slider.Enabled && actual.HasValue && slider.Value != actual.Value;
        }
    }
}
