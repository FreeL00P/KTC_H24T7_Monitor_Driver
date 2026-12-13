# KTC H24T7 调节

在 Windows 上调节 KTC H24T7 外接显示器的背光亮度和音频输出音量。

## 运行

安装 Windows 版 [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)，然后在项目目录运行：

```powershell
dotnet run
```

拖动亮度或音量滑块时，设备会实时预览当前数值。点击同一行的「应用」确认并保留设置，或点击「还原」回到预览前的数值。关闭窗口或点击「重新读取」时，应用也会尝试还原尚未确认的预览。通过显示器菜单或 Windows 更改过数值，或重新连接设备后，可点击「重新读取」同步数值。

要生成可双击运行的版本，请执行 `dotnet build -c Release`，然后打开 `bin\Release\net10.0-windows\KtcMonitorControl.exe`。

## 亮度与音频

- **亮度**通过 DDC/CI 调节 H24T7 的实际背光。如果亮度不可用，请检查显示器是否开启、连接是否支持 DDC/CI，以及显示器当前模式是否允许调整亮度。[Microsoft DDC/CI 说明](https://learn.microsoft.com/windows/win32/monitor/using-the-low-level-monitor-configuration-functions)
- **音量**调节 Windows 中名为 H24T7 的播放设备。在 Windows 的「设置 → 系统 → 声音」中选择 H24T7 作为输出，并将耳机或音箱接到显示器的音频输出口。显示器菜单里的音量需要在机身上调整。[KTC H24T7 音频连接说明](https://us.ktcplay.com/pages/h24t7-gaming-monitor-support)
