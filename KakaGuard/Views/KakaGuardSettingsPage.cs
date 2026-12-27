using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Attributes;
using ClassIsland.Core.Enums.SettingsWindow;
using KakaGuard.Services;

namespace KakaGuard.Views;

/// <summary>
/// 卡卡守护 · 设置与状态中心（ClassIsland 设置 → 扩展 → 卡卡守护）。
/// 顶部实时显示守护状态；下面按「总开关 / 写锁重试 / 看门狗前置回收 / 后台守护 / 诊断日志」分组，
/// 改动立即生效并保存到插件目录 settings.json，不需要重启。
/// </summary>
[SettingsPageInfo("cn.kankan.kakaguard.settings", "卡卡守护", SettingsPageCategory.External)]
public class KakaGuardSettingsPage : SettingsPageBase
{
    private bool _loading;
    private readonly DispatcherTimer _timer;

    private readonly ToggleSwitch _swEnabled = new();
    private readonly ToggleSwitch _swWriteRetry = new();
    private readonly TextBox _retryDelayBox = new();
    private readonly TextBox _retryCountBox = new();
    private readonly ToggleSwitch _swPreGc = new();
    private readonly TextBox _preGcThresholdBox = new();
    private readonly ToggleSwitch _swKeeper = new();
    private readonly TextBox _keeperIntervalBox = new();
    private readonly TextBox _keeperThresholdBox = new();
    private readonly ToggleSwitch _swLogging = new();

    private readonly TextBlock _heroTitle = new();
    private readonly TextBlock _heroSub = new();
    private readonly Border _heroDot = new();
    private readonly TextBlock _patchBadge = new();
    private readonly TextBlock _statWriteValue = new();
    private readonly TextBlock _statGcValue = new();
    private readonly TextBlock _statKeeperValue = new();
    private readonly TextBlock _writeHint = new();
    private readonly TextBlock _actionHint = new();
    private readonly TextBox _logBox = new();

    private static readonly SolidColorBrush AccentBrush = new(Color.FromArgb(255, 84, 158, 255));
    private static readonly SolidColorBrush OkBrush = new(Color.FromArgb(255, 62, 199, 132));

