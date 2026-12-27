using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Attributes;
using ClassIsland.Core.Enums.SettingsWindow;
using OrbitSchedule.Services;

namespace OrbitSchedule.Views;

/// <summary>
/// 星轨课表 · 统一设置中心（ClassIsland 设置 → 扩展 → 星轨课表）。
/// 所有个性化项集中在一页：分区配色 / 调色盘 / 进度条特效 / 字号与内容开关 / 动画 / 文案。
/// 改动即时生效并自动保存到插件目录 settings.json，不写宿主配置、不弹窗。
/// </summary>
[SettingsPageInfo("cn.kankan.orbitschedule.settings", "星轨课表", SettingsPageCategory.External)]
public class OrbitScheduleSettingsPage : SettingsPageBase
{
    private bool _loading;

    // 配色
    private readonly ComboBox _themeBox = new();
    private readonly ComboBox _colorTargetBox = new();
    private readonly TextBox _partColorBox = new();
    private readonly Border _partColorPreview = new();
    private readonly TextBlock _partColorHint = new();
    private readonly ComboBox _cometStyleBox = new();
    private readonly ComboBox _effectBox = new();
    private readonly ToggleSwitch _swTone = new();
    private readonly ToggleSwitch _swGlow = new();
    private readonly ToggleSwitch _swComet = new();

    // 进度
    private readonly ComboBox _progressBox = new();
    private readonly ToggleSwitch _swRamp = new();
    private readonly ToggleSwitch _swCourseTint = new();
    private readonly TextBox _warnBox = new();
    private readonly TextBox _dangerBox = new();
    private readonly TextBox _calmColorBox = new();
    private readonly TextBox _warnColorBox = new();
    private readonly TextBox _dangerColorBox = new();
    private readonly TextBlock _rampHint = new();
    private readonly TextBox _widgetBox = new();

    // 版式与字号
    private readonly ComboBox _styleBox = new();
    private readonly ComboBox _fontBox = new();
    private readonly ComboBox _pastCountBox = new();
    private readonly ComboBox _futureCountBox = new();
    private readonly ToggleSwitch _swPastLabel = new();
    private readonly ToggleSwitch _swFutureTime = new();
    private readonly ToggleSwitch _swCountdown = new();
    private readonly ToggleSwitch _swMeta = new();
    private readonly ToggleSwitch _swBadge = new();
    private readonly ToggleSwitch _swBreakExpand = new();
    private readonly ComboBox _tomorrowBox = new();
    private readonly ToggleSwitch _swChanged = new();
    private readonly ToggleSwitch _swFadePast = new();
    private readonly TextBox _pastNameSizeBox = new();
    private readonly TextBox _pastLabelSizeBox = new();
    private readonly TextBox _currentTitleSizeBox = new();
    private readonly TextBox _currentValueSizeBox = new();
    private readonly TextBox _currentBadgeSizeBox = new();
    private readonly TextBox _currentMetaSizeBox = new();
    private readonly TextBox _futureNameSizeBox = new();
    private readonly TextBox _futureTimeSizeBox = new();
    private readonly TextBox _remainSizeBox = new();
    private readonly ComboBox _remainStyleBox = new();
    private readonly TextBox _remainTemplateBox = new();
    private readonly TextBlock _layoutHint = new();

    // 动画与文案
    private readonly ComboBox _motionBox = new();
    private readonly Slider _glassSlider = new();
    private readonly TextBlock _glassValue = new();
    private readonly ToggleSwitch _swTrans = new();
    private readonly ToggleSwitch _swSheen = new();
    private readonly TextBox _endCapBox = new();
    private readonly TextBox _startCapBox = new();
    private readonly TextBox _afterBox = new();
    private readonly TextBox _noClassBox = new();
    private readonly TextBlock _capHint = new();
    private readonly TextBlock _afterHint = new();
    private readonly TextBlock _noClassHint = new();

    public OrbitScheduleSettingsPage()
    {
        try
        {
            BeautyConfig.Load();
            Content = BuildUi();
            LoadFromSettings();
            HookApplyOnCommit(
                _warnBox, _dangerBox, _calmColorBox, _warnColorBox, _dangerColorBox, _widgetBox,
                _remainTemplateBox, _endCapBox, _startCapBox, _afterBox, _noClassBox,
                _pastNameSizeBox, _pastLabelSizeBox, _currentTitleSizeBox, _currentValueSizeBox,
                _currentBadgeSizeBox, _currentMetaSizeBox, _futureNameSizeBox, _futureTimeSizeBox, _remainSizeBox);
        }
        catch (Exception ex)
        {
            Content = new TextBlock { Text = "星轨课表设置页加载失败：" + ex.Message, Margin = new Thickness(24), TextWrapping = TextWrapping.Wrap };
        }
    }

    /// <summary>文本框回车或失焦即应用并保存（与下拉框 / 开关保持一致，不用每次都去点底部的应用按钮）。</summary>
    private void HookApplyOnCommit(params TextBox[] boxes)
    {
        foreach (var box in boxes)
        {
            box.LostFocus += (_, _) => Apply();
            box.KeyDown += (_, e) =>
            {
                if (e.Key == Key.Enter)
                {
                    Apply();
                    e.Handled = true;
                }
            };
        }
    }

    private static TextBlock Hint(TextBlock tb)
    {
        tb.FontSize = 12;
        tb.Opacity = 0.62;
        tb.TextWrapping = TextWrapping.Wrap;
        tb.Margin = new Thickness(0, 2, 0, 0);
        return tb;
    }

    private static TextBlock SectionLabel(string text) => new()
    {
        Text = text,
        FontSize = 13.5,
        FontWeight = FontWeight.SemiBold,
        Margin = new Thickness(0, 8, 0, 0)
    };

