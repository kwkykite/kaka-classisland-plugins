using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ClassIsland.Core.Abstractions.Controls;
using OrbitSchedule.Services;

namespace OrbitSchedule.Controls;

/// <summary>
/// 星轨课表（公开发行 1.0.0.0 · Apple 美学 · 480×46 单行 · 外圈进度环 + 状态语义色）：
/// 一次显示「已上 + 当前 + 未上 + 剩余」四段：显示个数、字体、9 处字号、显示开关与 4 种外观样式均可在设置中独立调整；
/// 课表内容只读 ClassIsland 官方档案（当前课表 / 明日课表 / 科目 Initial / 自定义课间名），不写死学校作息；
/// 课间在 480×46 胶囊内原位横向展开今日未上课程（可关闭），不弹浮层、不遮挡课件、不挤占其他插件小组件；
/// 外圈进度环走一点是一点、沿弧长渐变，支持彗星流光 / 雪花 / 星芒 / 纯净光点与顺计 / 倒计、剩余时间阈值变色；
/// 放学后 / 今日无课可预告明日课表；跨天时自动刷新日期章与无课寄语；所有动画由显示器 vsync 驱动，静态时零重绘。
/// </summary>
public class OrbitScheduleControl : Control
{
    public const double ControlWidth = 480;
    public const double ControlHeight = 46;

    // 深海玻璃胶囊：同尺寸内向内收 2px，让外圈流光进度环完整贴合边缘
    private const double CapX = 2.0;
    private const double CapY = 2.0;
    private const double CapW = 476.0;
    private const double CapH = 42.0;
    private const double Radius = 21.0;

    // 单行紧凑模式：已上 0–3 节 + 当前主胶囊 + 未上 0–4 节 + 结尾「还剩几节」小胶囊（个数可在设置页调整）
    private const int MaxLeftCount = 3;
    private const int MaxRightCount = 4;
    private const double LeftStart = 9.0;
    private const double LeftZoneEnd = 98.0;
    private const double DividerLeftX = 102.5;
    private const double CenterX = 107.0;
    private const double CenterW = 216.0;
    private const double CenterY = 3.5;
    private const double CenterH = 39.0;
    private const double CenterR = 19.5;
    private const double DividerRightX = 326.5;
    private const double RightStart = 330.5;
    private const double RightZoneRight = 412.5;
    private const double RightZoneRightWide = 471.0; // 无「剩余节数」胶囊时（今日无课）明日预告可用的右侧宽度
    private const double BadgeCx = 126.0;
    private const double BadgeCy = 23.0;
    private const double BadgeR = 14.0;
    private const double CenterTextX = 148.0;
    private const double CenterRight = 316.0;
    private const double Row1CenterY = 14.7;
    private const double MetaCenterY = 35.2;
    private const double RemainX = 416.5;
    private const double RemainY = 7.0;
    private const double RemainW = 56.5;
    private const double RemainH = 32.0;
    private const double RemainR = 13.0;
    private const long RemainPulseMs = 680;

    // 课间横向展开未上课程：在 480×46 胶囊内原位展开成单行，不弹下方浮层、不遮挡课件
    private const double ExpandMs = 340;
    private const double CollapseMs = 240;
    private const double RailHeaderRight = 126;
    private const double RailDividerX = 132.5;
    private const double RailX = 140;
    private const double RailW = 328;
    private const double RailCellY = 5;
    private const double RailCellH = 36;
    private const double RailCellR = 12.5;

    private const long TransMs = 580;
    private const int SheenMs = 980;

    // 外圈彗星进度轨道：贴着 21px 胶囊边缘绕行一周（4px 主弧 + 柔光）
    private const double OrbitX = 2.6;
    private const double OrbitY = 2.6;
    private const double OrbitW = 474.8;
    private const double OrbitH = 40.8;
    private const double OrbitR = 20.4;
    private const double OrbitArc = Math.PI * OrbitR / 2;

    private static readonly Geometry TopBand =
        BeautyPaint.BuildTopBand(new Rect(CapX, CapY, CapW, CapH), Radius, 0.42);

    private static readonly IPen MinimalTrackPen = new Pen(new SolidColorBrush(Color.FromArgb(38, 255, 255, 255)), 2.0)
    {
        LineCap = PenLineCap.Round
    };

    private static readonly IPen OrbitTrackPen = new Pen(new SolidColorBrush(Color.FromArgb(46, 255, 255, 255)), 2.4)
    {
        LineCap = PenLineCap.Round,
        LineJoin = PenLineJoin.Round
    };