    public KakaGuardSettingsPage()
    {
        Content = BuildUi();
        LoadFromSettings();

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) =>
        {
            if (VisualRoot == null) return;
            RefreshStatus();
        };
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        RefreshStatus();
        if (!_timer.IsEnabled) _timer.Start();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _timer.Stop();
        base.OnDetachedFromVisualTree(e);
    }

    private Control BuildUi()
    {
        var root = new StackPanel
        {
            Margin = new Thickness(34, 22, 34, 34),
            Spacing = 14
        };

        // ---------- 顶部状态总览 ----------
        var hero = new Border
        {
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(22, 18, 22, 18),
            Background = new SolidColorBrush(Color.FromArgb(24, 84, 158, 255)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(72, 84, 158, 255)),
            BorderThickness = new Thickness(1)
        };
        var heroGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };

        var heroLeft = new StackPanel { Spacing = 6 };
        var titleRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        _heroDot.Width = 12;
        _heroDot.Height = 12;
        _heroDot.CornerRadius = new CornerRadius(6);
        _heroDot.Background = OkBrush;
        _heroDot.VerticalAlignment = VerticalAlignment.Center;
        _heroTitle.Text = "守护运行中";
        _heroTitle.FontSize = 26;
        _heroTitle.FontWeight = FontWeight.Bold;
        titleRow.Children.Add(_heroDot);
        titleRow.Children.Add(_heroTitle);

        _heroSub.FontSize = 13;
        _heroSub.Opacity = 0.8;
        _heroSub.TextWrapping = TextWrapping.Wrap;
        heroLeft.Children.Add(titleRow);
        heroLeft.Children.Add(_heroSub);

        _patchBadge.FontSize = 12.5;
        _patchBadge.FontWeight = FontWeight.SemiBold;
        _patchBadge.Foreground = AccentBrush;
        _patchBadge.VerticalAlignment = VerticalAlignment.Bottom;
        _patchBadge.Margin = new Thickness(16, 0, 0, 4);
        Grid.SetColumn(heroLeft, 0);
        Grid.SetColumn(_patchBadge, 1);
        heroGrid.Children.Add(heroLeft);
        heroGrid.Children.Add(_patchBadge);
        hero.Child = heroGrid;
        root.Children.Add(hero);

        // 三个状态数字
        var statGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*"), ColumnSpacing = 12 };
        var t1 = StatTile("写锁重试", _statWriteValue, "遇到文件锁自动退避重试");
        var t2 = StatTile("内存前置回收", _statGcValue, "看门狗检查前先回收");
        var t3 = StatTile("后台轻量守护", _statKeeperValue, "周期检查 · 偏高才回收");
        Grid.SetColumn(t1, 0);
        Grid.SetColumn(t2, 1);
        Grid.SetColumn(t3, 2);
        statGrid.Children.Add(t1);
        statGrid.Children.Add(t2);
        statGrid.Children.Add(t3);
        root.Children.Add(statGrid);

        // ---------- 总开关 ----------
        _swEnabled.PropertyChanged += ToggleChanged;
        root.Children.Add(Card(
            "总开关",
            "关闭后所有补丁与后台服务立即退让，ClassIsland 按原生逻辑运行；核心补丁在进程启动时挂载，开关切换无需重启。",
            ToggleRow("启用卡卡守护", _swEnabled)));

        // ---------- ① 写锁重试 ----------
        _swWriteRetry.PropertyChanged += ToggleChanged;
        _retryDelayBox.Width = 84; _retryDelayBox.MaxLength = 3;
        _retryCountBox.Width = 84; _retryCountBox.MaxLength = 3;
        HookNumberBox(_retryDelayBox);
        HookNumberBox(_retryCountBox);
        _writeHint.FontSize = 12; _writeHint.Opacity = 0.62; _writeHint.TextWrapping = TextWrapping.Wrap;

        root.Children.Add(Card(
            "① 写锁重试 · 配置写入更稳",
            "ClassIsland 保存配置或设置文件时若恰好遇到瞬时文件锁，会自动退避重试，减少启动与运行期的偶发 IOException / 崩溃。",
            ToggleRow("遇锁自动重试（推荐）", _swWriteRetry),
            Row("重试间隔（毫秒，10–200）", _retryDelayBox),
            Row("最多重试次数（10–120）", _retryCountBox),
            _writeHint));

        // ---------- ② 内存看门狗前置回收 ----------
        _swPreGc.PropertyChanged += ToggleChanged;
        _preGcThresholdBox.Width = 84; _preGcThresholdBox.MaxLength = 4;
        HookNumberBox(_preGcThresholdBox);

        root.Children.Add(Card(
            "② 内存看门狗前置回收 · 减少无谓重启",
            "ClassIsland 自带的内存看门狗会在占用达到上限时重启进程。卡卡守护在它检查之前先做一次紧凑 GC：能回收就继续稳定运行，仍超限才交回宿主处理。",
            ToggleRow("看门狗检查前先回收", _swPreGc),
            Row("触发阈值（MB，600–1800）", _preGcThresholdBox)));

        // ---------- ③ 后台轻量守护 ----------
        _swKeeper.PropertyChanged += ToggleChanged;
        _keeperIntervalBox.Width = 84; _keeperIntervalBox.MaxLength = 3;
        _keeperThresholdBox.Width = 84; _keeperThresholdBox.MaxLength = 4;
        HookNumberBox(_keeperIntervalBox);
        HookNumberBox(_keeperThresholdBox);

        root.Children.Add(Card(
            "③ 后台轻量守护 · 平时安静，偏高才出手",
            "后台每隔一段时间查看一次进程私有内存；只有高于阈值时才温和回收，平时几乎不占用资源，也不会弹窗或切换界面。",
            ToggleRow("启用后台守护", _swKeeper),
            Row("检查周期（秒，15–180）", _keeperIntervalBox),
            Row("回收阈值（MB，700–2200）", _keeperThresholdBox)));

        // ---------- ④ 诊断与操作 ----------
        _swLogging.PropertyChanged += ToggleChanged;

        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 4, 0, 0) };
        var btnGc = new Button { Content = "立即整理内存" };
        btnGc.Click += (_, _) =>
        {
            HostHardening.ManualCollect();
            _actionHint.Text = $"已执行一次紧凑 GC：{HostHardening.LastGcBeforeMb} MB → {HostHardening.LastGcAfterMb} MB。";
            RefreshStatus();
        };
        var btnRefresh = new Button { Content = "刷新状态" };
        btnRefresh.Click += (_, _) =>
        {
            RefreshStatus();
            _actionHint.Text = $"状态已刷新（{DateTime.Now:HH:mm:ss}）。";
        };
        var btnReset = new Button { Content = "恢复默认" };
        btnReset.Click += (_, _) =>
        {
            var okReset = GuardConfig.ResetDefaults();
            LoadFromSettings();
            _actionHint.Text = okReset ? "已恢复全部默认设置并保存。" : "已恢复默认设置，但写入 settings.json 失败。";
            RefreshStatus();
        };
        actions.Children.Add(btnGc);
        actions.Children.Add(btnRefresh);
        actions.Children.Add(btnReset);

        _actionHint.FontSize = 12; _actionHint.Opacity = 0.64;

        _logBox.IsReadOnly = true;
        _logBox.AcceptsReturn = true;
        _logBox.TextWrapping = TextWrapping.NoWrap;
        _logBox.Height = 148;
        _logBox.FontSize = 11.5;
        _logBox.FontFamily = new FontFamily("Cascadia Mono, Consolas, DejaVu Sans Mono, monospace");
        _logBox.Background = new SolidColorBrush(Color.FromArgb(18, 128, 128, 128));
        _logBox.BorderThickness = new Thickness(1);
        _logBox.BorderBrush = new SolidColorBrush(Color.FromArgb(32, 128, 128, 128));
        _logBox.Padding = new Thickness(10, 8);

        root.Children.Add(Card(
            "④ 运行诊断与日志",
            "这里只记录卡卡守护自己的动作与异常线索（不采集课堂内容、不联网）。日志位于 data/KakaGuard.log，超过 512KB 自动轮换为 .log.old。",
            ToggleRow("写入运行日志", _swLogging),
            actions,
            _actionHint,
            _logBox));

        // ---------- 页脚说明 ----------
        root.Children.Add(new TextBlock
        {
            Text = "卡卡守护只做进程内运行时加固：不修改宿主安装目录内的文件、不更改主界面布局、不弹窗，与样式注入器及其他组件兼容。设置保存在插件目录 settings.json，修改即时生效。",
            FontSize = 12,
            Opacity = 0.58,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(2, 2, 2, 0)
        });

        return root;
    }

    private static Border StatTile(string label, TextBlock value, string caption)
    {
        var panel = new StackPanel { Spacing = 3 };
        panel.Children.Add(new TextBlock { Text = label, FontSize = 12.5, Opacity = 0.68 });
        value.FontSize = 22;
        value.FontWeight = FontWeight.SemiBold;
        panel.Children.Add(value);
        panel.Children.Add(new TextBlock { Text = caption, FontSize = 11.5, Opacity = 0.52, TextWrapping = TextWrapping.Wrap });
        return new Border
        {
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14, 10, 14, 11),
            Background = new SolidColorBrush(Color.FromArgb(16, 128, 128, 128)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(30, 128, 128, 128)),
            BorderThickness = new Thickness(1),
            Child = panel
        };
    }

    private static Border Card(string title, string subtitle, params Control[] rows)
    {
        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(new TextBlock { Text = title, FontSize = 15, FontWeight = FontWeight.SemiBold });
        if (!string.IsNullOrEmpty(subtitle))
            panel.Children.Add(new TextBlock { Text = subtitle, FontSize = 12, Opacity = 0.68, TextWrapping = TextWrapping.Wrap });
        foreach (var r in rows) panel.Children.Add(r);
        return new Border
        {
            BorderBrush = new SolidColorBrush(Color.FromArgb(36, 128, 128, 128)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(16, 12, 16, 14),
            Child = panel
        };
    }

    private static Grid ToggleRow(string label, ToggleSwitch sw)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 1) };
        var tb = new TextBlock { Text = label, FontSize = 13.5, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
        sw.VerticalAlignment = VerticalAlignment.Center;
        sw.Margin = new Thickness(12, 0, 0, 0);
        Grid.SetColumn(tb, 0); Grid.SetColumn(sw, 1);
        g.Children.Add(tb); g.Children.Add(sw);
        return g;
    }

    private static Grid Row(string label, Control control)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 1) };
        var tb = new TextBlock { Text = label, FontSize = 13.5, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
        control.VerticalAlignment = VerticalAlignment.Center;
        control.Margin = new Thickness(12, 0, 0, 0);
        Grid.SetColumn(tb, 0); Grid.SetColumn(control, 1);
        g.Children.Add(tb); g.Children.Add(control);
        return g;
    }

    private void HookNumberBox(TextBox box)
    {
        box.LostFocus += (_, _) => Apply();
        box.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) Apply();
        };
    }

    private void ToggleChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == ToggleSwitch.IsCheckedProperty) Apply();
    }

    private void LoadFromSettings()
    {
        _loading = true;
        try
        {
            var c = GuardConfig.Current;
            _swEnabled.IsChecked = c.Enabled;
            _swWriteRetry.IsChecked = c.WriteRetry;
            _retryDelayBox.Text = c.RetryDelayMs.ToString();
            _retryCountBox.Text = c.RetryCount.ToString();
            _swPreGc.IsChecked = c.MemoryPreGc;
            _preGcThresholdBox.Text = c.PreGcThresholdMb.ToString();
            _swKeeper.IsChecked = c.BackgroundKeeper;
            _keeperIntervalBox.Text = c.KeeperIntervalSec.ToString();
            _keeperThresholdBox.Text = c.KeeperThresholdMb.ToString();
            _swLogging.IsChecked = c.Logging;
        }
        finally { _loading = false; }
        UpdateHints();
    }

    private void Apply()
    {
        if (_loading) return;
        var c = GuardConfig.Current;
        c.Enabled = _swEnabled.IsChecked == true;
        c.WriteRetry = _swWriteRetry.IsChecked == true;
        c.RetryDelayMs = ParseInt(_retryDelayBox.Text, c.RetryDelayMs, 10, 200);
        c.RetryCount = ParseInt(_retryCountBox.Text, c.RetryCount, 10, 120);
        c.MemoryPreGc = _swPreGc.IsChecked == true;
        c.PreGcThresholdMb = ParseInt(_preGcThresholdBox.Text, c.PreGcThresholdMb, 600, 1800);
        c.BackgroundKeeper = _swKeeper.IsChecked == true;
        c.KeeperIntervalSec = ParseInt(_keeperIntervalBox.Text, c.KeeperIntervalSec, 15, 180);
        c.KeeperThresholdMb = ParseInt(_keeperThresholdBox.Text, c.KeeperThresholdMb, 700, 2200);
        c.Logging = _swLogging.IsChecked == true;
        // 输入越界或非法时，把规范化后的真实值回写到输入框，避免界面显示与实际生效值不一致。
        SetTextIfChanged(_retryDelayBox, c.RetryDelayMs);
        SetTextIfChanged(_retryCountBox, c.RetryCount);
        SetTextIfChanged(_preGcThresholdBox, c.PreGcThresholdMb);
        SetTextIfChanged(_keeperIntervalBox, c.KeeperIntervalSec);
        SetTextIfChanged(_keeperThresholdBox, c.KeeperThresholdMb);
        var saved = GuardConfig.Save();
        _actionHint.Text = saved ? $"设置已保存并立即生效（{DateTime.Now:HH:mm:ss}）。" : "设置保存失败：请检查插件目录写入权限。";
        UpdateHints();
        RefreshStatus();
    }

    private static void SetTextIfChanged(TextBox box, int value)
    {
        var text = value.ToString();
        if (!string.Equals(box.Text, text, StringComparison.Ordinal)) box.Text = text;
    }

    private static int ParseInt(string? text, int fallback, int min, int max)
    {
        return int.TryParse((text ?? "").Trim(), out var v) ? Math.Clamp(v, min, max) : Math.Clamp(fallback, min, max);
    }

    private void UpdateHints()
    {
        var c = GuardConfig.Current;
        _writeHint.Text = $"当前：每 {c.RetryDelayMs}ms 重试一次、最多 {c.RetryCount} 次（最长约 {c.RetryDelayMs * c.RetryCount / 1000.0:0.0} 秒）。";
    }

    private void RefreshStatus()
    {
        try
        {
            var c = GuardConfig.Current;
            var onCount = 0;
            if (c.Enabled) onCount++;
            if (c.Enabled && c.WriteRetry) onCount++;
            if (c.Enabled && c.MemoryPreGc) onCount++;
            if (c.Enabled && c.BackgroundKeeper) onCount++;
            var running = c.Enabled && HostHardening.PatchCount > 0;
            _heroTitle.Text = running ? "守护运行中" : c.Enabled ? "守护待命中" : "守护已暂停";
            _heroDot.Background = running ? OkBrush : new SolidColorBrush(Color.FromArgb(255, 170, 170, 170));
            _heroSub.Text = $"已启用 {onCount} / 4 项可调保护 · 已运行 {FormatUptime(DateTime.Now - HostHardening.StartedAt)}";
            _patchBadge.Text = HostHardening.PatchCount <= 0
                ? "核心补丁未挂载"
                : c.Enabled ? $"核心补丁 {HostHardening.PatchCount} 项已挂载" : $"核心补丁 {HostHardening.PatchCount} 项 · 已暂停";

            if (!c.Enabled) _statWriteValue.Text = "已暂停";
            else if (!c.WriteRetry) _statWriteValue.Text = "已关闭";
            else
            {
                _statWriteValue.Text = HostHardening.Writes == 0
                    ? "待命"
                    : $"{HostHardening.Writes} 次" + (HostHardening.WriteRetries > 0 ? $" · 重试 {HostHardening.WriteRetries}" : "");
                if (HostHardening.WriteFails > 0) _statWriteValue.Text += $" · 回退 {HostHardening.WriteFails}";
            }
            if (!c.Enabled) _statGcValue.Text = "已暂停";
            else if (!c.MemoryPreGc) _statGcValue.Text = "已关闭";
            else _statGcValue.Text = HostHardening.GcRuns == 0
                ? "待命"
                : $"{HostHardening.GcRuns} 次" + (HostHardening.GcSaved > 0 ? $" · 避免重启 {HostHardening.GcSaved}" : "");
            if (!c.Enabled) _statKeeperValue.Text = "已暂停";
            else if (!c.BackgroundKeeper) _statKeeperValue.Text = "已关闭";
            else _statKeeperValue.Text = "运行中 · 每 " + c.KeeperIntervalSec + " 秒";

            var lines = HostHardening.RecentEvents(12);
            var logText = lines.Length == 0 ? "暂无日志。守护动作发生后会显示在这里。" : string.Join(Environment.NewLine, lines);
            if (!string.Equals(_logBox.Text, logText, StringComparison.Ordinal))
            {
                _logBox.Text = logText;
                _logBox.CaretIndex = logText.Length;
            }
        }
        catch { }
    }

    private static string FormatUptime(TimeSpan t)
    {
        if (t < TimeSpan.Zero) t = TimeSpan.Zero;
        return t.TotalHours >= 1
            ? $"{(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00}"
            : $"{t.Minutes:00}:{t.Seconds:00}";
    }
}