    private Control BuildUi()
    {
        var root = new StackPanel
        {
            Margin = new Thickness(34, 22, 34, 34),
            Spacing = 14
        };

        root.Children.Add(new TextBlock
        {
            Text = "星轨课表 · 自动读取 ClassIsland 官方档案中的当前课表、明日课表、科目缩写与自定义课间名，适配不同学校作息；配色、进度条、字号、显示开关与课间横向未上课程全部整合在本页，改动即时生效并自动保存，不需要重启 ClassIsland。",
            TextWrapping = TextWrapping.Wrap,
            Opacity = 0.82,
            FontSize = 13
        });

        // ============================================================
        // 1. 配色主题与分区独立配色（含调色盘 / 莫兰迪色系）
        // ============================================================
        _themeBox.MinWidth = 260;
        _themeBox.HorizontalAlignment = HorizontalAlignment.Left;
        foreach (var t in BeautyTheme.All)
        {
            _themeBox.Items.Add(t.Name);
        }

        _themeBox.SelectionChanged += (_, _) =>
        {
            if (!_loading && _themeBox.SelectedIndex >= 0)
            {
                var s0 = BeautyConfig.Current;
                s0.CustomAccent = "";
                s0.ScheduleColor = "";
                s0.ProgressColor = "";
                s0.RemainColor = "";
                s0.WidgetColor = "";
                _partColorBox.Text = "";
                Apply();
                ShowTargetColor();
            }
            else
            {
                Apply();
            }
        };

        _colorTargetBox.MinWidth = 190;
        _colorTargetBox.HorizontalAlignment = HorizontalAlignment.Left;
        _colorTargetBox.Items.Add("① 课表主色（胶囊 / 徽章）");
        _colorTargetBox.Items.Add("② 外圈进度环");
        _colorTargetBox.Items.Add("③ 剩余胶囊与进度");
        _colorTargetBox.Items.Add("④ 快讯 / 冷知识小组件");
        _colorTargetBox.SelectionChanged += (_, _) =>
        {
            if (!_loading)
            {
                ShowTargetColor();
            }
        };

        _partColorBox.Width = 112;
        _partColorBox.MaxLength = 7;
        _partColorBox.Watermark = "#RRGGBB";
        _partColorBox.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                ApplyPartColorFromBox();
                e.Handled = true;
            }
        };
        var colorApply = new Button { Content = "应用该部位颜色", Margin = new Thickness(8, 0, 0, 0) };
        colorApply.Click += (_, _) => ApplyPartColorFromBox();
        var colorClear = new Button { Content = "跟随主题", Margin = new Thickness(8, 0, 0, 0) };
        colorClear.Click += (_, _) =>
        {
            SetPartColor("");
            Apply();
            ShowTargetColor();
        };

        _partColorPreview.Width = 26;
        _partColorPreview.Height = 22;
        _partColorPreview.CornerRadius = new CornerRadius(6);
        _partColorPreview.BorderBrush = new SolidColorBrush(Color.FromArgb(70, 128, 128, 128));
        _partColorPreview.BorderThickness = new Thickness(1);
        _partColorPreview.Margin = new Thickness(10, 0, 0, 0);
        _partColorPreview.VerticalAlignment = VerticalAlignment.Center;

        var colorRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        colorRow.Children.Add(_colorTargetBox);
        colorRow.Children.Add(_partColorBox);
        colorRow.Children.Add(colorApply);
        colorRow.Children.Add(colorClear);
        colorRow.Children.Add(_partColorPreview);
        colorRow.Children.Add(_partColorHint);
        _partColorHint.FontSize = 12;
        _partColorHint.Opacity = 0.62;
        _partColorHint.VerticalAlignment = VerticalAlignment.Center;

        var morandiPanel = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 0) };
        var spectrumPanel = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 0) };
        foreach (var sw in PaletteSwatch.All)
        {
            var btn = MakeSwatch(sw);
            if (sw.Morandi)
            {
                morandiPanel.Children.Add(btn);
            }
            else
            {
                spectrumPanel.Children.Add(btn);
            }
        }

        _cometStyleBox.MinWidth = 200;
        _cometStyleBox.HorizontalAlignment = HorizontalAlignment.Left;
        _cometStyleBox.Items.Add("主题色渐变（默认）");
        _cometStyleBox.Items.Add("彩虹光谱");
        _cometStyleBox.Items.Add("极光");
        _cometStyleBox.Items.Add("鎏金流光");
        _cometStyleBox.SelectionChanged += (_, _) => Apply();

        root.Children.Add(Card(
            "① 配色主题 · 分区独立配色",
            "先选一套整体主题，再给某个部位单独上色：课表、外圈进度环、剩余胶囊、快讯 / 冷知识小组件互不绑定。点下方色块即可给「当前选中部位」上色。",
            Row("整体主题（15 套预设）", _themeBox),
            SectionLabel("分区独立颜色（可分别自定义，不必统一）"),
            colorRow,
            SectionLabel("莫兰迪色系调色盘（低饱和高级灰）"),
            morandiPanel,
            SectionLabel("明快光谱色卡"),
            spectrumPanel,
            SectionLabel("强调色与色系补充"),
            Row("彗星配色风格", _cometStyleBox)));

        // ============================================================
        // 2. 进度条个性化
        // ============================================================
        _effectBox.MinWidth = 230;
        _effectBox.HorizontalAlignment = HorizontalAlignment.Left;
        _effectBox.Items.Add("彗星流光 · 拖尾 + 呼吸彗核");
        _effectBox.Items.Add("雪花飘落 · 沿进度飘落的小雪粒");
        _effectBox.Items.Add("星芒闪烁 · 四角小星随进度闪动");
        _effectBox.Items.Add("纯净光点 · 极简无拖尾");
        _effectBox.SelectionChanged += (_, _) => Apply();

        _progressBox.MinWidth = 220;
        _progressBox.HorizontalAlignment = HorizontalAlignment.Left;
        _progressBox.Items.Add("顺计 · 已进行（默认）");
        _progressBox.Items.Add("倒计 · 还剩");
        _progressBox.SelectionChanged += (_, _) => Apply();
        _swRamp.PropertyChanged += ToggleChanged;
        _swCourseTint.PropertyChanged += ToggleChanged;
        _swGlow.PropertyChanged += ToggleChanged;
        _swComet.PropertyChanged += ToggleChanged;
        _swTone.PropertyChanged += ToggleChanged;

        _warnBox.Width = 58;
        _warnBox.MaxLength = 3;
        _dangerBox.Width = 58;
        _dangerBox.MaxLength = 3;
        _calmColorBox.Width = 92;
        _calmColorBox.MaxLength = 7;
        _calmColorBox.Watermark = "跟随进度环";
        _warnColorBox.Width = 92;
        _warnColorBox.MaxLength = 7;
        _dangerColorBox.Width = 92;
        _dangerColorBox.MaxLength = 7;
        _widgetBox.Width = 58;
        _widgetBox.MaxLength = 2;

        var thresholdRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        thresholdRow.Children.Add(new TextBlock { Text = "变黄 ≤", FontSize = 12.5, Opacity = 0.78, VerticalAlignment = VerticalAlignment.Center });
        thresholdRow.Children.Add(_warnBox);
        thresholdRow.Children.Add(new TextBlock { Text = "分钟    变红 ≤", FontSize = 12.5, Opacity = 0.78, VerticalAlignment = VerticalAlignment.Center });
        thresholdRow.Children.Add(_dangerBox);
        thresholdRow.Children.Add(new TextBlock { Text = "分钟", FontSize = 12.5, Opacity = 0.78, VerticalAlignment = VerticalAlignment.Center });

        var colorRow2 = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        colorRow2.Children.Add(new TextBlock { Text = "充足（可留空）", FontSize = 12.5, Opacity = 0.78, VerticalAlignment = VerticalAlignment.Center });
        colorRow2.Children.Add(_calmColorBox);
        colorRow2.Children.Add(new TextBlock { Text = "将尽", FontSize = 12.5, Opacity = 0.78, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) });
        colorRow2.Children.Add(_warnColorBox);
        colorRow2.Children.Add(new TextBlock { Text = "告急", FontSize = 12.5, Opacity = 0.78, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) });
        colorRow2.Children.Add(_dangerColorBox);

        var rampApply = new Button { Content = "应用阈值与颜色", HorizontalAlignment = HorizontalAlignment.Left };
        rampApply.Click += (_, _) =>
        {
            Apply();
            LoadRampFromSettings();
            UpdateRampHint("已应用并保存");
        };

        var widgetRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var widgetApply = new Button { Content = "应用轮播间隔", HorizontalAlignment = HorizontalAlignment.Left };
        widgetApply.Click += (_, _) =>
        {
            Apply();
            LoadRampFromSettings();
            UpdateRampHint("已应用并保存");
        };
        widgetRow.Children.Add(_widgetBox);
        widgetRow.Children.Add(new TextBlock { Text = "秒（3–20，快讯 / 冷知识轮播用）", FontSize = 12.5, Opacity = 0.72, VerticalAlignment = VerticalAlignment.Center });
        widgetRow.Children.Add(widgetApply);

        root.Children.Add(Card(
            "② 进度条个性化 · 特效与变色",
            "外圈进度环、剩余胶囊底部进度条、两个轮播小组件底部进度条共用这里的特效与方向设置；颜色在「①」里分部位独立设置。",
            Row("进度条特效", _effectBox),
            Row("进度条方向（已进行 / 还剩）", _progressBox),
            ToggleRow("呼吸柔光（关掉后更安静省电）", _swGlow),
            ToggleRow("彗星拖尾（选「彗星流光」特效时生效）", _swComet),
            ToggleRow("进度条按剩余时间变色（距下课 / 距上课阈值）", _swRamp),
            ToggleRow("整条课表同步变色（阈值时变黄 / 变红）", _swCourseTint),
            new TextBlock { Text = "变色阈值（分钟）", FontSize = 13.5 },
            thresholdRow,
            new TextBlock { Text = "进度条 / 课表提醒色（#RRGGBB；「充足」留空时跟随进度环配色）", FontSize = 13.5 },
            colorRow2,
            rampApply,
            Hint(_rampHint),
            new TextBlock { Text = "趣味小组件轮播间隔", FontSize = 13.5, Margin = new Thickness(0, 4, 0, 0) },
            widgetRow));

        // ============================================================
        // 3. 课表内容、显示开关与各部位字号
        // ============================================================
        _styleBox.MinWidth = 200;
        _styleBox.HorizontalAlignment = HorizontalAlignment.Left;
        foreach (var stName in new[] { "经典玻璃胶囊", "极简纯文字", "分段卡片", "霓虹流光" })
        {
            _styleBox.Items.Add(stName);
        }

        _styleBox.SelectionChanged += (_, _) => Apply();

        _fontBox.MinWidth = 160;
        _fontBox.HorizontalAlignment = HorizontalAlignment.Left;
        foreach (var f in new[] { "默认", "圆体", "楷体", "宋体", "等线", "西文" })
        {
            _fontBox.Items.Add(f);
        }

        _fontBox.SelectionChanged += (_, _) => Apply();

        _pastCountBox.Width = 70;
        for (var i = 0; i <= 3; i++) _pastCountBox.Items.Add(i + " 节");
        _futureCountBox.Width = 70;
        for (var i = 0; i <= 4; i++) _futureCountBox.Items.Add(i + " 节");
        _pastCountBox.SelectionChanged += (_, _) => ApplyCountsAndStyle();
        _futureCountBox.SelectionChanged += (_, _) => ApplyCountsAndStyle();

        foreach (var sw in new[] { _swPastLabel, _swFutureTime, _swCountdown, _swMeta, _swBadge, _swBreakExpand, _swChanged, _swFadePast })
        {
            sw.PropertyChanged += ToggleChanged;
        }

        _tomorrowBox.MinWidth = 250;
        _tomorrowBox.HorizontalAlignment = HorizontalAlignment.Left;
        _tomorrowBox.Items.Add("关闭");
        _tomorrowBox.Items.Add("放学后与今日无课时（推荐）");
        _tomorrowBox.Items.Add("仅今日无课时");
        _tomorrowBox.SelectionChanged += (_, _) => Apply();

        var countRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        countRow.Children.Add(new TextBlock { Text = "已上显示", FontSize = 12.5, Opacity = 0.78, VerticalAlignment = VerticalAlignment.Center });
        countRow.Children.Add(_pastCountBox);
        countRow.Children.Add(new TextBlock { Text = "未上显示", FontSize = 12.5, Opacity = 0.78, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) });
        countRow.Children.Add(_futureCountBox);

        ConfigureSizeBox(_pastNameSizeBox);
        ConfigureSizeBox(_pastLabelSizeBox);
        ConfigureSizeBox(_currentTitleSizeBox);
        ConfigureSizeBox(_currentValueSizeBox);
        ConfigureSizeBox(_currentBadgeSizeBox);
        ConfigureSizeBox(_currentMetaSizeBox);
        ConfigureSizeBox(_futureNameSizeBox);
        ConfigureSizeBox(_futureTimeSizeBox);
        ConfigureSizeBox(_remainSizeBox);

        _remainStyleBox.MinWidth = 150;
        _remainStyleBox.HorizontalAlignment = HorizontalAlignment.Left;
        _remainStyleBox.Items.Add("剩{n}节（默认）");
        _remainStyleBox.Items.Add("还有{n}节");
        _remainStyleBox.Items.Add("余{n}节");
        _remainStyleBox.Items.Add("仅 {n} 节");
        _remainStyleBox.Items.Add("自定义模板");
        _remainStyleBox.SelectionChanged += (_, _) => ApplyCountsAndStyle();

        _remainTemplateBox.Width = 150;
        _remainTemplateBox.MaxLength = 10;
        _remainTemplateBox.Watermark = "例如：还剩{n}节";

        var layoutApply = new Button { Content = "应用内容开关、字号与剩余样式", HorizontalAlignment = HorizontalAlignment.Left };
        layoutApply.Click += (_, _) =>
        {
            Apply();
            _layoutHint.Text = "已应用：显示开关、各部位字号、已上 / 未上显示个数与剩余样式已即时生效并保存。";
            LoadLayoutFromSettings();
        };

        var layoutGrid = new WrapPanel { Orientation = Orientation.Horizontal };
        layoutGrid.Children.Add(SizeChip("已上·科目", _pastNameSizeBox));
        layoutGrid.Children.Add(SizeChip("已上·已上小字", _pastLabelSizeBox));
        layoutGrid.Children.Add(SizeChip("进行中·科目", _currentTitleSizeBox));
        layoutGrid.Children.Add(SizeChip("进行中·倒计时", _currentValueSizeBox));
        layoutGrid.Children.Add(SizeChip("进行中·徽章首字", _currentBadgeSizeBox));
        layoutGrid.Children.Add(SizeChip("进行中·底部信息", _currentMetaSizeBox));
        layoutGrid.Children.Add(SizeChip("未上·科目", _futureNameSizeBox));
        layoutGrid.Children.Add(SizeChip("未上·时间点", _futureTimeSizeBox));
        layoutGrid.Children.Add(SizeChip("剩余·文字", _remainSizeBox));

        var remainRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        remainRow.Children.Add(new TextBlock { Text = "剩余样式", FontSize = 12.5, Opacity = 0.78, VerticalAlignment = VerticalAlignment.Center });
        remainRow.Children.Add(_remainStyleBox);
        remainRow.Children.Add(new TextBlock { Text = "模板", FontSize = 12.5, Opacity = 0.78, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) });
        remainRow.Children.Add(_remainTemplateBox);
        remainRow.Children.Add(new TextBlock { Text = "{n} 代表剩余节数", FontSize = 12, Opacity = 0.58, VerticalAlignment = VerticalAlignment.Center });

        root.Children.Add(Card(
            "③ 课表内容 · 显示开关 · 各部位独立字号",
            "字体、大小与显示开关按「已上 / 正在进行 / 未上 / 后部」四段分开设置。课表内容完全跟随官方档案：科目简称优先用官方 Initial，课间名优先用时间表自定义名称；明日课表在放学后 / 无课时显示在右侧，不会占额外位置。数字为像素字号，每项有各自的安全范围（7–30 之间，越界自动收敛）；留空或非法会自动保持原值。课间横向展开的未上课程也会按「未上·科目」字号同比缩放，格数多时自动收敛避免溢出。",
            Row("课表外观样式", _styleBox),
            Hint(new TextBlock { Text = "经典玻璃：透明外框 + 居中玻璃胶囊｜极简纯文字：去掉胶囊与分隔，只保留清爽大字｜分段卡片：已上 / 当前 / 未上三段各自成卡片｜霓虹流光：主色柔光描边，透明底更醒目。", FontSize = 12, Opacity = 0.62, TextWrapping = TextWrapping.Wrap }),
            Row("课表字体", _fontBox),
            SectionLabel("显示开关"),
            countRow,
            ToggleRow("已上：显示「已上」小字", _swPastLabel),
            ToggleRow("未上：显示上课时间点（如 08:00）", _swFutureTime),
            ToggleRow("正在进行：显示倒计时 / 距上课时间", _swCountdown),
            ToggleRow("正在进行：显示底部元信息（第几节 · 起止时间 · 距下课）", _swMeta),
            ToggleRow("正在进行：显示科目首字圆徽章", _swBadge),
            ToggleRow("课间：在课表内横向展开今日未上课程（不弹浮层、不遮挡课件；关闭后只保留紧凑条）", _swBreakExpand),
            ToggleRow("按场景自动配色（大课间 / 午休 / 晚饭 / 准备 / 放学自动换语义色；关闭后统一使用课表主色）", _swTone),
            Row("明日课表预告（放学后 / 今日无课时显示在右侧）", _tomorrowBox),
            ToggleRow("调课高亮（临时换课节显示金色「调课」标记，并写入中央提示）", _swChanged),
            ToggleRow("已上课程淡化显示（关闭后已上课程也保持清晰亮度）", _swFadePast),
            SectionLabel("各部位字号（独立设置，像素）"),
            layoutGrid,
            SectionLabel("后部「剩余 N 节」样式"),
            remainRow,
            layoutApply,
            Hint(_layoutHint)));

        // ============================================================
        // 4. 动画与玻璃质感
        // ============================================================
        _motionBox.MinWidth = 260;
        _motionBox.HorizontalAlignment = HorizontalAlignment.Left;
        _motionBox.Items.Add("自动 · 跟随屏幕刷新（最高 120fps，推荐）");
        _motionBox.Items.Add("高帧 · 锁定 60fps");
        _motionBox.Items.Add("均衡 · 锁定 30fps");
        _motionBox.Items.Add("省电 · 锁定 15fps（最省 CPU）");
        _motionBox.SelectionChanged += (_, _) => Apply();

        _glassSlider.Minimum = 40;
        _glassSlider.Maximum = 160;
        _glassSlider.TickFrequency = 10;
        _glassSlider.IsSnapToTickEnabled = true;
        _glassSlider.Width = 240;
        _glassSlider.VerticalAlignment = VerticalAlignment.Center;
        _glassSlider.PropertyChanged += (_, e) =>
        {
            if (e.Property == Slider.ValueProperty)
            {
                _glassValue.Text = (int)Math.Round(_glassSlider.Value) + "%";
                Apply();
            }
        };
        _glassValue.VerticalAlignment = VerticalAlignment.Center;
        _glassValue.MinWidth = 46;
        var glassRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        glassRow.Children.Add(new TextBlock { Text = "更淡", Opacity = 0.65, FontSize = 12, VerticalAlignment = VerticalAlignment.Center });
        glassRow.Children.Add(_glassSlider);
        glassRow.Children.Add(new TextBlock { Text = "更亮", Opacity = 0.65, FontSize = 12, VerticalAlignment = VerticalAlignment.Center });
        glassRow.Children.Add(_glassValue);

        _swTrans.PropertyChanged += ToggleChanged;
        _swSheen.PropertyChanged += ToggleChanged;

        root.Children.Add(Card(
            "④ 动画与玻璃质感 · 高帧流畅",
            "外圈彗星、呼吸柔光、进度流光、换课滑动与小组件切换统一由显示器 vsync 驱动，按「动画帧率」输出高帧画面；静态时完全休眠，长时间挂机也不拖慢 ClassIsland。",
            Row("动画帧率", _motionBox),
            Row("玻璃高光与描边强度", glassRow),
            ToggleRow("换课时镜面流光（玻璃高光轻扫）", _swSheen),
            ToggleRow("换课时向左滑动过渡", _swTrans)));

        // ============================================================
        // 5. 文案
        // ============================================================
        _endCapBox.Width = 92;
        _endCapBox.MaxLength = 5;
        _endCapBox.Watermark = "距下课";
        _startCapBox.Width = 92;
        _startCapBox.MaxLength = 5;
        _startCapBox.Watermark = "距上课";
        var capApply = new Button { Content = "应用", Margin = new Thickness(8, 0, 0, 0) };
        capApply.Click += (_, _) =>
        {
            var s = BeautyConfig.Current;
            s.EndCapText = _endCapBox.Text ?? "";
            s.StartCapText = _startCapBox.Text ?? "";
            Apply();
            _endCapBox.Text = s.EndCapText;
            _startCapBox.Text = s.StartCapText;
            _capHint.Text = "文案已更新：上课显示「" + s.EndCapText + "」，课间 / 准备显示「" + s.StartCapText + "」";
        };
        var capRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        capRow.Children.Add(new TextBlock { Text = "距下课文案", FontSize = 12.5, Opacity = 0.75, VerticalAlignment = VerticalAlignment.Center });
        capRow.Children.Add(_endCapBox);
        capRow.Children.Add(new TextBlock { Text = "距上课文案", FontSize = 12.5, Opacity = 0.75, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) });
        capRow.Children.Add(_startCapBox);
        capRow.Children.Add(capApply);

        _afterBox.Width = 150;
        _afterBox.MaxLength = 12;
        _afterBox.Watermark = "辛苦了";
        var afterApply = new Button { Content = "应用", Margin = new Thickness(8, 0, 0, 0) };
        afterApply.Click += (_, _) =>
        {
            BeautyConfig.Current.AfterSchoolText = _afterBox.Text ?? "";
            Apply();
            _afterBox.Text = BeautyConfig.Current.AfterSchoolText;
            _afterHint.Text = "放学后会显示「" + BeautyConfig.Current.AfterSchoolText + "」";
        };
        _afterHint.FontSize = 12;
        _afterHint.Opacity = 0.62;
        _afterHint.Margin = new Thickness(10, 0, 0, 0);
        _afterHint.VerticalAlignment = VerticalAlignment.Center;
        var afterRow = new StackPanel { Orientation = Orientation.Horizontal };
        afterRow.Children.Add(_afterBox);
        afterRow.Children.Add(afterApply);

        _noClassBox.Width = 190;
        _noClassBox.MaxLength = 14;
        _noClassBox.Watermark = "留空使用默认寄语";
        var noClassApply = new Button { Content = "应用", Margin = new Thickness(8, 0, 0, 0) };
        noClassApply.Click += (_, _) =>
        {
            BeautyConfig.Current.NoClassText = _noClassBox.Text ?? "";
            Apply();
            _noClassBox.Text = BeautyConfig.Current.NoClassText;
            _noClassHint.Text = string.IsNullOrEmpty(BeautyConfig.Current.NoClassText)
                ? "当前使用默认无课日寄语"
                : "无课日会显示「" + BeautyConfig.Current.NoClassText + "」";
        };
        var noClassRow = new StackPanel { Orientation = Orientation.Horizontal };
        noClassRow.Children.Add(_noClassBox);
        noClassRow.Children.Add(noClassApply);

        root.Children.Add(Card(
            "⑤ 个性化文案",
            "全部留空会自动退回默认文案；自定义过长会自动截断，保证单行不溢出。",
            new TextBlock { Text = "倒计时文案（最多 5 字）", FontSize = 13.5 },
            capRow,
            Hint(_capHint),
            new TextBlock { Text = "放学寄语（最多 12 字）", FontSize = 13.5, Margin = new Thickness(0, 4, 0, 0) },
            afterRow,
            Hint(_afterHint),
            new TextBlock { Text = "无课日寄语（最多 14 字）", FontSize = 13.5, Margin = new Thickness(0, 4, 0, 0) },
            noClassRow,
            Hint(_noClassHint)));

        // ============================================================
        // 6. 重置与关于
        // ============================================================
        var reset = new Button
        {
            Content = "恢复默认外观与内容设置",
            HorizontalAlignment = HorizontalAlignment.Left
        };
        reset.Click += (_, _) =>
        {
            BeautyConfig.Reset();
            LoadFromSettings();
        };
        var footer = new StackPanel { Spacing = 8, Margin = new Thickness(0, 4, 0, 0) };
        footer.Children.Add(reset);
        footer.Children.Add(new TextBlock
        {
            Text = "星轨课表 · 设置保存在插件目录的 settings.json；主界面布局请在 ClassIsland 的组件设置中管理「星轨课表」（始终固定 480×46 单行）。课间横向展开未上课程只使用 480×46 组件自身区域，不创建浮层、不遮挡课件，也不会隐藏或挤占其他插件小组件。本插件不修改宿主样式、不弹窗。",
            FontSize = 12,
            Opacity = 0.6,
            TextWrapping = TextWrapping.Wrap
        });
        root.Children.Add(footer);

        return new ScrollViewer
        {
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            Content = root
        };
    }

    private Button MakeSwatch(PaletteSwatch sw)
    {
        var color = BeautyPaint.TryParseHexColor(sw.Hex, out var c) ? c : Colors.Gray;
        var btn = new Button
        {
            Content = "",
            Width = 28,
            Height = 24,
            Padding = new Thickness(0),
            Margin = new Thickness(0, 0, 5, 5),
            Background = new SolidColorBrush(color),
            BorderBrush = new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)),
            BorderThickness = new Thickness(1)
        };
        ToolTip.SetTip(btn, sw.Name + "  " + sw.Hex + "（点击给当前选中部位上色）");
        btn.Click += (_, _) =>
        {
            _partColorBox.Text = sw.Hex;
            ApplyPartColorFromBox();
        };
        return btn;
    }

    private static void ConfigureSizeBox(TextBox box)
    {
        box.Width = 52;
        box.MaxLength = 4;
        box.HorizontalAlignment = HorizontalAlignment.Left;
    }

    private static Control SizeChip(string label, TextBox box)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, Margin = new Thickness(0, 2, 16, 2) };
        p.Children.Add(new TextBlock { Text = label, FontSize = 12.5, Opacity = 0.78, VerticalAlignment = VerticalAlignment.Center });
        p.Children.Add(box);
        return p;
    }

    private int SelectedTarget() => Math.Clamp(_colorTargetBox.SelectedIndex, 0, 3);

    private void SetPartColor(string hex)
    {
        var s = BeautyConfig.Current;
        switch (SelectedTarget())
        {
            case 0: s.ScheduleColor = hex; break;
            case 1: s.ProgressColor = hex; break;
            case 2: s.RemainColor = hex; break;
            default: s.WidgetColor = hex; break;
        }
    }

    private string GetPartColor()
    {
        var s = BeautyConfig.Current;
        return SelectedTarget() switch
        {
            0 => s.ScheduleColor,
            1 => s.ProgressColor,
            2 => s.RemainColor,
            _ => s.WidgetColor
        };
    }

    private void ApplyPartColorFromBox()
    {
        var text = (_partColorBox.Text ?? "").Trim();
        if (text.Length == 0)
        {
            SetPartColor("");
            Apply();
            ShowTargetColor();
            _partColorHint.Text = "已清空，该部位跟随主题色";
            return;
        }

        if (!BeautyPaint.TryParseHexColor(text, out var c))
        {
            _partColorHint.Text = "格式不对：请输入 #RRGGBB，例如 #A7C7C0";
            return;
        }

        var hexText = $"#{c.R:X2}{c.G:X2}{c.B:X2}";
        SetPartColor(hexText);
        Apply();
        ShowTargetColor();
        _partColorHint.Text = "已应用 " + hexText;
    }

    private void ShowTargetColor()
    {
        var hex = GetPartColor();
        var resolved = SelectedTarget() switch
        {
            0 => BeautyConfig.ResolveScheduleColor(),
            1 => BeautyConfig.ResolveProgressColor(),
            2 => BeautyConfig.ResolveRemainColor(),
            _ => BeautyConfig.ResolveWidgetColor()
        };
        _partColorPreview.Background = new SolidColorBrush(resolved);
        if (!_loading)
        {
            _partColorBox.Text = hex;
        }

        var resolvedHex = $"#{resolved.R:X2}{resolved.G:X2}{resolved.B:X2}";
        _partColorHint.Text = string.IsNullOrEmpty(hex)
            ? "当前跟随主题 · " + resolvedHex
            : "已独立设置 · " + resolvedHex;
    }

    private void ToggleChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == ToggleSwitch.IsCheckedProperty)
        {
            Apply();
        }
    }

    private static Border Card(string title, string subtitle, params Control[] rows)
    {
        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(new TextBlock { Text = title, FontSize = 15, FontWeight = FontWeight.SemiBold });
        if (!string.IsNullOrEmpty(subtitle))
        {
            panel.Children.Add(new TextBlock { Text = subtitle, FontSize = 12, Opacity = 0.68, TextWrapping = TextWrapping.Wrap });
        }

        foreach (var r in rows)
        {
            panel.Children.Add(r);
        }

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
        var g = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            Margin = new Thickness(0, 1)
        };
        var tb = new TextBlock
        {
            Text = label,
            FontSize = 13.5,
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap
        };
        sw.VerticalAlignment = VerticalAlignment.Center;
        sw.Margin = new Thickness(12, 0, 0, 0);
        Grid.SetColumn(tb, 0);
        Grid.SetColumn(sw, 1);
        g.Children.Add(tb);
        g.Children.Add(sw);
        return g;
    }

    private static Grid Row(string label, Control control)
    {
        var g = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            Margin = new Thickness(0, 1)
        };
        var tb = new TextBlock
        {
            Text = label,
            FontSize = 13.5,
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap
        };
        control.VerticalAlignment = VerticalAlignment.Center;
        control.Margin = new Thickness(12, 0, 0, 0);
        Grid.SetColumn(tb, 0);
        Grid.SetColumn(control, 1);
        g.Children.Add(tb);
        g.Children.Add(control);
        return g;
    }

    private void LoadFromSettings()
    {
        _loading = true;
        try
        {
            var s = BeautyConfig.Current;
            var themeIdx = 0;
            for (var i = 0; i < BeautyTheme.All.Length; i++)
            {
                if (string.Equals(BeautyTheme.All[i].Id, s.Theme, StringComparison.OrdinalIgnoreCase))
                {
                    themeIdx = i;
                    break;
                }
            }

            _themeBox.SelectedIndex = themeIdx;
            _colorTargetBox.SelectedIndex = 0;
            _swTone.IsChecked = s.ScheduleTone;
            _swGlow.IsChecked = s.Glow;
            _swComet.IsChecked = s.Comet;
            _swTrans.IsChecked = s.Trans;
            _swSheen.IsChecked = s.Sheen;
            _cometStyleBox.SelectedIndex = Math.Clamp(s.CometStyle, 0, 3);
            _effectBox.SelectedIndex = Math.Clamp(s.ProgressEffect, 0, 3);
            LoadRampFromSettings();
            LoadLayoutFromSettings();
            LoadAnimationFromSettings();
            _endCapBox.Text = s.EndCapText;
            _startCapBox.Text = s.StartCapText;
            _capHint.Text = "当前文案：上课显示「" + s.EndCapText + "」，课间 / 准备显示「" + s.StartCapText + "」";
            _afterBox.Text = s.AfterSchoolText;
            _afterHint.Text = "放学后会显示「" + s.AfterSchoolText + "」";
            _noClassBox.Text = s.NoClassText;
            _noClassHint.Text = string.IsNullOrEmpty(s.NoClassText)
                ? "当前使用默认无课日寄语"
                : "无课日会显示「" + s.NoClassText + "」";
            ShowTargetColor();
        }
        catch
        {
            // 忽略
        }
        finally
        {
            _loading = false;
            UpdateRampHint();
        }
    }

    /// <summary>刷新进度条变色 / 轮播间隔的实时摘要；prefix 为空时显示当前生效值，点按钮后显示“已应用并保存”。</summary>
    private void UpdateRampHint(string prefix = "")
    {
        var s = BeautyConfig.Current;
        var head = string.IsNullOrEmpty(prefix) ? "当前生效：" : prefix + "：";
        _rampHint.Text = $"{head}剩余 ≤ {s.WarnMinutes} 分钟变黄，≤ {s.DangerMinutes} 分钟变红"
            + (s.RampEnabled ? "" : "（变色当前关闭）")
            + $"；快讯 / 冷知识每 {s.WidgetSeconds} 秒轮播。";
    }

    private void LoadRampFromSettings()
    {
        var s = BeautyConfig.Current;
        _swTone.IsChecked = s.ScheduleTone;
        _progressBox.SelectedIndex = Math.Clamp(s.ProgressMode, 0, 1);
        _swRamp.IsChecked = s.RampEnabled;
        _swCourseTint.IsChecked = s.CourseTint;
        _warnBox.Text = s.WarnMinutes.ToString();
        _dangerBox.Text = s.DangerMinutes.ToString();
        _calmColorBox.Text = s.RampCalmColor;
        _warnColorBox.Text = s.RampWarnColor;
        _dangerColorBox.Text = s.RampDangerColor;
        _widgetBox.Text = s.WidgetSeconds.ToString();
    }

    private void LoadAnimationFromSettings()
    {
        var s = BeautyConfig.Current;
        _motionBox.SelectedIndex = Math.Clamp(s.Motion, 0, 3);
        _glassSlider.Value = Math.Clamp(s.Glass, 40, 160);
        _glassValue.Text = Math.Clamp(s.Glass, 40, 160) + "%";
    }

    private void LoadLayoutFromSettings()
    {
        var s = BeautyConfig.Current;
        _styleBox.SelectedIndex = Math.Clamp(s.ScheduleStyle, 0, 3);
        _fontBox.SelectedIndex = Math.Max(0, new[] { "默认", "圆体", "楷体", "宋体", "等线", "西文" }.ToList().IndexOf(s.FontFamily));
        _pastCountBox.SelectedIndex = Math.Clamp(s.PastCount, 0, 3);
        _futureCountBox.SelectedIndex = Math.Clamp(s.FutureCount, 0, 4);
        _swPastLabel.IsChecked = s.ShowPastLabel;
        _swFutureTime.IsChecked = s.ShowFutureTime;
        _swCountdown.IsChecked = s.ShowCountdown;
        _swMeta.IsChecked = s.ShowCurrentMeta;
        _swBadge.IsChecked = s.ShowBadge;
        _swBreakExpand.IsChecked = s.BreakExpand;
        _tomorrowBox.SelectedIndex = Math.Clamp(s.TomorrowMode, 0, 2);
        _swChanged.IsChecked = s.HighlightChanged;
        _swFadePast.IsChecked = s.FadePast;
        _pastNameSizeBox.Text = s.PastNameSize.ToString("0.#");
        _pastLabelSizeBox.Text = s.PastLabelSize.ToString("0.#");
        _currentTitleSizeBox.Text = s.CurrentTitleSize.ToString("0.#");
        _currentValueSizeBox.Text = s.CurrentValueSize.ToString("0.#");
        _currentBadgeSizeBox.Text = s.CurrentBadgeSize.ToString("0.#");
        _currentMetaSizeBox.Text = s.CurrentMetaSize.ToString("0.#");
        _futureNameSizeBox.Text = s.FutureNameSize.ToString("0.#");
        _futureTimeSizeBox.Text = s.FutureTimeSize.ToString("0.#");
        _remainSizeBox.Text = s.RemainTextSize.ToString("0.#");
        _remainStyleBox.SelectedIndex = Math.Clamp(s.RemainStyle, 0, 4);
        _remainTemplateBox.Text = s.RemainTemplate;
    }

    private static int ParseInt(string? text, int fallback) =>
        int.TryParse((text ?? "").Trim(), out var v) ? v : fallback;

    private static double ParseDouble(string? text, double fallback) =>
        double.TryParse((text ?? "").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && double.IsFinite(v) ? v : fallback;

    private static string ParseHex(string? text, string fallback) =>
        BeautyPaint.TryParseHexColor(text, out _) ? (text ?? "").Trim().ToUpperInvariant() : fallback;

    private void ApplyCountsAndStyle()
    {
        if (_loading)
        {
            return;
        }

        var s = BeautyConfig.Current;
        s.PastCount = Math.Clamp(_pastCountBox.SelectedIndex, 0, 3);
        s.FutureCount = Math.Clamp(_futureCountBox.SelectedIndex, 0, 4);
        var idx = Math.Clamp(_remainStyleBox.SelectedIndex, 0, 4);
        s.RemainStyle = idx;
        var template = (_remainTemplateBox.Text ?? "").Trim();
        if (template.Length > 0 && template.Contains("{n}"))
        {
            s.RemainTemplate = template;
        }

        BeautyConfig.NotifyChanged();
        // 归一化后的真实生效模板回填输入框（例如超长被安全裁短、缺少 {n} 回退默认），避免界面显示与实际不符
        _remainTemplateBox.Text = s.RemainTemplate;
    }

    private void ApplyLayoutSizes()
    {
        var s = BeautyConfig.Current;
        s.PastNameSize = ParseDouble(_pastNameSizeBox.Text, s.PastNameSize);
        s.PastLabelSize = ParseDouble(_pastLabelSizeBox.Text, s.PastLabelSize);
        s.CurrentTitleSize = ParseDouble(_currentTitleSizeBox.Text, s.CurrentTitleSize);
        s.CurrentValueSize = ParseDouble(_currentValueSizeBox.Text, s.CurrentValueSize);
        s.CurrentBadgeSize = ParseDouble(_currentBadgeSizeBox.Text, s.CurrentBadgeSize);
        s.CurrentMetaSize = ParseDouble(_currentMetaSizeBox.Text, s.CurrentMetaSize);
        s.FutureNameSize = ParseDouble(_futureNameSizeBox.Text, s.FutureNameSize);
        s.FutureTimeSize = ParseDouble(_futureTimeSizeBox.Text, s.FutureTimeSize);
        s.RemainTextSize = ParseDouble(_remainSizeBox.Text, s.RemainTextSize);
    }

    private void Apply()
    {
        if (_loading)
        {
            return;
        }

        try
        {
            var s = BeautyConfig.Current;
            var ti = Math.Clamp(_themeBox.SelectedIndex, 0, BeautyTheme.All.Length - 1);
            s.Theme = BeautyTheme.All[ti].Id;
            s.Motion = Math.Clamp(_motionBox.SelectedIndex, 0, 3);
            s.Glass = (int)Math.Round(Math.Clamp(_glassSlider.Value, 40, 160));
            s.ScheduleTone = _swTone.IsChecked == true;
            s.Glow = _swGlow.IsChecked == true;
            s.Comet = _swComet.IsChecked == true;
            s.Trans = _swTrans.IsChecked == true;
            s.Sheen = _swSheen.IsChecked == true;
            s.CometStyle = Math.Clamp(_cometStyleBox.SelectedIndex, 0, 3);
            s.ProgressEffect = Math.Clamp(_effectBox.SelectedIndex, 0, 3);
            s.ProgressMode = Math.Clamp(_progressBox.SelectedIndex, 0, 1);
            s.RampEnabled = _swRamp.IsChecked == true;
            s.CourseTint = _swCourseTint.IsChecked == true;
            var warn = Math.Clamp(ParseInt(_warnBox.Text, s.WarnMinutes), 1, 120);
            s.WarnMinutes = warn;
            s.DangerMinutes = Math.Clamp(ParseInt(_dangerBox.Text, s.DangerMinutes), 1, warn);
            var calmText = (_calmColorBox.Text ?? "").Trim();
            s.RampCalmColor = calmText.Length == 0 ? "" : ParseHex(calmText, s.RampCalmColor);
            s.RampWarnColor = ParseHex(_warnColorBox.Text, s.RampWarnColor);
            s.RampDangerColor = ParseHex(_dangerColorBox.Text, s.RampDangerColor);
            s.WidgetSeconds = Math.Clamp(ParseInt(_widgetBox.Text, s.WidgetSeconds), 3, 20);

            // 课表外观样式
            s.ScheduleStyle = Math.Clamp(_styleBox.SelectedIndex, 0, 3);

            // 内容开关、字体、显示个数、字号与剩余样式
            var fontNames = new[] { "默认", "圆体", "楷体", "宋体", "等线", "西文" };
            s.FontFamily = fontNames[Math.Clamp(_fontBox.SelectedIndex, 0, fontNames.Length - 1)];
            s.PastCount = Math.Clamp(_pastCountBox.SelectedIndex, 0, 3);
            s.FutureCount = Math.Clamp(_futureCountBox.SelectedIndex, 0, 4);
            s.ShowPastLabel = _swPastLabel.IsChecked == true;
            s.ShowFutureTime = _swFutureTime.IsChecked == true;
            s.ShowCountdown = _swCountdown.IsChecked == true;
            s.ShowCurrentMeta = _swMeta.IsChecked == true;
            s.ShowBadge = _swBadge.IsChecked == true;
            s.BreakExpand = _swBreakExpand.IsChecked == true;
            s.TomorrowMode = Math.Clamp(_tomorrowBox.SelectedIndex, 0, 2);
            s.HighlightChanged = _swChanged.IsChecked == true;
            s.FadePast = _swFadePast.IsChecked == true;
            ApplyLayoutSizes();
            var ridx = Math.Clamp(_remainStyleBox.SelectedIndex, 0, 4);
            s.RemainStyle = ridx;
            var tpl = (_remainTemplateBox.Text ?? "").Trim();
            if (tpl.Length > 0 && tpl.Contains("{n}"))
            {
                s.RemainTemplate = tpl;
            }

            BeautyConfig.NotifyChanged();
            // 回填规范化后的真实生效值，避免输入越界 / 非法时界面显示与保存值不一致
            _remainTemplateBox.Text = s.RemainTemplate;
            _glassValue.Text = s.Glass + "%";
            _warnBox.Text = s.WarnMinutes.ToString();
            _dangerBox.Text = s.DangerMinutes.ToString();
            _calmColorBox.Text = s.RampCalmColor;
            _warnColorBox.Text = s.RampWarnColor;
            _dangerColorBox.Text = s.RampDangerColor;
            _widgetBox.Text = s.WidgetSeconds.ToString();
            _endCapBox.Text = s.EndCapText;
            _startCapBox.Text = s.StartCapText;
            _afterBox.Text = s.AfterSchoolText;
            _noClassBox.Text = s.NoClassText;
            _pastNameSizeBox.Text = s.PastNameSize.ToString("0.#");
            _pastLabelSizeBox.Text = s.PastLabelSize.ToString("0.#");
            _currentTitleSizeBox.Text = s.CurrentTitleSize.ToString("0.#");
            _currentValueSizeBox.Text = s.CurrentValueSize.ToString("0.#");
            _currentBadgeSizeBox.Text = s.CurrentBadgeSize.ToString("0.#");
            _currentMetaSizeBox.Text = s.CurrentMetaSize.ToString("0.#");
            _futureNameSizeBox.Text = s.FutureNameSize.ToString("0.#");
            _futureTimeSizeBox.Text = s.FutureTimeSize.ToString("0.#");
            _remainSizeBox.Text = s.RemainTextSize.ToString("0.#");
            _capHint.Text = "当前文案：上课显示「" + s.EndCapText + "」，课间 / 准备显示「" + s.StartCapText + "」";
            _afterHint.Text = "放学后会显示「" + s.AfterSchoolText + "」";
            _noClassHint.Text = string.IsNullOrEmpty(s.NoClassText)
                ? "当前使用默认无课日寄语"
                : "无课日会显示「" + s.NoClassText + "」";
            UpdateRampHint();
        }
        catch
        {
            // 忽略
        }
    }
}