    private static readonly IPen ZoneDividerPen = new Pen(new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
        GradientStops =
        {
            new GradientStop(Color.FromArgb(0, 255, 255, 255), 0.0),
            new GradientStop(Color.FromArgb(44, 255, 255, 255), 0.5),
            new GradientStop(Color.FromArgb(0, 255, 255, 255), 1.0)
        }
    }, 0.8)
    {
        LineCap = PenLineCap.Round
    };

    private static readonly IPen TopGlintPen = new Pen(new SolidColorBrush(Color.FromArgb(44, 255, 255, 255)), 0.7)
    {
        LineCap = PenLineCap.Round
    };

    private static readonly IBrush LabelBrush = new SolidColorBrush(Color.FromArgb(206, 255, 255, 255));

    // 换课镜面流光：斜向柔白高光带，只在换课瞬间短暂出现
    private static readonly IBrush SheenBrush = new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 0.5, RelativeUnit.Relative),
        EndPoint = new RelativePoint(1, 0.5, RelativeUnit.Relative),
        GradientStops =
        {
            new GradientStop(Color.FromArgb(0, 255, 255, 255), 0.0),
            new GradientStop(Color.FromArgb(46, 255, 255, 255), 0.5),
            new GradientStop(Color.FromArgb(0, 255, 255, 255), 1.0)
        }
    };
    private static readonly IBrush SimpleCometDotHaloBrush = new SolidColorBrush(Color.FromArgb(128, 255, 255, 255));
    private static readonly Dictionary<int, IBrush> AlphaWhiteBrushes = new();
    private static readonly Dictionary<(int Look, string Text, double Size, int Alpha), FormattedText> SideHintCache = new();

    private sealed class Cell
    {
        public bool Placeholder;
        public FormattedText? Name;
        public FormattedText? Time;
        public double NameSize;
        public double TimeSize;
        public bool TimeCjk;
    }

    private sealed class Strip
    {
        public LessonSnapshot Snap = new();
        public Cell[] Left = new Cell[MaxLeftCount];
        public Cell[] Right = new Cell[MaxRightCount];
        public int LeftCount = 2;
        public int RightCount = 3;
        public bool HasCenter;
        public string CenterChar = "";
        public FormattedText? CenterCharText;
        public string Title = "";
        public string Label = "";
        public string Value = "";
        public FormattedText? TitleText;
        public double TitleMaxWidth;
        public FormattedText? LabelText;
        public FormattedText? ValueText;
        public string CenterKey = "";
        public double TitleSize;
        public double ValueSize;
        public double LabelSize;
        public double CenterCharSize;
        public string RailKey = "";
        public FormattedText? RailTitleText;
        public FormattedText? RailValueText;
        public FormattedText? RailCountText;
        public bool ShowRemain;
        public int Remaining;
        public FormattedText? RemainText;
        public double RemainPulseAt;
        public bool ShowTomorrow;
        public int TomorrowCount;
        public int TomorrowShowCount;
        public Cell[] Tomorrow = new Cell[MaxRightCount];
        public FormattedText? TomorrowLabel;
        public double TomorrowLabelSize;
        public ExpandedView? Expanded;
    }

    private sealed class ExpandedCell
    {
        public bool Next;
        public bool Changed;
        public FormattedText? Name;
        public FormattedText? Time;
    }

    private sealed class ArcStroke
    {
        public IPen Pen = null!;
        public Geometry Geometry = null!;
    }

    private sealed class ExpandedView
    {
        public int Count;
        public List<ExpandedCell> Cells = new();
    }

    private Strip? _strip;
    private Strip? _prevStrip;
    private double _now;
    private double _transStart;
    private double _sheenStart;
    private double _nextTextAt;
    private bool _attached;
    private int _lookVersion = -1;

    private IBrush _pillFill = Brushes.Transparent;
    private IPen _pillBorder = new Pen(Brushes.Transparent);
    private IPen _neonGlowPen = new Pen(Brushes.Transparent, 4.2) { LineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
    private IPen _neonPen = new Pen(Brushes.Transparent, 1.3) { LineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
    private IBrush _segmentFill = Brushes.Transparent;
    private IPen _segmentBorderPen = new Pen(Brushes.Transparent, 0.8);
    private IBrush _minimalBarFill = Brushes.Transparent;
    private IBrush _pillGlow = Brushes.Transparent;
    private IBrush _badgeFill = Brushes.Transparent;
    private IBrush _badgeHalo = Brushes.Transparent;
    private IPen _badgeBorder = new Pen(Brushes.Transparent);
    private IPen _pillTopPen = new Pen(new SolidColorBrush(Color.FromArgb(80, 255, 255, 255)), 0.9);
    private readonly IBrush _pillShadow = new SolidColorBrush(Color.FromArgb(46, 0, 0, 0));
    private readonly IBrush _badgeSpec = new SolidColorBrush(Color.FromArgb(112, 255, 255, 255));
    private IBrush _remainFill = Brushes.Transparent;
    private IPen _remainBorderPen = new Pen(Brushes.Transparent, 1.0);
    private IPen _remainTrackPen = new Pen(Brushes.Transparent, 2.1) { LineCap = PenLineCap.Round };
    private IPen _remainGlowPen = new Pen(Brushes.Transparent, 5.0) { LineCap = PenLineCap.Round };
    private IPen _remainFillPen = new Pen(Brushes.Transparent, 2.5) { LineCap = PenLineCap.Round };
    private IBrush _remainGlow = Brushes.Transparent;
    private IPen _nextMarkPen = new Pen(Brushes.Transparent, 2.0) { LineCap = PenLineCap.Round };
    private static readonly IBrush SparkBrush = new SolidColorBrush(Color.FromArgb(242, 255, 216, 132));
    private static readonly IPen SparkPen = new Pen(new SolidColorBrush(Color.FromArgb(238, 255, 247, 232)), 1.0) { LineCap = PenLineCap.Round };
    private string _toneKey = "";
    private readonly OrbitFrameTicker _ticker = new();
    private double _nextPaintMs;

    // 外圈进度弧 / 彗尾的批量折线缓存：按 0.00025 的进度量化（约 0.35px）重建，同色段合并为一条 StreamGeometry
    private readonly List<ArcStroke> _arcGlowStrokes = new();
    private readonly List<ArcStroke> _arcStrokes = new();
    private readonly List<ArcStroke> _tailGlowStrokes = new();
    private readonly List<ArcStroke> _tailStrokes = new();
    private bool _arcCacheValid;
    private double _arcCacheFrac = -1;
    private double _arcCacheViewW;
    private IPen[]? _arcCachePens;
    private IPen[]? _arcCacheGlows;
    private IPen[]? _arcCacheRibbons;
    private IPen[]? _arcCacheRibbonsGlows;

    // 展开状态：0 = 480×46 紧凑条，1 = 胶囊内横向展开未上课程；只做原位过渡，不创建任何弹窗/浮层窗口
    private double _expandProgress;
    private double _expandFrom;
    private double _expandTarget;
    private double _expandStart;
    private double _expandDur;
    private ExpandedView? _railView;

    // 横向未上课程轨画材（跟随状态主题色在 EnsureThemeBrushes 中重建）
    private IBrush _railAccentDot = Brushes.Transparent;
    private IBrush _expCellFill = Brushes.Transparent;
    private IPen _expCellBorder = new Pen(Brushes.Transparent);
    private IBrush _expNextFill = Brushes.Transparent;
    private IPen _expNextBorder = new Pen(Brushes.Transparent);
    private IBrush _expNextGlow = Brushes.Transparent;
    private IPen _expTopGlintPen = new Pen(Brushes.Transparent);

    // 展开文字画材：固定透明度，不随每帧呼吸重算
    private static readonly IBrush ExpFutureText = new SolidColorBrush(Color.FromArgb(238, 255, 255, 255));
    private static readonly IBrush RailHintText = new SolidColorBrush(Color.FromArgb(176, 255, 255, 255));

    /// <summary>组件尺寸始终固定为 480×46；课间未上课程在胶囊内横向展开，不创建浮层、不挤占其他组件。</summary>
    public double PreferredHeight => ControlHeight;

    public double PreferredWidth => ControlWidth;

    public OrbitScheduleControl()
    {
        IsHitTestVisible = false;
        Focusable = false;
        ClipToBounds = true;
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        BeautyConfig.Load();
        LessonHub.EnsureStarted();
        _attached = true;
        _now = OrbitFrameTicker.NowMs();
        _nextTextAt = _now;
        _nextPaintMs = 0;
        LessonHub.Changed -= OnLessonChanged;
        LessonHub.Changed += OnLessonChanged;
        BeautyConfig.Changed -= OnConfigChanged;
        BeautyConfig.Changed += OnConfigChanged;
        Rebuild(animate: false);
        _ticker.Attach(this);
        _ticker.Start(OnFrame);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _attached = false;
        _ticker.Detach();
        _railView = null;
        LessonHub.Changed -= OnLessonChanged;
        BeautyConfig.Changed -= OnConfigChanged;
        base.OnDetachedFromVisualTree(e);
    }

    private bool SheenActive => Tune.Sheen && _sheenStart > 0 && _now - _sheenStart < SheenMs;

    /// <summary>展开过渡、换课滑动、镜面流光、节数变化光晕属于短动画。</summary>
    private bool NeedsTransitionTick()
    {
        if (Math.Abs(_expandProgress - _expandTarget) > 0.0001 || _prevStrip != null || SheenActive)
        {
            return true;
        }

        return _strip is { ShowRemain: true, RemainPulseAt: > 0 } s
            && _now - s.RemainPulseAt < RemainPulseMs;
    }

    /// <summary>呼吸柔光 / 进度彗星 / 最后一节星芒：处于上课、准备、课间时持续驱动。</summary>
    private bool NeedsLiveTick()
    {
        var st = _strip;
        if (st == null)
        {
            return false;
        }

        if (st.HasCenter && IsDynamic(st.Snap.Mode))
        {
            return true;
        }

        return st.ShowRemain && st.Remaining == 1 && IsDynamic(st.Snap.Mode);
    }

    /// <summary>当前帧预算是否值得唤醒渲染：静态画面完全休眠，动画期间按设置帧率输出。</summary>
    private bool HasActiveMotion()
    {
        if (!_attached || _strip == null)
        {
            return false;
        }

        return NeedsTransitionTick() || NeedsLiveTick();
    }

    private void OnConfigChanged()
    {
        try
        {
            _lookVersion = -1;
            _nextPaintMs = 0;
            _arcCacheValid = false;
            Rebuild(animate: false);
            if (_attached)
            {
                _ticker.Start(OnFrame);
            }

            InvalidateVisual();
        }
        catch
        {
            // 忽略
        }
    }

    private void OnLessonChanged(LessonSnapshot snap)
    {
        try
        {
            _now = OrbitFrameTicker.NowMs();
            _nextPaintMs = 0;
            Rebuild(animate: _attached);
            if (_attached)
            {
                _ticker.Start(OnFrame);
            }

            InvalidateVisual();
        }
        catch
        {
            // 忽略
        }
    }

    /// <summary>显示器 vsync 回调：按设置帧率节流，活跃动画每帧刷新，静态时零重绘。</summary>
    private void OnFrame()
    {
        try
        {
            if (!_attached)
            {
                return;
            }

            var now = OrbitFrameTicker.NowMs();
            if (!HasActiveMotion())
            {
                // 完全静止（放学后 / 无过渡）时停止请求 vsync 回调，零唤醒
                _ticker.Stop();
                return;
            }

            if (!_ticker.ShouldPaint(now, BeautyConfig.FrameCap, ref _nextPaintMs))
            {
                return;
            }

            _now = now;
            var dirty = false;

            if (Math.Abs(_expandProgress - _expandTarget) > 0.0001)
            {
                var p = _expandDur <= 0 ? 1.0 : Math.Clamp((_now - _expandStart) / _expandDur, 0, 1);
                var eq = p >= 1 ? 1.0 : EaseOutCubic(p);
                _expandProgress = _expandFrom + (_expandTarget - _expandFrom) * eq;
                if (p >= 1)
                {
                    _expandProgress = _expandTarget;
                }

                if (_expandTarget <= 0.0001 && _expandProgress <= 0.0001)
                {
                    _railView = null;
                }

                dirty = true;
            }

            if (_prevStrip != null)
            {
                if (_now - _transStart >= TransMs)
                {
                    _prevStrip = null;
                }

                dirty = true;
            }

            var st = _strip;
            if (st != null && st.HasCenter && IsDynamic(st.Snap.Mode))
            {
                if (_now >= _nextTextAt)
                {
                    _nextTextAt = _now + 1000;
                    RefreshCenterText(st);
                }

                dirty = true;
            }

            if (st != null && st.ShowRemain)
            {
                if (st.RemainPulseAt > 0 && _now - st.RemainPulseAt < RemainPulseMs)
                {
                    dirty = true;
                }
                if (st.Remaining == 1 && IsDynamic(st.Snap.Mode))
                {
                    dirty = true; // 最后一节的小星芒轻轻呼吸
                }
            }

            if (_sheenStart > 0)
            {
                if (_now - _sheenStart >= SheenMs)
                {
                    _sheenStart = 0;
                }

                dirty = true;
            }

            if (dirty)
            {
                InvalidateVisual();
            }
        }
        catch
        {
            // 忽略
        }
    }

    private static bool IsDynamic(BeautyLessonMode mode) =>
        mode == BeautyLessonMode.OnClass || mode == BeautyLessonMode.Prepare || mode == BeautyLessonMode.Breaking;

    private static string Truncate(string s, int max)
    {
        if (string.IsNullOrEmpty(s))
        {
            return "";
        }

        try
        {
            var starts = StringInfo.ParseCombiningCharacters(s);
            if (starts.Length <= max)
            {
                return s;
            }

            return max <= 1 ? "…" : s.Substring(0, starts[max - 1]) + "…";
        }
        catch
        {
            return s.Length <= max ? s : s.Substring(0, Math.Max(1, max - 1)) + "…";
        }
    }

    /// <summary>常见长科目名 → 单字校园简称（仅用于显示，不改动官方档案数据）。</summary>
    private static readonly Dictionary<string, string> SubjectAliases = new(StringComparer.Ordinal)
    {
        ["道德与法治"] = "道",
        ["道德法治"] = "道",
        ["思想品德"] = "道",
        ["思想政治"] = "政",
        ["劳动技术"] = "劳",
        ["通用技术"] = "通",
        ["信息技术"] = "信",
        ["信息科技"] = "信",
        ["体育与健康"] = "体",
        ["综合实践活动"] = "综",
        ["综合实践"] = "综",
        ["心理健康教育"] = "心",
        ["心理健康"] = "心",
        ["主题班会"] = "班",
        ["班会课"] = "班",
        ["安全教育"] = "安",
        ["生命与安全"] = "安",
        ["音乐鉴赏"] = "音",
        ["美术鉴赏"] = "美"
    };

    /// <summary>规范化科目显示名：去空格、套用校园简称；其它名称原样保留。</summary>
    private static string CanonicalSubject(string? s)
    {
        s = (s ?? "").Trim().Replace(" ", "").Replace("　", "");
        if (s.Length == 0)
        {
            return "自习";
        }

        return SubjectAliases.TryGetValue(s, out var alias) ? alias : s;
    }

    private static string FirstGlyph(string s)
    {
        if (string.IsNullOrEmpty(s))
        {
            return "";
        }

        return char.IsHighSurrogate(s[0]) && s.Length > 1 ? s.Substring(0, 2) : s.Substring(0, 1);
    }

    /// <summary>课表两侧科目只显示 1 个字符：优先用官方科目档案里的 Initial，其次套用常见校园简称，最后收首字。</summary>
    private static string ShortOf(LessonEntry entry)
    {
        var ini = (entry.Short ?? "").Trim();
        if (ini.Length > 0)
        {
            return FirstGlyph(ini);
        }

        return ShortSubject(entry.Subject);
    }

    /// <summary>课表两侧科目只显示 1 个汉字（语文→语、英语→英、数学→数），长科目名同样收成首字。</summary>
    private static string ShortSubject(string? s)
    {
        var name = CanonicalSubject(s);
        return FirstGlyph(name);
    }

    /// <summary>当前正在上的课程（以及课间的「下节」）显示完整科目名称，不套用简称。</summary>
    private static string FullSubject(string? s)
    {
        var name = (s ?? "").Trim().Replace(" ", "").Replace("　", "");
        return name.Length == 0 ? "自习" : name;
    }

    /// <summary>按可用宽高自适应字号：先满足宽度，再压进安全高度，保证任何自定义字号都不重叠、不被外圈裁切。</summary>
    private static FormattedText FittedText(string s, double preferredSize, double minSize, double maxWidth, IBrush brush, FontWeight weight) =>
        FittedText(s, preferredSize, minSize, maxWidth, 0, brush, weight, out _);

    private static FormattedText FittedText(string s, double preferredSize, double minSize, double maxWidth, double maxHeight, IBrush brush, FontWeight weight, out double usedSize)
    {
        s ??= "";
        var maxW = Math.Max(0.0, maxWidth);
        var size = preferredSize;
        var ft = Text(s, size, brush, weight);
        while ((ft.Width > maxW + 0.01 || (maxHeight > 0 && ft.Height > maxHeight + 0.01)) && size > minSize)
        {
            size = Math.Max(minSize, Math.Round(size - 0.4, 1));
            ft = Text(s, size, brush, weight);
        }

        // 极长科目名 / 自定义课间名即使压到最小字号仍超宽时，截断并加省略号，
        // 保证绝不压到倒计时、页码或相邻课程格（别校超长科目名也能正常排版）。
        if (ft.Width > maxW + 0.01 && s.Length > 1)
        {
            var trimmed = s;
            while (trimmed.Length > 0 && ft.Width > maxW + 0.01)
            {
                trimmed = TrimLastTextElement(trimmed);
                ft = Text(trimmed.Length > 0 ? trimmed + "…" : "…", size, brush, weight);
                if (trimmed.Length == 0)
                {
                    break;
                }
            }
        }

        usedSize = size;
        return ft;
    }

    private static string TrimLastTextElement(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return "";
        }

        try
        {
            var starts = StringInfo.ParseCombiningCharacters(text);
            return starts.Length <= 1 ? "" : text.Substring(0, starts[starts.Length - 1]);
        }
        catch
        {
            return text.Length <= 1 ? "" : text.Substring(0, text.Length - 1);
        }
    }

    /// <summary>中心文字可用左边界：关闭徽章后不再保留左侧空位，向右留白均衡且多出约 25px 给长科目名。</summary>
    private static double CenterTextLeft(BeautySettings cfg)
    {
        if (cfg.ScheduleStyle == 1)
        {
            return cfg.ShowBadge ? CenterX + 24.0 : CenterX + 14.0;
        }

        return cfg.ShowBadge ? CenterTextX : CenterX + 16.0;
    }

    private static string Hm(TimeSpan ts) => ts.ToString(@"hh\:mm");

    /// <summary>紧凑时间点（8:05）：比 08:05 窄约 5px，三格并排也能留出呼吸间距。</summary>
    private static string ClockHm(TimeSpan ts) => $"{(int)ts.TotalHours}:{ts.Minutes:00}";

    private static string Mmss(TimeSpan ts)
    {
        if (ts < TimeSpan.Zero)
        {
            ts = TimeSpan.Zero;
        }

        var totalMin = (int)ts.TotalMinutes;
        return $"{totalMin:00}:{ts.Seconds:00}";
    }

    private static FormattedText Text(string s, double size, IBrush brush, FontWeight weight) =>
        BeautyPaint.Text(s, size, brush, weight);

    private Cell BuildCell(LessonEntry? entry, bool past, int distance, double maxWidth)
    {
        if (entry == null)
        {
            return new Cell { Placeholder = true };
        }

        var cfg = BeautyConfig.Current;
        var changed = cfg.HighlightChanged && entry.IsChanged;
        byte na, ta;
        if (past)
        {
            if (cfg.FadePast)
            {
                // 已上：退到背景层，靠得越近越清楚；保留足够对比度，后排仍可辨认
                na = (byte)Math.Clamp(190 - (distance - 1) * 22, 142, 194);
                ta = (byte)Math.Clamp(142 - (distance - 1) * 18, 100, 146);
            }
            else
            {
                na = 236;
                ta = 188;
            }

            if (changed)
            {
                na = Math.Max(na, (byte)214);
            }
        }
        else
        {
            // 未上：紧接着的下一节最亮，往右逐级变淡
            na = (byte)Math.Clamp(255 - (distance - 1) * 30, 198, 255);
            ta = (byte)Math.Clamp(198 - (distance - 1) * 28, 142, 202);
        }

        var nameBrush = new SolidColorBrush(Color.FromArgb(na, 255, 255, 255));
        var subBrush = new SolidColorBrush(Color.FromArgb(ta, 255, 255, 255));
        var showSub = past ? cfg.ShowPastLabel || changed : cfg.ShowFutureTime || changed;
        const double nameMaxH = 31.2;
        const double subMaxH = 14.6;
        var name = FittedText(
            ShortOf(entry),
            past ? cfg.PastNameSize : cfg.FutureNameSize,
            14,
            maxWidth,
            showSub ? nameMaxH : 39.0,
            nameBrush,
            FontWeight.Bold,
            out var nameSize);

        FormattedText? sub = null;
        var timeSize = 0.0;
        var timeCjk = past || changed;
        if (showSub)
        {
            var subText = changed ? "调课" : past ? "已上" : ClockHm(entry.Start);
            var subPreferred = changed
                ? Math.Max(past ? cfg.PastLabelSize : cfg.FutureTimeSize, 9.8)
                : (past ? cfg.PastLabelSize : cfg.FutureTimeSize);
            if (changed)
            {
                subBrush = new SolidColorBrush(Color.FromArgb((byte)Math.Clamp(ta + 46, 196, 250), 255, 206, 112));
            }

            sub = FittedText(
                subText,
                subPreferred,
                7.0,
                maxWidth,
                subMaxH,
                subBrush,
                FontWeight.Medium,
                out timeSize);
        }

        return new Cell { Name = name, Time = sub, NameSize = nameSize, TimeSize = timeSize, TimeCjk = timeCjk };
    }

    private Strip BuildStrip(LessonSnapshot snap)
    {
        var st = new Strip { Snap = snap };
        var cfg = BeautyConfig.Current;
        var lessons = snap.Lessons;
        var focus = snap.FocusIndex;
        var valid = lessons.Count > 0 && focus >= 0 && focus < lessons.Count;
        var lc = Math.Clamp(cfg.PastCount, 0, MaxLeftCount);
        var rc = Math.Clamp(cfg.FutureCount, 0, MaxRightCount);
        st.LeftCount = lc;
        st.RightCount = rc;
        var leftMaxW = lc > 0 ? (LeftZoneEnd - LeftStart) / lc - 3.0 : 40.0;
        var rightMaxW = rc > 0 ? (RightZoneRight - RightStart) / rc - 1.6 : 28.0;

        for (var i = 0; i < lc; i++)
        {
            var li = focus - lc + i;
            var entry = valid && li >= 0 && li < lessons.Count ? lessons[li] : null;
            var dist = lc - i;
            st.Left[i] = BuildCell(entry, past: true, distance: Math.Max(1, dist), maxWidth: leftMaxW);
        }

        // 上课时右侧从下一节开始；课间 / 准备上课时 focus 就是下一节，直接从 focus 开始，
        // 让下一节课正常出现在右侧未上课程里（不再藏在中央小字里）。
        var rightOffset = snap.Mode == BeautyLessonMode.Breaking || snap.Mode == BeautyLessonMode.Prepare ? 0 : 1;
        for (var i = 0; i < rc; i++)
        {
            var ri = focus + rightOffset + i;
            var entry = valid && ri >= 0 && ri < lessons.Count ? lessons[ri] : null;
            st.Right[i] = BuildCell(entry, past: false, distance: i + 1, maxWidth: rightMaxW);
        }

        // 明日课表预告：放学后或今日无课时，右侧原本空出来的区域显示明日前几节课与总节数。
        var rightSpan = (snap.TotalLessons > 0 ? RightZoneRight : RightZoneRightWide) - RightStart;
        var tomorrowMode = Math.Clamp(cfg.TomorrowMode, 0, 2);
        var todayEmpty = snap.TotalLessons == 0;
        var showTomorrow = tomorrowMode switch
        {
            1 => snap.Mode == BeautyLessonMode.AfterSchool || todayEmpty,
            2 => todayEmpty,
            _ => false
        };
        if (showTomorrow)
        {
            st.ShowTomorrow = true;
            st.TomorrowCount = snap.TomorrowLessons.Count;
            if (st.TomorrowCount > 0)
            {
                var maxCells = snap.TotalLessons > 0 ? 3 : 4;
                var n = Math.Min(maxCells, st.TomorrowCount);
                st.TomorrowShowCount = n;
                var span = rightSpan / n;
                for (var i = 0; i < n; i++)
                {
                    var e = snap.TomorrowLessons[i];
                    var changedTomorrow = cfg.HighlightChanged && e.IsChanged;
                    var brush = changedTomorrow
                        ? new SolidColorBrush(Color.FromArgb(244, 255, 206, 112))
                        : new SolidColorBrush(Color.FromArgb(238, 255, 255, 255));
                    var cell = new Cell();
                    cell.Name = FittedText(
                        ShortOf(e),
                        Math.Min(cfg.FutureNameSize, 24.6),
                        14.0,
                        span - 1.4,
                        25.6,
                        brush,
                        FontWeight.Bold,
                        out cell.NameSize);
                    st.Tomorrow[i] = cell;
                }

                st.TomorrowLabel = FittedText(
                    $"明日{st.TomorrowCount}节",
                    Math.Min(cfg.FutureTimeSize, 11.2),
                    8.2,
                    rightSpan,
                    13.4,
                    AlphaWhiteBrush(194),
                    FontWeight.Medium,
                    out st.TomorrowLabelSize);
            }
        }

        // 结尾小胶囊：今天还剩几节（含正在上的这一节，已上完的不算）
        st.Remaining = Math.Max(0, snap.TotalLessons - snap.DoneLessons);
        st.ShowRemain = snap.TotalLessons > 0;
        if (st.ShowRemain)
        {
            var remainLabel = cfg.ResolveRemainText(st.Remaining);
            var remainSize = cfg.RemainTextSize;
            st.RemainText = FittedText(remainLabel, remainSize, Math.Max(8.2, remainSize - 5.2), RemainW - 4.2, RemainH - 10.0, BeautyPaint.WhiteBrush, FontWeight.Bold, out _);
        }

        st.HasCenter = true;
        if (valid)
        {
            RefreshCenterText(st, firstBuild: true);
        }
        else
        {
            var weekend = OrbitClock.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
            var noClassSub = Tune.NoClassText;
            if (string.IsNullOrWhiteSpace(noClassSub))
            {
                noClassSub = weekend
                    ? "周末愉快 · 好好休息"
                    : snap.TomorrowLessons.Count > 0 ? "好好休息 · 明天见" : "好好休息 · 放松一下";
            }

            ApplyCenterText(st, "今天没课", noClassSub, "充充电");
            st.CenterChar = "课";
            st.CenterCharText = FittedText(st.CenterChar, Math.Min(cfg.CurrentBadgeSize, 21.0), 10.0, BadgeR * 1.75, BadgeR * 1.75, BeautyPaint.WhiteBrush, FontWeight.Bold, out st.CenterCharSize);
        }

        st.Expanded = BeautyConfig.Current.BreakExpand ? BuildExpandedView(snap) : null;
        return st;
    }

    private static string CnWeekday(DayOfWeek d) => d switch
    {
        DayOfWeek.Monday => "周一",
        DayOfWeek.Tuesday => "周二",
        DayOfWeek.Wednesday => "周三",
        DayOfWeek.Thursday => "周四",
        DayOfWeek.Friday => "周五",
        DayOfWeek.Saturday => "周六",
        _ => "周日"
    };

    private static Color MixColor(Color a, Color b, double t)
    {
        t = Math.Clamp(t, 0, 1);
        return Color.FromRgb(
            (byte)Math.Round(a.R + (b.R - a.R) * t),
            (byte)Math.Round(a.G + (b.G - a.G) * t),
            (byte)Math.Round(a.B + (b.B - a.B) * t));
    }

    /// <summary>课间横向展开的数据：只取当前未上的课程（下一节起），单字缩写，下一节高亮。</summary>
    private static ExpandedView? BuildExpandedView(LessonSnapshot snap)
    {
        if (snap.Mode != BeautyLessonMode.Breaking)
        {
            return null;
        }

        var lessons = snap.Lessons;
        var n = lessons.Count;
        if (n == 0)
        {
            return null;
        }

        var start = Math.Clamp(snap.FocusIndex, 0, n - 1);
        var count = n - start;
        if (count <= 0)
        {
            return null;
        }

        var cfg = BeautyConfig.Current;
        var showTimes = cfg.ShowFutureTime && count <= 9;
        // 展开轨与紧凑态共用「未上·科目」字号：按默认 23px 等比缩放，格子多 / 带时间点时自动收敛到格宽内
        var shown = Math.Min(count, 14);
        var gap = shown <= 6 ? 6.0 : shown <= 9 ? 5.0 : shown <= 12 ? 4.0 : 3.0;
        var maxCell = shown <= 2 ? 54.0 : shown <= 4 ? 48.0 : shown <= 6 ? 40.0 : shown <= 9 ? 34.0 : 28.0;
        var cellW = Math.Min(maxCell, (RailW - (shown - 1) * gap) / shown);
        var maxNameW = Math.Max(10.0, cellW - 2.5);
        var maxNameH = showTimes ? 24.0 : 31.0;
        var baseSize = showTimes ? 16.0 : count <= 4 ? 20.0 : count <= 7 ? 18.0 : count <= 10 ? 16.8 : 15.4;
        var scale = Math.Clamp(cfg.FutureNameSize, 14.0, 30.0) / 23.0;
        var fontSize = Math.Clamp(baseSize * scale, 12.0, showTimes ? 20.5 : 27.0);
        var timeSize = Math.Clamp(cfg.FutureTimeSize, 7.0, 8.4);
        var view = new ExpandedView { Count = count };
        for (var i = start; i < n; i++)
        {
            var next = i == start;
            var changed = cfg.HighlightChanged && lessons[i].IsChanged;
            var nameBrush = changed
                ? new SolidColorBrush(Color.FromArgb(255, 255, 206, 112))
                : next ? BeautyPaint.WhiteBrush : ExpFutureText;
            var cell = new ExpandedCell
            {
                Next = next,
                Changed = changed,
                Name = FittedText(ShortOf(lessons[i]), fontSize, 11.0, maxNameW, maxNameH, nameBrush, FontWeight.Bold, out _)
            };
            if (showTimes)
            {
                cell.Time = Text(Hm(lessons[i].Start), timeSize, changed || next ? ExpFutureText : RailHintText, FontWeight.Medium);
            }

            view.Cells.Add(cell);
        }

        return view;
    }

    private void RefreshCenterText(Strip st)
    {
        RefreshCenterText(st, firstBuild: false);
    }

    private void RefreshCenterText(Strip st, bool firstBuild)
    {
        var snap = st.Snap;
        var lessons = snap.Lessons;
        var focus = snap.FocusIndex;
        if (lessons.Count == 0 || focus < 0 || focus >= lessons.Count)
        {
            return;
        }

        var nowT = OrbitClock.TimeOfDay;
        var entry = lessons[focus];
        var highlightChanged = BeautyConfig.Current.HighlightChanged && entry.IsChanged;
        var rawSubject = snap.Mode == BeautyLessonMode.OnClass || snap.Mode == BeautyLessonMode.Prepare || snap.Mode == BeautyLessonMode.Breaking
            ? (string.IsNullOrWhiteSpace(snap.Title) ? entry.Subject : snap.Title)
            : entry.Subject;
        var subject = FullSubject(rawSubject);

        string title, label, value;
        var period = entry.Period > 0 ? $"第{entry.Period}节" : $"第{focus + 1}节";
        switch (snap.Mode)
        {
            case BeautyLessonMode.OnClass:
            {
                var remain = snap.End - nowT;
                if (remain < TimeSpan.Zero)
                {
                    remain = TimeSpan.Zero;
                }

                // 上行：科目 + 大号倒计时；下行：节次 · 起止时间 · 距下课（还原手绘稿信息）
                title = subject;
                value = Mmss(remain);
                label = remain.TotalSeconds <= 60
                    ? (highlightChanged ? $"{period} · 快下课啦 · 调课" : $"{period} · 快下课啦")
                    : $"{period} · {Hm(entry.Start)}–{Hm(entry.End)} · {(highlightChanged ? "调课" : Tune.EndCapText)}";
                break;
            }
            case BeautyLessonMode.Prepare:
            case BeautyLessonMode.Breaking:
            {
                // 课间 / 大课间 / 午休 / 晚饭：大字显示休息类型 + 距上课倒计时，
                // 副标题保留下一节课全称；右侧未上课程第一格同样从这一节开始。
                var prevEnd = focus > 0 ? lessons[focus - 1].End : entry.Start;
                var fallbackBreak = BreakTitle(snap.Mode, focus, snap.Start, prevEnd);
                title = string.IsNullOrWhiteSpace(snap.BreakTitle) ? fallbackBreak : snap.BreakTitle;
                value = Mmss(snap.Start - nowT);
                label = snap.Mode == BeautyLessonMode.Prepare
                    ? $"{period} · {subject} · {(highlightChanged ? "调课" : "即将开始")}"
                    : $"{period} · {subject} · {(highlightChanged ? "调课" : Tune.StartCapText)}";
                break;
            }
            case BeautyLessonMode.AfterSchool:
                title = "放学啦";
                // 周五 / 周六默认「周末见」，但若明天有调休 / 补课（例如周六仍上课）则改为「明天见」
                value = snap.TomorrowLessons.Count == 0 && (OrbitClock.DayOfWeek is DayOfWeek.Friday or DayOfWeek.Saturday)
                    ? "周末见"
                    : "明天见";
                label = Tune.AfterSchoolText == "辛苦了"
                    ? $"今天辛苦啦 · 共{snap.TotalLessons}节"
                    : $"{Truncate(Tune.AfterSchoolText, 12)} · 共{snap.TotalLessons}节";
                break;
            default:
                title = subject;
                value = $"{entry.Start:hh\\:mm}";
                label = highlightChanged ? $"{period} · 调课" : $"{period} · 今日课程";
                break;
        }

        ApplyCenterText(st, title, label, value);
        var badgeChar = title switch
        {
            "课间休息" => "休",
            "准备上课" => "备",
            "今天没课" => "闲",
            _ => FirstGlyph(title)
        };
        if (firstBuild || st.CenterChar != badgeChar)
        {
            st.CenterChar = badgeChar;
            st.CenterCharText = FittedText(st.CenterChar, Math.Min(BeautyConfig.Current.CurrentBadgeSize, 21.0), 10.0, BadgeR * 1.75, BadgeR * 1.75, BeautyPaint.WhiteBrush, FontWeight.Bold, out st.CenterCharSize);
        }
    }

    /// <summary>
    /// 通用课间名称兜底推断（仅在 <see cref="LessonSnapshot.BreakTitle"/> 为空时使用）：
    /// 不写死某一所学校的作息；有自定义课间名时在 LessonHub 中已优先采用官方时间表名称。
    /// </summary>
    private static string BreakTitle(BeautyLessonMode mode, int focus, TimeSpan end, TimeSpan prevEnd)
    {
        if (focus <= 0 || prevEnd <= TimeSpan.Zero)
        {
            return "课前准备";
        }

        var minutes = (end - prevEnd).TotalMinutes;
        if (minutes <= 0.5)
        {
            // 没有实际休息时间（如 18:55–18:55）→ 直接准备下一节
            return "准备上课";
        }

        var hour = prevEnd.TotalHours;

        // 通用推断：午间长休 / 傍晚长休 / 普通大课间 / 普通课间
        if (hour >= 10.5 && hour < 15.0 && minutes >= 40.0)
        {
            return "午休";
        }

        if (hour >= 16.0 && hour < 21.0 && minutes >= 30.0)
        {
            return "晚饭";
        }

        if (minutes >= 20.0)
        {
            return "大课间";
        }

        // 普通小课间：临近上课的 Prepare 阶段显示「准备上课」
        return mode == BeautyLessonMode.Prepare ? "准备上课" : "课间休息";
    }

    private static bool HasCjk(string? s)
    {
        if (string.IsNullOrEmpty(s))
        {
            return false;
        }

        foreach (var ch in s)
        {
            if (ch >= 0x2E80)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>文字视觉中线到排版盒顶部的距离（FormattedText 的 Height 含行距留白，直接居中会偏高）。</summary>
    private static double InkCenterOffset(FormattedText ft, double size, bool cjk) =>
        ft.Baseline - (cjk ? 0.43 : 0.36) * size;

    private static void ApplyCenterText(Strip st, string title, string label, string value)
    {
        var cfg = BeautyConfig.Current;
        var dynamicMode = st.Snap.Mode is BeautyLessonMode.OnClass or BeautyLessonMode.Breaking or BeautyLessonMode.Prepare;
        if (!cfg.ShowCountdown && dynamicMode)
        {
            value = "";
        }

        // 「正在进行：底部元信息」开关只影响上课 / 准备 / 课间；放学寄语与今日无课寄语始终保留
        if (!cfg.ShowCurrentMeta && dynamicMode)
        {
            label = "";
        }

        var textLeft = CenterTextLeft(cfg);
        var avail = Math.Max(40.0, CenterRight - textLeft);

        // 底部元信息：占满整个中舱宽度，过长自动缩字 / 截断
        var metaKey = label + "\u001F" + cfg.CurrentMetaSize + "\u001F" + avail.ToString("0.0", CultureInfo.InvariantCulture);
        if (st.Label != metaKey || (st.LabelText == null && label.Length > 0))
        {
            st.Label = metaKey;
            var metaSize = cfg.CurrentMetaSize;
            st.LabelText = string.IsNullOrEmpty(label)
                ? null
                : FittedText(label, metaSize, Math.Max(7.5, metaSize - 3.4), avail, 16.2, LabelBrush, FontWeight.Medium, out st.LabelSize);
        }

        // 上行：科目 + 倒计时。先按真实字宽给科目留位，科目过长时优先压缩倒计时字号，绝不叠字。
        var fitKey = title + "\u001F" + value + "\u001F" + cfg.CurrentTitleSize + "\u001F" + cfg.CurrentValueSize + "\u001F" + (label.Length > 0 ? "1" : "0") + "\u001F" + avail.ToString("0.0", CultureInfo.InvariantCulture);
        if (st.CenterKey != fitKey || st.TitleText == null)
        {
            st.CenterKey = fitKey;
            var hasMeta = !string.IsNullOrEmpty(label);
            var titlePref = Math.Min(cfg.CurrentTitleSize, hasMeta ? 26.8 : 30.0);
            var titleMin = Math.Max(12.0, titlePref - 9.5);
            var titleMaxH = hasMeta ? 30.6 : 38.4;
            var valueMin = Math.Max(10.5, cfg.CurrentValueSize - 4.0);
            var valueNow = cfg.CurrentValueSize;
            var valueMaxH = hasMeta ? 26.0 : 34.0;

            FormattedText? valueFt = null;
            FormattedText? titleFt = null;
            var valueUse = 0.0;
            var titleUse = 0.0;
            for (var pass = 0; pass < 14; pass++)
            {
                valueFt = string.IsNullOrEmpty(value)
                    ? null
                    : FittedText(value, valueNow, valueMin, avail * 0.52, valueMaxH, BeautyPaint.WhiteBrush, FontWeight.Bold, out valueUse);
                var vw = valueFt?.Width ?? 0;
                var titleMax = Math.Max(34.0, avail - vw - (vw > 0 ? 5.5 : 0));
                titleFt = FittedText(title, titlePref, titleMin, titleMax, titleMaxH, BeautyPaint.WhiteBrush, FontWeight.Bold, out titleUse);
                if (titleFt.Width <= titleMax + 0.05 || valueNow <= valueMin + 0.01)
                {
                    break;
                }

                valueNow = Math.Max(valueMin, valueNow - 0.8);
            }

            st.Title = title;
            st.Value = value;
            st.TitleText = titleFt;
            st.ValueText = valueFt;
            st.TitleSize = titleUse;
            st.ValueSize = valueUse;
            st.TitleMaxWidth = titleFt?.Width ?? 0;
        }

        // 课间横向展开：左侧状态区显示「休息类型 + 下节科目」，下行大号倒计时
        var nextName = st.Snap.Mode is BeautyLessonMode.Breaking or BeautyLessonMode.Prepare ? FullSubject(st.Snap.Title) : "";
        var railSubText = nextName.Length > 0 ? $"下节 {nextName}" : $"未上 {st.Remaining} 节";
        var railKey = title + "\u001F" + value + "\u001F" + railSubText + "\u001F" + cfg.CurrentTitleSize + "\u001F" + cfg.CurrentValueSize;
        if (st.RailKey != railKey || st.RailTitleText == null)
        {
            st.RailKey = railKey;
            st.RailCountText = FittedText(railSubText, 9.8, 8.2, 62.0, 14.2, RailHintText, FontWeight.SemiBold, out _);
            var railTitleMax = Math.Max(22.0, RailHeaderRight - 24.5 - st.RailCountText.Width - 5.0);
            var rt = Math.Clamp(cfg.CurrentTitleSize * 0.62, 10.6, 12.4);
            var rv = Math.Clamp(cfg.CurrentValueSize * 0.9, 17.4, 19.2);
            st.RailTitleText = FittedText(title, rt, 9.2, railTitleMax, 17.0, BeautyPaint.WhiteBrush, FontWeight.SemiBold, out _);
            st.RailValueText = string.IsNullOrEmpty(value)
                ? null
                : FittedText(value, rv, 13.0, 84.0, 26.2, BeautyPaint.WhiteBrush, FontWeight.Bold, out _);
        }
    }

    /// <summary>当前倒计时剩余秒数（上课 / 课间 / 准备上课），其他状态返回 null。</summary>
    private static double? RemainingSeconds(LessonSnapshot snap)
    {
        var now = OrbitClock.TimeOfDay;
        switch (snap.Mode)
        {
            case BeautyLessonMode.OnClass:
                return Math.Max(0, (snap.End - now).TotalSeconds);
            case BeautyLessonMode.Prepare:
            case BeautyLessonMode.Breaking:
                return Math.Max(0, (snap.Start - now).TotalSeconds);
            default:
                return null;
        }
    }

    /// <summary>剩余时间告警档位：0 充足 / 1 将尽（黄）/ 2 告急（红）。</summary>
    private static int RampLevel(Strip st)
    {
        if (!Tune.RampEnabled || RemainingSeconds(st.Snap) is not double sec)
        {
            return 0;
        }

        var cfg = BeautyConfig.Current;
        if (sec <= cfg.DangerMinutes * 60.0)
        {
            return 2;
        }

        return sec <= cfg.WarnMinutes * 60.0 ? 1 : 0;
    }

    private static Color? RampColor(Strip st)
    {
        var cfg = BeautyConfig.Current;
        return RampLevel(st) switch
        {
            2 => BeautyPaint.TryParseHexColor(cfg.RampDangerColor, out var c2) ? c2 : Color.FromRgb(255, 90, 95),
            1 => BeautyPaint.TryParseHexColor(cfg.RampWarnColor, out var c1) ? c1 : Color.FromRgb(255, 194, 71),
            // 充足档：先用用户明确填写的「充足」覆盖色；留空时跟随「进度环颜色」；
            // 两者都留空时返回 null，直接沿用当前进度环画材（主题色 / 分区配色），不再用旧版默认绿盖掉主题。
            0 when Tune.RampEnabled && RemainingSeconds(st.Snap) != null => ResolveCalmRampColor(cfg),
            _ => null
        };
    }

    private static Color? ResolveCalmRampColor(BeautySettings cfg)
    {
        // 「充足」是显式的覆盖色，填了就应该生效；留空才回退到该部位的「进度环颜色」。
        if (!string.IsNullOrEmpty(cfg.RampCalmColor) && BeautyPaint.TryParseHexColor(cfg.RampCalmColor, out var calm))
        {
            return calm;
        }

        if (!string.IsNullOrEmpty(cfg.ProgressColor) && BeautyPaint.TryParseHexColor(cfg.ProgressColor, out var custom))
        {
            return custom;
        }

        return null;
    }

    /// <summary>当前课程状态对应的语义色分组。</summary>
    private static string ToneKey(Strip st)
    {
        if (Tune.RampEnabled && Tune.CourseTint && RemainingSeconds(st.Snap) != null)
        {
            var level = RampLevel(st);
            if (level == 1)
            {
                return "ramp-warn";
            }

            if (level == 2)
            {
                return "ramp-danger";
            }
        }

        var mode = st.Snap.Mode;
        var now = OrbitClock.TimeOfDay;
        if (mode == BeautyLessonMode.AfterSchool)
        {
            return "after";
        }

        if (mode == BeautyLessonMode.OnClass)
        {
            return st.Snap.End - now <= TimeSpan.FromSeconds(60) ? "urgent" : "class";
        }

        if (mode == BeautyLessonMode.Prepare || mode == BeautyLessonMode.Breaking)
        {
            if (st.Snap.Start - now <= TimeSpan.FromSeconds(60))
            {
                return "prep";
            }

            return st.Title switch
            {
                var t when t == "大课间" || t.Contains("大课间") || t.Contains("跑操") || t.Contains("早操") => "big",
                var t when t == "午休" || t.Contains("午休") || t.Contains("午饭") || t.Contains("午餐") => "lunch",
                var t when t == "晚饭" || t.Contains("晚饭") || t.Contains("晚餐") => "dinner",
                "准备上课" => "prep",
                _ => "rest"
            };
        }

        return "idle";
    }

    private static Color ToneColor(string key)
    {
        var cfg = BeautyConfig.Current;
        if (key == "ramp-warn")
        {
            return BeautyPaint.TryParseHexColor(cfg.RampWarnColor, out var cw) ? cw : Color.FromRgb(255, 194, 71);
        }

        if (key == "ramp-danger")
        {
            return BeautyPaint.TryParseHexColor(cfg.RampDangerColor, out var cd) ? cd : Color.FromRgb(255, 90, 95);
        }

        if (!Tune.ScheduleTone)
        {
            return BeautyPaint.Accent;
        }

        return key switch
        {
            "big" => Color.FromRgb(255, 169, 88),     // 大课间 · 暖金
            "lunch" => Color.FromRgb(88, 173, 255),   // 午休 · 天蓝
            "dinner" => Color.FromRgb(255, 129, 149), // 晚饭 · 珊瑚粉
            "prep" => Color.FromRgb(255, 202, 94),    // 准备上课 · 琥珀
            "rest" => Color.FromRgb(61, 211, 175),    // 课间休息 · 薄荷
            "after" => Color.FromRgb(166, 146, 255),  // 放学 · 薰衣草
            "idle" => Color.FromRgb(166, 146, 255),   // 无课 · 薰衣草
            "urgent" => Color.FromRgb(255, 138, 98),  // 最后 1 分钟 · 暖橙提醒
            _ => BeautyPaint.Accent
        };
    }

    private void EnsureThemeBrushes(string toneKey)
    {
        if (_lookVersion == BeautyPaint.LookVersion && _toneKey == toneKey)
        {
            return;
        }

        _lookVersion = BeautyPaint.LookVersion;
        _toneKey = toneKey;
        _arcCacheValid = false;
        var a = ToneColor(toneKey);
        var rel = RelativeUnit.Relative;

        // 深色磨砂底上的主色玻璃：克制的主色染色 + 细腻白色高光，避免整块泛白抢字
        _pillFill = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, rel),
            EndPoint = new RelativePoint(1, 1, rel),
            GradientStops =
            {
                new GradientStop(Color.FromArgb(64, a.R, a.G, a.B), 0),
                new GradientStop(Color.FromArgb(24, 255, 255, 255), 0.55),
                new GradientStop(Color.FromArgb(10, 255, 255, 255), 1)
            }
        };

        var borderBrush = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, rel),
            EndPoint = new RelativePoint(1, 1, rel),
            GradientStops =
            {
                new GradientStop(Color.FromArgb(140, 255, 255, 255), 0),
                new GradientStop(Color.FromArgb(66, 255, 255, 255), 0.56),
                new GradientStop(Color.FromArgb(120, a.R, a.G, a.B), 1)
            }
        };
        _pillBorder = new Pen(borderBrush, 1.0);

        _pillGlow = new SolidColorBrush(Color.FromArgb(26, a.R, a.G, a.B));
        // 个性化样式画材：霓虹描边 / 分段卡片 / 极简竖条
        _neonGlowPen = new Pen(new SolidColorBrush(Color.FromArgb(86, a.R, a.G, a.B)), 4.2)
        {
            LineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round
        };
        _neonPen = new Pen(new SolidColorBrush(MixColor(a, Colors.White, 0.30)), 1.35)
        {
            LineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round
        };
        _segmentFill = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, rel),
            EndPoint = new RelativePoint(0, 1, rel),
            GradientStops =
            {
                new GradientStop(Color.FromArgb(26, a.R, a.G, a.B), 0.0),
                new GradientStop(Color.FromArgb(14, 255, 255, 255), 1.0)
            }
        };
        _segmentBorderPen = new Pen(new SolidColorBrush(Color.FromArgb(42, 255, 255, 255)), 0.85);
        _minimalBarFill = new SolidColorBrush(Color.FromArgb(238, a.R, a.G, a.B));
        // 徽章：实心珠宝感主色渐变，作视觉锚点
        _badgeFill = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, rel),
            EndPoint = new RelativePoint(0, 1, rel),
            GradientStops =
            {
                new GradientStop(MixColor(a, Colors.White, 0.34), 0.0),
                new GradientStop(a, 0.52),
                new GradientStop(MixColor(a, Color.FromRgb(6, 10, 22), 0.22), 1.0)
            }
        };
        _badgeHalo = new SolidColorBrush(Color.FromArgb(50, a.R, a.G, a.B));
        _badgeBorder = new Pen(new SolidColorBrush(Color.FromArgb(72, 255, 255, 255)), 1.1);
        _pillTopPen = new Pen(new SolidColorBrush(Color.FromArgb(76, 255, 255, 255)), 0.9)
        {
            LineCap = PenLineCap.Round
        };

        // 结尾「还剩几节」胶囊：独立配色（未设置时跟随课表主色）+ 底部纤细进度
        var ra = BeautyPaint.RemainAccent;
        _remainFill = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, rel),
            EndPoint = new RelativePoint(1, 1, rel),
            GradientStops =
            {
                new GradientStop(Color.FromArgb(58, ra.R, ra.G, ra.B), 0.0),
                new GradientStop(Color.FromArgb(22, ra.R, ra.G, ra.B), 0.55),
                new GradientStop(Color.FromArgb(10, 255, 255, 255), 1.0)
            }
        };
        _remainBorderPen = new Pen(new SolidColorBrush(Color.FromArgb(124, ra.R, ra.G, ra.B)), 1.0);
        _remainTrackPen = new Pen(new SolidColorBrush(Color.FromArgb(46, 255, 255, 255)), 2.1)
        {
            LineCap = PenLineCap.Round
        };
        _remainGlowPen = new Pen(new SolidColorBrush(Color.FromArgb(84, ra.R, ra.G, ra.B)), 5.0)
        {
            LineCap = PenLineCap.Round
        };
        _remainFillPen = new Pen(new SolidColorBrush(MixColor(ra, Colors.White, 0.22)), 2.5)
        {
            LineCap = PenLineCap.Round
        };
        _remainGlow = new RadialGradientBrush
        {
            GradientStops =
            {
                new GradientStop(Color.FromArgb(104, ra.R, ra.G, ra.B), 0.0),
                new GradientStop(Color.FromArgb(34, ra.R, ra.G, ra.B), 0.58),
                new GradientStop(Color.FromArgb(0, ra.R, ra.G, ra.B), 1.0)
            }
        };
        _nextMarkPen = new Pen(new SolidColorBrush(Color.FromArgb(205, a.R, a.G, a.B)), 2.4)
        {
            LineCap = PenLineCap.Round
        };

        // 课间横向展开：半透明课程格 + 状态主题色高亮下一节
        _railAccentDot = new SolidColorBrush(Color.FromArgb(246, a.R, a.G, a.B));
        _expCellFill = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, rel),
            EndPoint = new RelativePoint(0, 1, rel),
            GradientStops =
            {
                new GradientStop(Color.FromArgb(20, 255, 255, 255), 0.0),
                new GradientStop(Color.FromArgb(7, 255, 255, 255), 1.0)
            }
        };
        _expCellBorder = new Pen(new SolidColorBrush(Color.FromArgb(30, 255, 255, 255)), 0.65);
        _expNextFill = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, rel),
            EndPoint = new RelativePoint(1, 1, rel),
            GradientStops =
            {
                new GradientStop(Color.FromArgb(78, a.R, a.G, a.B), 0.0),
                new GradientStop(Color.FromArgb(36, a.R, a.G, a.B), 0.56),
                new GradientStop(Color.FromArgb(20, 255, 255, 255), 1.0)
            }
        };
        _expNextBorder = new Pen(new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, rel),
            EndPoint = new RelativePoint(1, 1, rel),
            GradientStops =
            {
                new GradientStop(Color.FromArgb(200, 255, 255, 255), 0.0),
                new GradientStop(Color.FromArgb(168, a.R, a.G, a.B), 1.0)
            }
        }, 1.05);
        _expNextGlow = new SolidColorBrush(Color.FromArgb(30, a.R, a.G, a.B));
        _expTopGlintPen = new Pen(new SolidColorBrush(Color.FromArgb(52, 255, 255, 255)), 0.75)
        {
            LineCap = PenLineCap.Round
        };
    }

    private void Rebuild(bool animate)
    {
        var snap = LessonHub.Current;
        var old = _strip;
        var next = BuildStrip(snap);
        if (old != null && old.ShowRemain && next.ShowRemain && old.Remaining != next.Remaining)
        {
            next.RemainPulseAt = _now;
        }

        _strip = next;
        _nextTextAt = _now;
        UpdateExpansion(next, animate && _attached && old != null);

        var switching = animate && old != null && _attached && HasVisibleContent(old) && HasVisibleContent(next);
        if (switching)
        {
            _sheenStart = _now;
        }
        else if (!animate)
        {
            _sheenStart = 0;
        }

        if (switching && Tune.Trans)
        {
            _prevStrip = old;
            _transStart = _now;
        }
        else
        {
            _prevStrip = null;
        }
    }

    private void DrawSheen(DrawingContext ctx, double width)
    {
        if (!SheenActive)
        {
            return;
        }

        var p = Math.Clamp((_now - _sheenStart) / (double)SheenMs, 0, 1);
        var e = EaseOutCubic(p);
        const double band = 64.0;
        const double skew = 20.0;
        var x = -band - 24 + (width + band * 2 + 48) * e;
        var geo = new StreamGeometry();
        using (var g = geo.Open())
        {
            g.BeginFigure(new Point(x + skew, CapY + 1), true);
            g.LineTo(new Point(x + band + skew, CapY + 1));
            g.LineTo(new Point(x + band - skew, CapY + CapH - 1));
            g.LineTo(new Point(x - skew, CapY + CapH - 1));
            g.EndFigure(true);
        }

        ctx.DrawGeometry(SheenBrush, null, geo);
    }

    /// <summary>课间在胶囊内横向展开今日未上课程；上课 / 准备上课时收起；可在设置中关闭。</summary>
    private void UpdateExpansion(Strip next, bool animate)
    {
        var canExpand = BeautyConfig.Current.BreakExpand
            && next.Snap.Mode == BeautyLessonMode.Breaking
            && next.Expanded is { Count: > 0 };
        var target = canExpand ? 1.0 : 0.0;
        if (canExpand)
        {
            _railView = next.Expanded;
        }

        if (!animate)
        {
            _expandFrom = _expandTarget = _expandProgress = target;
            if (!canExpand)
            {
                _railView = null;
            }

            return;
        }

        if (Math.Abs(target - _expandTarget) > 0.001)
        {
            _expandFrom = _expandProgress;
            _expandTarget = target;
            _expandDur = target > _expandProgress ? (long)ExpandMs : (long)CollapseMs;
            _expandStart = _now;
            if (target > 0.5 && Tune.Sheen)
            {
                _sheenStart = _now;
            }

            if (_expandDur <= 0)
            {
                _expandProgress = target;
                if (target <= 0.001)
                {
                    _railView = null;
                }
            }
        }
        else if (_expandProgress <= 0.001 && target <= 0.001)
        {
            _railView = null;
        }
    }

    private static bool HasVisibleContent(Strip st)
    {
        return st.HasCenter || st.Left[0]?.Placeholder == false || st.Right[0]?.Placeholder == false;
    }

    private static double EaseOutCubic(double p)
    {
        p = Math.Clamp(p, 0, 1);
        var q = 1 - p;
        return 1 - q * q * q;
    }

    private double RingProgress(Strip st)
    {
        var frac = ElapsedProgress(st);
        if (Tune.ProgressMode == 1)
        {
            // 倒计（还剩）：剩余越少，弧越短；放学 / 无课显示为空。
            // 到校很早（距第一节课超过 10 分钟）时，准备阶段 frac 仍为 0，应显示「满环」而不是误判成放学空环。
            if (st.Snap.Mode == BeautyLessonMode.AfterSchool || st.Snap.Mode == BeautyLessonMode.Idle)
            {
                return 0;
            }

            return Math.Clamp(1.0 - frac, 0, 1);
        }

        return frac;
    }

    private double ElapsedProgress(Strip st)
    {
        var snap = st.Snap;
        var nowT = OrbitClock.TimeOfDay;
        switch (snap.Mode)
        {
            case BeautyLessonMode.OnClass:
            {
                var total = (snap.End - snap.Start).TotalSeconds;
                if (total <= 0.001)
                {
                    return 0;
                }

                return Math.Clamp((nowT - snap.Start).TotalSeconds / total, 0, 1);
            }
            case BeautyLessonMode.Prepare:
            case BeautyLessonMode.Breaking:
            {
                var focus = snap.FocusIndex;
                TimeSpan breakStart;
                if (snap.Lessons.Count > 0 && focus > 0 && focus <= snap.Lessons.Count - 1)
                {
                    breakStart = snap.Lessons[focus - 1].End;
                }
                else
                {
                    breakStart = snap.Start - TimeSpan.FromMinutes(10);
                }

                var total = (snap.Start - breakStart).TotalSeconds;
                if (total <= 0.001)
                {
                    return 0;
                }

                return Math.Clamp((nowT - breakStart).TotalSeconds / total, 0, 1);
            }
            case BeautyLessonMode.AfterSchool:
                return 1;
            default:
                return 0;
        }
    }

    private static double OrbitPerimeter(double viewW)
    {
        var orbitW = Math.Max(OrbitR * 2, viewW - 2 * OrbitX);
        var midW = Math.Max(0, orbitW - 2 * OrbitR);
        var midH = Math.Max(0, OrbitH - 2 * OrbitR);
        return 2 * midW + 2 * midH + 4 * OrbitArc;
    }

    /// <summary>
    /// 沿圆角胶囊周长取点：0 从左上直边起点出发，顺时针绕整张课表一周。
    /// viewW 为当前胶囊宽度，展开动画时轨道随宽度横向生长。
    /// </summary>
    private static Point OrbitPoint(double t, double viewW)
    {
        var total = OrbitPerimeter(viewW);
        var d = ((t % 1.0) + 1.0) % 1.0 * total;
        var l = OrbitX;
        var top = OrbitY;
        var w = Math.Max(OrbitR * 2, viewW - 2 * OrbitX);
        var h = OrbitH;
        var r = OrbitR;
        var midW = Math.Max(0, w - 2 * r);
        var midH = Math.Max(0, h - 2 * r);

        // 上边：左 → 右
        if (d <= midW)
        {
            return new Point(l + r + d, top);
        }
        d -= midW;

        // 右上圆角
        if (d <= OrbitArc)
        {
            var ang = -Math.PI / 2 + d / r;
            return new Point(l + w - r + r * Math.Cos(ang), top + r + r * Math.Sin(ang));
        }
        d -= OrbitArc;

        // 右边：上 → 下
        if (d <= midH)
        {
            return new Point(l + w, top + r + d);
        }
        d -= midH;

        // 右下圆角
        if (d <= OrbitArc)
        {
            var ang = d / r;
            return new Point(l + w - r + r * Math.Cos(ang), top + h - r + r * Math.Sin(ang));
        }
        d -= OrbitArc;

        // 下边：右 → 左
        if (d <= midW)
        {
            return new Point(l + w - r - d, top + h);
        }
        d -= midW;

        // 左下圆角
        if (d <= OrbitArc)
        {
            var ang = Math.PI / 2 + d / r;
            return new Point(l + r + r * Math.Cos(ang), top + h - r + r * Math.Sin(ang));
        }
        d -= OrbitArc;

        // 左边：下 → 上
        if (d <= midH)
        {
            return new Point(l, top + h - r - d);
        }
        d -= midH;

        // 左上圆角，回到起点
        var lastAng = Math.PI + Math.Min(d, OrbitArc) / r;
        return new Point(l + r + r * Math.Cos(lastAng), top + r + r * Math.Sin(lastAng));
    }

    /// <summary>
    /// 外圈彗星倒计时：绕整张星轨课表胶囊一圈（宽度随展开动画变化）。
    /// 走一点是一点、已走弧段由淡到亮渐变；彗尾只贴在彗头后方，不会越过起点。
    /// </summary>
    private void RebuildArcCache(double frac, double viewW, IPen[] pens, IPen[] glows, IPen[]? ribbons, IPen[]? ribbonGlows)
    {
        _arcCacheValid = true;
        _arcCacheFrac = frac;
        _arcCacheViewW = viewW;
        _arcCachePens = pens;
        _arcCacheGlows = glows;
        _arcCacheRibbons = ribbons;
        _arcCacheRibbonsGlows = ribbonGlows;

        var perim = OrbitPerimeter(viewW);
        var segs = Math.Clamp((int)Math.Ceiling(perim * frac / 2.4), 3, 224);
        BuildArcStrokes(_arcGlowStrokes, 0, frac, segs, glows, BeautyPaint.ProgressArcLevels, viewW);
        BuildArcStrokes(_arcStrokes, 0, frac, segs, pens, BeautyPaint.ProgressArcLevels, viewW);

        _tailGlowStrokes.Clear();
        _tailStrokes.Clear();
        if (ribbons != null && ribbonGlows != null)
        {
            var tailSpan = Math.Min(frac, 0.15);
            if (tailSpan > 0.006)
            {
                var tSegs = Math.Clamp((int)Math.Ceiling(perim * tailSpan / 2.2), 4, 36);
                BuildArcStrokes(_tailGlowStrokes, frac - tailSpan, frac, tSegs, ribbonGlows, 10, viewW);
                BuildArcStrokes(_tailStrokes, frac - tailSpan, frac, tSegs, ribbons, 10, viewW);
            }
        }
    }

    /// <summary>把 [t0,t1] 的圆弧拆成 levels 档色带，每档连续小段合并成一条折线。</summary>
    private static void BuildArcStrokes(List<ArcStroke> dst, double t0, double t1, int segs, IPen[] set, int levels, double viewW)
    {
        dst.Clear();
        if (set.Length == 0 || t1 <= t0)
        {
            return;
        }

        var last = set.Length - 1;
        var prev = OrbitPoint(t0, viewW);
        StreamGeometry? geo = null;
        StreamGeometryContext? g = null;
        var cur = -1;
        for (var i = 1; i <= segs; i++)
        {
            var f = i / (double)segs;
            var curPt = OrbitPoint(t0 + (t1 - t0) * f, viewW);
            var li = Math.Clamp((int)Math.Round(f * (levels - 1)), 0, levels - 1);
            var pi = levels == set.Length
                ? li
                : (int)Math.Round(li / (double)Math.Max(1, levels - 1) * last);
            if (pi != cur)
            {
                if (g != null)
                {
                    g.EndFigure(false);
                    g.Dispose();
                    dst.Add(new ArcStroke { Pen = set[cur], Geometry = geo! });
                }

                geo = new StreamGeometry();
                g = geo.Open();
                g.BeginFigure(prev, false);
                cur = pi;
            }

            g!.LineTo(curPt);
            prev = curPt;
        }

        if (g != null)
        {
            g.EndFigure(false);
            g.Dispose();
            dst.Add(new ArcStroke { Pen = set[cur], Geometry = geo! });
        }
    }

    private void DrawOuterComet(DrawingContext ctx, Strip st, double frac, double viewW)
    {
        var orbitW = Math.Max(OrbitR * 2, viewW - 2 * OrbitX);
        var rect = new Rect(OrbitX, OrbitY, orbitW, OrbitH);
        // 只保留一条纤细半透明白轨：贴合玻璃边缘，不再用粗黑槽压住内容
        ctx.DrawRectangle(null, OrbitTrackPen, rect, OrbitR, OrbitR);

        frac = Math.Clamp(frac, 0, 1);
        if (frac <= 0.002)
        {
            return;
        }

        var style = Math.Clamp(Tune.CometStyle, 0, BeautyPaint.CometStyleCount - 1);
        var ramp = RampColor(st) is Color rampColor ? BeautyPaint.GetRamp(rampColor) : null;
        // 外圈进度环使用独立的「进度环颜色」，不再跟随课表主色
        var pens = ramp?.ArcPens ?? BeautyPaint.ProgressOnlyArcPens[style];
        var glows = ramp?.ArcGlowPens ?? BeautyPaint.ProgressOnlyArcGlowPens[style];
        var effect = Math.Clamp(Tune.ProgressEffect, 0, 3);
        var comet = Tune.Comet && effect == 0;
        var ribbons = comet ? ramp?.Ribbons ?? BeautyPaint.ProgressOnlyRibbons[style] : null;
        var ribbonGlows = comet ? ramp?.RibbonGlows ?? BeautyPaint.ProgressOnlyGlows[style] : null;

        // 弧段与彗尾按量化进度缓存为少量同色折线，每帧只发 ~80 次 DrawGeometry（原先逐小段 DrawLine 约 500 次）
        var qFrac = Math.Max(0.0025, Math.Round(frac * 4000.0) / 4000.0);
        if (!_arcCacheValid || _arcCacheFrac != qFrac || _arcCacheViewW != viewW
            || !ReferenceEquals(_arcCachePens, pens) || !ReferenceEquals(_arcCacheGlows, glows)
            || !ReferenceEquals(_arcCacheRibbons, ribbons) || !ReferenceEquals(_arcCacheRibbonsGlows, ribbonGlows))
        {
            RebuildArcCache(qFrac, viewW, pens, glows, ribbons, ribbonGlows);
        }

        // 1) 底层进度弧：沿外圈已走弧长由淡到亮渐变（光晕 & 实线各自成批）
        for (var i = 0; i < _arcGlowStrokes.Count; i++)
        {
            var item = _arcGlowStrokes[i];
            ctx.DrawGeometry(null, item.Pen, item.Geometry);
        }

        for (var i = 0; i < _arcStrokes.Count; i++)
        {
            var item = _arcStrokes[i];
            ctx.DrawGeometry(null, item.Pen, item.Geometry);
        }

        if (comet)
        {
            // 2) 彗尾：贴在彗头后方约 15% 周长内，由细到粗、由淡到亮
            for (var i = 0; i < _tailGlowStrokes.Count; i++)
            {
                var item = _tailGlowStrokes[i];
                ctx.DrawGeometry(null, item.Pen, item.Geometry);
            }

            for (var i = 0; i < _tailStrokes.Count; i++)
            {
                var item = _tailStrokes[i];
                ctx.DrawGeometry(null, item.Pen, item.Geometry);
            }
        }

        var sec = _now / 1000.0;
        if (effect == 1)
        {
            // 雪花：沿已走弧段飘落的小雪粒（带左右轻摆与明暗呼吸）
            var top = Math.Min(frac, 0.28);
            for (var k = 0; k < 7; k++)
            {
                var tk = frac - top * (0.12 + k * 0.14);
                if (tk <= 0.004)
                {
                    break;
                }

                var pt = OrbitPoint(tk, viewW);
                var phase = sec * 2.1 + k * 1.31;
                var px = pt.X + Math.Sin(phase) * 3.2;
                var py = pt.Y + Math.Cos(phase * 0.8) * 2.3;
                var a = 0.45 + 0.45 * Math.Sin(sec * 3.0 + k * 1.7);
                var r = 1.0 + 0.55 * a;
                ctx.DrawEllipse(AlphaWhiteBrush((int)(110 + 120 * a)), null, new Point(px, py), r, r);
                if (r > 1.45)
                {
                    ctx.DrawLine(SparkPen, new Point(px - r * 1.5, py), new Point(px + r * 1.5, py));
                    ctx.DrawLine(SparkPen, new Point(px, py - r * 1.5), new Point(px, py + r * 1.5));
                }
            }
        }
        else if (effect == 2)
        {
            // 星芒：沿进度弧与彗尾闪烁的四角小星
            var span = Math.Min(frac, 0.22);
            for (var k = 0; k < 4; k++)
            {
                var tk = frac - span * (0.18 + k * 0.24);
                if (tk <= 0.004)
                {
                    break;
                }

                var pt = OrbitPoint(tk, viewW);
                var tw = 0.5 + 0.5 * Math.Sin(sec * 4.2 + k * 1.9);
                var sr = 1.4 + 1.0 * tw;
                var cy = pt.Y - 1.6 * tw;
                ctx.DrawEllipse(AlphaWhiteBrush((int)(36 + 74 * tw)), null, new Point(pt.X, cy), sr * 1.15, sr * 1.15);
                ctx.DrawLine(SparkPen, new Point(pt.X - sr, cy), new Point(pt.X + sr, cy));
                ctx.DrawLine(SparkPen, new Point(pt.X, cy - sr), new Point(pt.X, cy + sr));
                ctx.DrawLine(SparkPen, new Point(pt.X - sr * 0.42, cy - sr * 0.42), new Point(pt.X + sr * 0.42, cy + sr * 0.42));
                ctx.DrawLine(SparkPen, new Point(pt.X - sr * 0.42, cy + sr * 0.42), new Point(pt.X + sr * 0.42, cy - sr * 0.42));
            }
        }

        // 3) 彗核 / 光点：主题珠 + 呼吸光晕；纯净光点模式不画光晕
        var head = OrbitPoint(frac, viewW);
        if (effect == 3)
        {
            ctx.DrawEllipse(SimpleCometDotHaloBrush, null, head, 4.8, 4.8);
            ctx.DrawEllipse(BeautyPaint.WhiteBrush, null, head, 2.4, 2.4);
        }
        else
        {
            var hp = Tune.Glow ? 1.0 + 0.14 * Math.Sin(_now * 0.0042) : 1.0;
            ctx.DrawEllipse(ramp?.Halo ?? BeautyPaint.ProgressOnlyHalos[style], null, head, 7.8 * hp, 7.8 * hp);
            ctx.DrawEllipse(ramp?.DotGlow ?? BeautyPaint.ProgressOnlyDotGlows[style], null, head, 5.2 * hp, 5.2 * hp);
            ctx.DrawEllipse(ramp?.DotFill ?? BeautyPaint.ProgressOnlyDotFills[style], null, head, 3.6, 3.6);
            ctx.DrawEllipse(BeautyPaint.WhiteBrush, null, head, 2.3, 2.3);
        }
    }

    private static string Greeting(DateTime t)
    {
        var h = t.Hour;
        if (h < 6)
        {
            return "夜深了";
        }

        if (h < 9)
        {
            return "早安";
        }

        if (h < 12)
        {
            return "上午好";
        }

        if (h < 14)
        {
            return "午安";
        }

        if (h < 18)
        {
            return "下午好";
        }

        return "晚上好";
    }

    private static IBrush AlphaWhiteBrush(int alpha)
    {
        if (!AlphaWhiteBrushes.TryGetValue(alpha, out var brush))
        {
            brush = new SolidColorBrush(Color.FromArgb((byte)Math.Clamp(alpha, 0, 255), 255, 255, 255));
            AlphaWhiteBrushes[alpha] = brush;
        }

        return brush;
    }

    private static void DrawSideHint(DrawingContext ctx, double cx, double cy, string text, double size, byte alpha)
    {
        // 字体 / 主题切换时 LookVersion 递增，缓存自动切换到新字体，不再沿用旧字形的提示文字
        var key = (BeautyPaint.LookVersion, text, size, (int)alpha);
        if (!SideHintCache.TryGetValue(key, out var ft))
        {
            ft = Text(text, size, AlphaWhiteBrush(alpha), FontWeight.Medium);
            SideHintCache[key] = ft;
        }

        ctx.DrawText(ft, new Point(cx - ft.Width / 2.0, cy - ft.Height / 2.0));
    }

    private static double InkTop(FormattedText ft, double size, double inkCenterY, bool cjk)
    {
        var y = inkCenterY - (ft.Baseline - (cjk ? 0.42 : 0.38) * size);
        return Math.Clamp(y, -2.5, 33.0);
    }

    private void DrawCell(DrawingContext ctx, Cell c, double cx, double ox)
    {
        if (c == null)
        {
            return;
        }

        if (c.Placeholder)
        {
            if (c.Name != null)
            {
                ctx.DrawText(c.Name, new Point(cx + ox - c.Name.Width / 2, (ControlHeight - c.Name.Height) / 2.0));
            }

            return;
        }

        if (c.Name == null)
        {
            return;
        }

        var nx = cx + ox - c.Name.Width / 2.0;
        if (c.Time != null)
        {
            // 上行科目、下行小标签：以墨迹视觉中心对齐到固定基线上，字号变大也不互相压住
            var ny = InkTop(c.Name, c.NameSize, 13.2, true);
            var ty = InkTop(c.Time, c.TimeSize, 35.0, c.TimeCjk);
            ny = Math.Min(ny, ty - c.Name.Height + 1.0);
            ctx.DrawText(c.Name, new Point(nx, ny));
            ctx.DrawText(c.Time, new Point(cx + ox - c.Time.Width / 2.0, ty));
        }
        else
        {
            var ny = InkTop(c.Name, c.NameSize, 23.0, true);
            ctx.DrawText(c.Name, new Point(nx, ny));
        }
    }

    private void DrawRemainBadge(DrawingContext ctx, Strip st, double ox)
    {
        if (!st.ShowRemain || st.RemainText == null)
        {
            return;
        }

        var bx = RemainX + ox;
        var by = RemainY;
        var cx = bx + RemainW / 2.0;
        var cy = by + RemainH / 2.0;

        // 剩余节数变化时：一圈短促的主题色光晕（轻量反馈，不打扰课堂）
        if (st.RemainPulseAt > 0)
        {
            var dt = _now - st.RemainPulseAt;
            if (dt >= 0 && dt < RemainPulseMs)
            {
                var q = dt / (double)RemainPulseMs;
                var haloR = 24.0 + 10.0 * EaseOutCubic(q);
                using (ctx.PushOpacity((1 - q) * (1 - q)))
                {
                    ctx.DrawEllipse(_remainGlow, null, new Point(cx, cy), haloR, haloR * 0.72);
                }
            }
        }

        // 最后一节：暖金色小星芒在右上角轻轻呼吸
        if (st.Remaining == 1)
        {
            var tw = 0.5 + 0.5 * Math.Sin(_now * 0.0044);
            var sx = bx + RemainW - 5.6;
            var sy = by + 4.2;
            var sr = 2.4 + 1.0 * tw;
            ctx.DrawLine(SparkPen, new Point(sx - sr, sy), new Point(sx + sr, sy));
            ctx.DrawLine(SparkPen, new Point(sx, sy - sr), new Point(sx, sy + sr));
            ctx.DrawLine(SparkPen, new Point(sx - sr * 0.45, sy - sr * 0.45), new Point(sx + sr * 0.45, sy + sr * 0.45));
            ctx.DrawLine(SparkPen, new Point(sx - sr * 0.45, sy + sr * 0.45), new Point(sx + sr * 0.45, sy - sr * 0.45));
        }

        // 小胶囊本体：轻投影 + 主题色玻璃 + 顶部镜面高光
        var badgeRect = new Rect(bx, by, RemainW, RemainH);
        ctx.DrawRectangle(_pillShadow, null, badgeRect.Translate(new Vector(0, 1.2)), RemainR, RemainR);
        ctx.DrawRectangle(_remainFill, null, badgeRect, RemainR, RemainR);
        ctx.DrawRectangle(null, _remainBorderPen, badgeRect, RemainR, RemainR);
        ctx.DrawLine(_pillTopPen, new Point(bx + 10, by + 1.5), new Point(bx + RemainW - 10, by + 1.5));

        // 底部纤细进度：白轨 + 主题色流光 + 端点（星芒/雪点/光珠只在端点附近，不铺满整个胶囊）
        var tx = bx + 8.5;
        var tw2 = RemainW - 17.0;
        var ty = by + RemainH - 4.8;
        ctx.DrawLine(_remainTrackPen, new Point(tx, ty), new Point(tx + tw2, ty));
        var frac = st.Remaining <= 0
            ? 1.0
            : Math.Clamp(st.Remaining / (double)Math.Max(1, st.Snap.TotalLessons), 0.06, 1.0);
        var ex = tx + tw2 * frac;
        var effect = Math.Clamp(Tune.ProgressEffect, 0, 3);
        if (frac > 0.004)
        {
            if (effect != 3)
            {
                ctx.DrawLine(_remainGlowPen, new Point(tx, ty), new Point(ex, ty));
            }

            ctx.DrawLine(_remainFillPen, new Point(tx, ty), new Point(ex, ty));
            var sec = _now / 1000.0;
            if (effect == 1)
            {
                var snow = 0.5 + 0.5 * Math.Sin(sec * 3.2);
                ctx.DrawEllipse(AlphaWhiteBrush((int)(150 + 90 * snow)), null, new Point(ex, ty - 2.2), 1.2, 1.2);
                ctx.DrawEllipse(AlphaWhiteBrush((int)(100 + 80 * (1 - snow))), null, new Point(Math.Max(tx, ex - 5.5), ty - 4.0 - 0.8 * snow), 1.0, 1.0);
            }
            else if (effect == 2)
            {
                // 端点四角小星：只在进度末端闪烁，不再沿进度条铺三颗星制造噪声
                var twk = 0.5 + 0.5 * Math.Sin(sec * 4.0);
                var sr = 2.4 + 1.1 * twk;
                ctx.DrawEllipse(AlphaWhiteBrush((int)(60 + 90 * twk)), null, new Point(ex, ty), 3.4, 3.4);
                ctx.DrawLine(SparkPen, new Point(ex - sr, ty), new Point(ex + sr, ty));
                ctx.DrawLine(SparkPen, new Point(ex, ty - sr), new Point(ex, ty + sr));
                ctx.DrawLine(SparkPen, new Point(ex - sr * 0.4, ty - sr * 0.4), new Point(ex + sr * 0.4, ty + sr * 0.4));
                ctx.DrawLine(SparkPen, new Point(ex - sr * 0.4, ty + sr * 0.4), new Point(ex + sr * 0.4, ty - sr * 0.4));
            }
            else
            {
                ctx.DrawEllipse(_remainGlow, null, new Point(ex, ty), 4.6, 4.6);
                ctx.DrawEllipse(BeautyPaint.WhiteBrush, null, new Point(ex, ty), 1.7, 1.7);
            }
        }

        // 文字略上移，给底部进度条留出呼吸空间；按墨迹居中
        var tf = st.RemainText;
        var tyText = by + (RemainH - 7.0) / 2.0 - tf.Height / 2.0 + 0.2;
        ctx.DrawText(tf, new Point(bx + (RemainW - tf.Width) / 2.0, Math.Clamp(tyText, by - 1.0, by + 10.0)));
    }

    /// <summary>课间在胶囊内横向展开未上课程：左侧紧凑休息状态，右侧单行课程轨，全部落在 480×46 内，不遮课件。</summary>
    private void DrawRailScene(DrawingContext ctx, Strip st, ExpandedView view, string toneKey)
    {
        EnsureThemeBrushes(toneKey);

        // 左侧：休息类型 + 未上节数 / 倒计时
        ctx.DrawEllipse(_expNextGlow, null, new Point(17.5, 13.6), 6.2, 6.2);
        ctx.DrawEllipse(_railAccentDot, null, new Point(17.5, 13.6), 2.3, 2.3);
        if (st.RailTitleText is { } title)
        {
            ctx.DrawText(title, new Point(25.0, 13.6 - title.Height / 2.0 + 0.1));
        }

        if (st.RailCountText is { } count)
        {
            ctx.DrawText(count, new Point(RailHeaderRight - count.Width, 13.6 - count.Height / 2.0 + 0.1));
        }

        if (st.RailValueText is { } value)
        {
            ctx.DrawText(value, new Point(15.0, 18.2));
        }

        ctx.DrawLine(ZoneDividerPen, new Point(RailDividerX, 11.0), new Point(RailDividerX, 35.0));

        var totalCount = Math.Min(view.Count, view.Cells.Count);
        if (totalCount <= 0)
        {
            return;
        }

        // 极端情况（如一天排了几十节课）也要保证可读：最多显示 14 格（单字格宽 ≥20px），超出的部分
        // 用末尾省略号收起，避免旧逻辑因 cellW < 8 直接 return 导致整个课间展开区空白，也避免格子挤成一条。
        const int maxFit = 14;
        var truncated = totalCount > maxFit;
        var n = Math.Min(totalCount, maxFit);
        var gap = n <= 6 ? 6.0 : n <= 9 ? 5.0 : n <= 12 ? 4.0 : 3.0;
        var maxCell = n <= 2 ? 54.0 : n <= 4 ? 48.0 : n <= 6 ? 40.0 : n <= 9 ? 34.0 : 28.0;
        var cellW = Math.Min(maxCell, (RailW - (n - 1) * gap) / n);
        if (cellW < 8.0)
        {
            return;
        }

        var total = n * cellW + (n - 1) * gap;
        var x0 = RailX + (RailW - total) / 2.0;
        var withTime = view.Cells[0].Time != null && !truncated;
        var drawCells = truncated ? n - 1 : n;
        for (var i = 0; i < drawCells; i++)
        {
            var rect = new Rect(x0 + i * (cellW + gap), RailCellY, cellW, RailCellH);
            DrawRailCell(ctx, view.Cells[i], rect, cellW, withTime);
        }

        if (truncated)
        {
            var rect = new Rect(x0 + (n - 1) * (cellW + gap), RailCellY, cellW, RailCellH);
            ctx.DrawRectangle(_expCellFill, _expCellBorder, rect, RailCellR, RailCellR);
            var more = FittedText("…", 15.0, 11.0, cellW - 2.0, 20.0, RailHintText, FontWeight.Bold, out _);
            if (more != null)
            {
                ctx.DrawText(more, new Point(rect.X + (rect.Width - more.Width) / 2.0, rect.Y + (rect.Height - more.Height) / 2.0));
            }
        }

        if (SheenActive)
        {
            // 展开轨道的镜面流光同样裁切在胶囊圆角内，避免扫过圆角外溢出
            using (ctx.PushClip(new RoundedRect(new Rect(CapX + 1, CapY + 1, CapW - 2, CapH - 2), Radius - 1)))
            {
                DrawSheen(ctx, CapW);
            }
        }
    }

    private void DrawRailCell(DrawingContext ctx, ExpandedCell cell, Rect rect, double cellW, bool withTime)
    {
        if (cell.Next)
        {
            var tw = Tune.Glow ? 0.5 + 0.5 * Math.Sin(_now * 0.0046) : 0.7;
            ctx.DrawRectangle(_expNextGlow, null, rect.Inflate(0.9 + 0.35 * tw), RailCellR + 1.2, RailCellR + 1.2);
            ctx.DrawRectangle(_expNextFill, _expNextBorder, rect, RailCellR, RailCellR);
            ctx.DrawLine(_expTopGlintPen, new Point(rect.X + Math.Min(8.0, cellW * 0.22), rect.Y + 1.5),
                new Point(rect.Right - Math.Min(8.0, cellW * 0.22), rect.Y + 1.5));
            if (cellW >= 42.0)
            {
                var dx = rect.Right - 8.0;
                var dy = rect.Y + 8.0;
                ctx.DrawEllipse(_expNextGlow, null, new Point(dx, dy), 4.0 + 0.6 * tw, 4.0 + 0.6 * tw);
                ctx.DrawEllipse(_railAccentDot, null, new Point(dx, dy), 1.5, 1.5);
            }
        }
        else
        {
            ctx.DrawRectangle(_expCellFill, _expCellBorder, rect, RailCellR, RailCellR);
        }

        if (cell.Name != null)
        {
            if (withTime && cell.Time != null)
            {
                ctx.DrawText(cell.Name, new Point(rect.X + (cellW - cell.Name.Width) / 2.0, rect.Y + 2.0));
                ctx.DrawText(cell.Time, new Point(rect.X + (cellW - cell.Time.Width) / 2.0, rect.Y + 23.2));
            }
            else
            {
                ctx.DrawText(cell.Name, new Point(rect.X + (cellW - cell.Name.Width) / 2.0,
                    rect.Y + (RailCellH - cell.Name.Height) / 2.0 + 0.3));
            }
        }
    }

    /// <summary>放学后 / 今日无课时在右侧区域画出明日课表预告：明日前几节缩写 + 「明日 N 节」。</summary>
    private void DrawTomorrowPreview(DrawingContext ctx, Strip st, double rightSpan, double ox)
    {
        var centerX = RightStart + rightSpan / 2.0 + ox;
        if (st.TomorrowShowCount <= 0)
        {
            DrawSideHint(ctx, centerX, 23.0, "明天没课", 11.6, 192);
            return;
        }

        var n = Math.Clamp(st.TomorrowShowCount, 1, Math.Min(st.Tomorrow.Length, 4));
        var span = rightSpan / n;
        for (var i = 0; i < n; i++)
        {
            var c = st.Tomorrow[i];
            if (c?.Name == null)
            {
                continue;
            }

            var cx = RightStart + i * span + span / 2.0 + ox;
            var ny = InkTop(c.Name, c.NameSize, 14.7, true);
            ctx.DrawText(c.Name, new Point(cx - c.Name.Width / 2.0, Math.Clamp(ny, 0.0, 6.0)));
        }

        if (st.TomorrowLabel != null)
        {
            var ly = MetaCenterY - (st.TomorrowLabel.Baseline - 0.42 * st.TomorrowLabelSize);
            ctx.DrawText(st.TomorrowLabel, new Point(centerX - st.TomorrowLabel.Width / 2.0, Math.Clamp(ly, 18.0, 29.0)));
        }
    }

    private void DrawDateStamp(DrawingContext ctx, double ox)
    {
        var now = OrbitClock.Now;
        var cx = LeftStart + (LeftZoneEnd - LeftStart) / 2.0 + ox;
        DrawSideHint(ctx, cx, 15.8, CnWeekday(now.DayOfWeek), 13.6, 236);
        DrawSideHint(ctx, cx, 32.2, Greeting(now), 10.2, 164);
    }

    private void DrawStrip(DrawingContext ctx, Strip st, double ox, string? toneKey = null)
    {
        EnsureThemeBrushes(toneKey ?? ToneKey(st));
        var cfg = BeautyConfig.Current;
        var style = Math.Clamp(cfg.ScheduleStyle, 0, 3);
        var lc = st.LeftCount;
        var rc = st.RightCount;
        var leftSpan = LeftZoneEnd - LeftStart;
        var rightSpan = (st.ShowTomorrow && !st.ShowRemain ? RightZoneRightWide : RightZoneRight) - RightStart;

        if (style == 0)
        {
            if (lc > 0)
            {
                ctx.DrawLine(ZoneDividerPen, new Point(DividerLeftX + ox, 12.0), new Point(DividerLeftX + ox, 34.0));
            }

            if (rc > 0 || st.ShowTomorrow)
            {
                ctx.DrawLine(ZoneDividerPen, new Point(DividerRightX + ox, 12.0), new Point(DividerRightX + ox, 34.0));
            }
        }
        else if (style == 2)
        {
            // 分段卡片：左（已上）/ 中（当前）/ 右（未上）各自成一张轻卡片，透明透出主界面
            if (lc > 0)
            {
                ctx.DrawRectangle(_segmentFill, _segmentBorderPen, new Rect(6.0 + ox, 4.0, 94.0, 38.0), 14.0, 14.0);
            }

            if (rc > 0 || st.ShowTomorrow)
            {
                ctx.DrawRectangle(_segmentFill, _segmentBorderPen,
                    new Rect(RightStart - 5.0 + ox, 4.0, rightSpan + 9.0, 38.0), 14.0, 14.0);
            }
        }

        // 中心主胶囊：经典为深色玻璃底 + 主色光晕；极简/分段/霓虹各有独立画法
        var pill = new Rect(CenterX + ox, CenterY, CenterW, CenterH);
        if (style == 0)
        {
            ctx.DrawRectangle(_pillShadow, null, new Rect(pill.X, pill.Y + 1.2, pill.Width, pill.Height), CenterR, CenterR);
            var glowK = Tune.Glow ? 1.0 + 0.055 * Math.Sin(_now * 0.0038) : 1.0;
            ctx.DrawRectangle(_pillGlow, null, pill.Inflate(1.4 * glowK), CenterR + 1.2, CenterR + 1.2);
            ctx.DrawRectangle(_pillFill, null, pill, CenterR, CenterR);
            ctx.DrawRectangle(null, _pillBorder, pill, CenterR, CenterR);
            ctx.DrawLine(_pillTopPen, new Point(pill.X + CenterR, pill.Y + 1.5), new Point(pill.Right - CenterR, pill.Y + 1.5));
        }
        else if (style == 2)
        {
            // 分段卡片：当前课程用更圆润的小卡片 + 淡主色底，三段等高对齐
            var segPill = new Rect(pill.X, 4.0, pill.Width, 38.0);
            ctx.DrawRectangle(_pillFill, null, segPill, 14.0, 14.0);
            ctx.DrawRectangle(null, _segmentBorderPen, segPill, 14.0, 14.0);
            ctx.DrawLine(_pillTopPen, new Point(segPill.X + 16.0, segPill.Y + 1.3), new Point(segPill.Right - 16.0, segPill.Y + 1.3));
        }
        else if (style == 3)
        {
            // 霓虹流光：主胶囊与整条外框同色描边
            ctx.DrawRectangle(_pillGlow, null, pill.Inflate(1.4), CenterR + 1.2, CenterR + 1.2);
            ctx.DrawRectangle(_pillFill, null, pill, CenterR, CenterR);
            ctx.DrawRectangle(null, _neonGlowPen, pill.Deflate(1.2), CenterR - 1.2, CenterR - 1.2);
            ctx.DrawRectangle(null, _neonPen, pill, CenterR, CenterR);
        }
        // style == 1 极简纯文字：不画中心胶囊底/描边，直接在主界面上排字

        // 左侧：已上课程；一节都还没上时显示日期章
        if (lc > 0)
        {
            var hasLeft = false;
            for (var i = 0; i < lc; i++)
            {
                if (st.Left[i] != null && !st.Left[i].Placeholder)
                {
                    hasLeft = true;
                    break;
                }
            }

            if (!hasLeft)
            {
                DrawDateStamp(ctx, ox);
            }
            else
            {
                var span = leftSpan / lc;
                for (var j = 0; j < lc; j++)
                {
                    var cell = st.Left[j];
                    if (cell == null || cell.Placeholder)
                    {
                        continue;
                    }

                    DrawCell(ctx, cell, LeftStart + j * span + span / 2.0, ox);
                }
            }
        }

        // 右侧：未上课程；放学后 / 今日无课时改为明日课表预告
        if (rc > 0 || st.ShowTomorrow)
        {
            if (st.ShowTomorrow)
            {
                DrawTomorrowPreview(ctx, st, rightSpan, ox);
            }
            else
            {
                var hasRight = false;
                for (var k = 0; k < rc; k++)
                {
                    if (st.Right[k] != null && !st.Right[k].Placeholder)
                    {
                        hasRight = true;
                        break;
                    }
                }

                var span = rightSpan / rc;
                if (!hasRight)
                {
                    // 今日无课时 HasCenter 仍为 true（中间显示「今天没课」），这里要按课程数判断，
                    // 否则右侧会误写成「今日课程已结束」，与中间的「今天没课」矛盾。
                    var hint = st.Snap.Lessons.Count == 0
                        ? (OrbitClock.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? "周末愉快" : "今天没课")
                        : st.Snap.Mode == BeautyLessonMode.AfterSchool
                            ? "今日课程结束"
                            : st.Snap.Mode is BeautyLessonMode.OnClass or BeautyLessonMode.Prepare
                                ? "今日最后一节"
                                : "今日课程已结束";
                    DrawSideHint(ctx, RightStart + rightSpan / 2.0 + ox, 23.0, hint, Math.Min(12.2, Math.Max(10.0, span * 1.35)), 188);
                }
                else
                {
                    for (var l = 0; l < rc; l++)
                    {
                        var cx = RightStart + l * span + span / 2.0;
                        if (st.Right[l] == null || st.Right[l].Placeholder)
                        {
                            DrawSideHint(ctx, cx + ox, 23.0, "无课", 11.2, 104);
                        }
                        else
                        {
                            DrawCell(ctx, st.Right[l], cx, ox);
                        }
                    }

                    if (style != 1 && st.Right[0] != null && !st.Right[0].Placeholder && !cfg.ShowFutureTime && st.Right[0].Time == null)
                    {
                        // 隐藏时间点时，在下一节下方保留一条主题色短线，明确“下一节从这里开始”；
                        // 调课节即使隐藏时间点也会显示「调课」小字，此时不再画底线，避免压住文字。
                        var markCx = RightStart + span / 2.0 + ox;
                        var pulse = IsDynamic(st.Snap.Mode) ? 0.5 + 0.5 * Math.Sin(_now * 0.0038) : 1.0;
                        var half = Math.Min(5.0 + 1.4 * pulse, span * 0.30);
                        ctx.DrawLine(_nextMarkPen, new Point(markCx - half, 38.8), new Point(markCx + half, 38.8));
                    }
                }
            }
        }

        DrawRemainBadge(ctx, st, ox);

        // 徽章：经典 / 分段 / 霓虹为实心珠宝圆；极简纯文字缩成一枚细主题竖条，不抢视线
        if (style == 1)
        {
            if (cfg.ShowBadge)
            {
                ctx.DrawRectangle(_minimalBarFill, null, new Rect(CenterX + 11.0 + ox, 12.0, 3.2, 22.0), 1.6, 1.6);
            }
        }
        else if (cfg.ShowBadge)
        {
            var bcx = BadgeCx + ox;
            var bcy = BadgeCy;
            var haloR = BadgeR + 3.2 + (Tune.Glow ? 0.7 * Math.Sin(_now * 0.0042) : 0.0);
            ctx.DrawEllipse(_badgeHalo, null, new Point(bcx, bcy), haloR, haloR);
            ctx.DrawEllipse(_badgeFill, null, new Point(bcx, bcy), BadgeR, BadgeR);
            ctx.DrawEllipse(null, _badgeBorder, new Point(bcx, bcy), BadgeR - 0.55, BadgeR - 0.55);
            ctx.DrawEllipse(_badgeSpec, null, new Point(bcx - 5.0, bcy - 6.2), 1.5, 1.5);
            if (st.CenterCharText != null)
            {
                var cc = st.CenterCharText;
                var y = bcy - (cc.Baseline - 0.43 * st.CenterCharSize);
                y = Math.Clamp(y, bcy - BadgeR + 1.0, Math.Max(bcy - BadgeR + 1.0, bcy + BadgeR - cc.Height - 1.0));
                ctx.DrawText(cc, new Point(bcx - cc.Width / 2.0, y));
            }
        }

        // 极简样式没有圆徽章占位；关闭徽章时同样左移利用空白（与 ApplyCenterText 的可用宽度保持一致）
        var textX = CenterTextLeft(cfg);

        // 中心上行：科目在左、倒计时右对齐；按真实基线做视觉居中，二者永不重叠
        if (st.TitleText != null)
        {
            var titleY = Row1CenterY - (st.TitleText.Baseline - (HasCjk(st.Title) ? 0.43 : 0.36) * st.TitleSize);
            ctx.DrawText(st.TitleText, new Point(textX + ox, Math.Clamp(titleY, 0.0, 6.0)));
        }

        if (st.ValueText != null)
        {
            var v = st.ValueText;
            var valueY = Row1CenterY - (v.Baseline - (HasCjk(st.Value) ? 0.43 : 0.36) * st.ValueSize);
            ctx.DrawText(v, new Point(CenterRight + ox - v.Width, Math.Clamp(valueY, 0.0, 6.0)));
        }

        // 中心下行：节次 · 起止 · 距下课（或课间的下一节全称）
        if (st.LabelText != null)
        {
            var m = st.LabelText;
            var metaY = MetaCenterY - (m.Baseline - 0.42 * st.LabelSize);
            ctx.DrawText(m, new Point(textX + ox, Math.Clamp(metaY, 18.0, 29.0)));
        }
    }

    private void RenderCore(DrawingContext ctx)
    {
        var st = _strip;
        var style = Math.Clamp(BeautyConfig.Current.ScheduleStyle, 0, 3);
        if (st != null)
        {
            // 先按当前状态/主题刷新霓虹描边，避免换状态首帧外框仍用上一套颜色
            EnsureThemeBrushes(ToneKey(st));
        }

        var outer = new Rect(CapX, CapY, CapW, CapH);
        if (style == 0)
        {
            // 经典：透明玻璃轮廓（与主界面同透明，仅极淡描边 + 顶部高光）
            BeautyPaint.DrawGlassRect(ctx, outer, Radius, 0, 0.42, TopBand);
        }
        else if (style == 3 && _neonPen.Brush != null)
        {
            // 霓虹流光：透明底 + 主色柔光描边，静态时不产生额外动画
            ctx.DrawRectangle(null, _neonGlowPen, outer.Deflate(1.4), Radius - 1.4, Radius - 1.4);
            ctx.DrawRectangle(null, _neonPen, outer, Radius, Radius);
        }

        if (st == null)
        {
            return;
        }

        // 过渡期间新旧两份内容统一使用当前状态的一套画材，避免每帧来回重建 Brush / Pen
        var toneKey = ToneKey(st);
        var p = Math.Clamp(_expandProgress, 0, 1);
        var rail = st.Expanded ?? _railView;
        if (p <= 0.002 || rail == null || rail.Count <= 0)
        {
            // 静止紧凑态：内容天然在胶囊内，省掉每帧裁剪蒙版层
            DrawCompactScene(ctx, st, toneKey);
        }
        else if (p >= 0.998)
        {
            DrawRailScene(ctx, st, rail, toneKey);
        }
        else
        {
            // 横向展开 / 收起：紧凑条淡出，未上课程轨从左向右擦出，始终限制在 480×46 胶囊内
            var ease = EaseOutCubic(p);
            var compactOp = Math.Clamp(1.0 - p / 0.55, 0, 1);
            if (compactOp > 0.01)
            {
                using (ctx.PushOpacity(compactOp))
                {
                    DrawCompactScene(ctx, st, toneKey);
                }
            }

            var revealW = CapW * ease;
            if (revealW > 1.0)
            {
                using (ctx.PushClip(new Rect(CapX, CapY, revealW, CapH)))
                using (ctx.PushTransform(Matrix.CreateTranslation((1.0 - ease) * 18.0, 0)))
                {
                    DrawRailScene(ctx, st, rail, toneKey);
                }
            }
        }

        // 进度显示：经典 / 分段 / 霓虹沿用外圈彗星；极简纯文字改成贴底细进度线，不再套一圈外框
        var frac = Math.Clamp(RingProgress(st), 0, 1);
        if (style == 1)
        {
            const double lineY = 44.4;
            const double x0 = 14.0;
            const double x1 = 466.0;
            ctx.DrawLine(MinimalTrackPen, new Point(x0, lineY), new Point(x1, lineY));
            if (frac > 0.002)
            {
                ctx.DrawLine(_nextMarkPen, new Point(x0, lineY), new Point(x0 + (x1 - x0) * frac, lineY));
            }
        }
        else
        {
            DrawOuterComet(ctx, st, frac, ControlWidth);
        }
    }

    private void DrawCompactScene(DrawingContext ctx, Strip st, string toneKey)
    {
        if (_prevStrip != null || SheenActive)
        {
            // 换课滑动 / 镜面流光期间裁切到胶囊内部，保证过渡内容不溢出玻璃胶囊
            using (ctx.PushClip(new RoundedRect(new Rect(CapX + 1, CapY + 1, CapW - 2, CapH - 2), Radius - 1)))
            {
                if (_prevStrip != null)
                {
                    var p = Math.Clamp((_now - _transStart) / (double)TransMs, 0, 1);
                    var off = 34.0;

                    // 旧课表向左滑出并淡出（0 → 47%）：不留残影、不重叠
                    if (p < 0.47)
                    {
                        var q = Math.Clamp(p / 0.47, 0, 1);
                        var op = Math.Clamp(1 - q * q, 0.02, 1);
                        using (ctx.PushOpacity(op))
                        {
                            DrawStrip(ctx, _prevStrip, -off * EaseOutCubic(q), toneKey);
                        }
                    }

                    // 新课表从右侧滑入并淡入（43% → 100%）
                    if (p > 0.43)
                    {
                        var q = Math.Clamp((p - 0.43) / 0.57, 0, 1);
                        var op = Math.Clamp(1 - (1 - q) * (1 - q), 0, 1);
                        using (ctx.PushOpacity(op))
                        {
                            var settle = CubicBezier.OutSoft.Ease(q);
                            DrawStrip(ctx, st, off * (1 - settle), toneKey);
                        }
                    }
                }
                else
                {
                    DrawStrip(ctx, st, 0, toneKey);
                }

                DrawSheen(ctx, CapW);
            }
        }
        else
        {
            DrawStrip(ctx, st, 0, toneKey);
        }
    }

    public override void Render(DrawingContext ctx)
    {
        try
        {
            RenderCore(ctx);
        }
        catch
        {
            // 绘制异常吞掉，绝不影响宿主
        }
    }
}