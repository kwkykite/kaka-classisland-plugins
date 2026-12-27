using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using OrbitSchedule.Services;

namespace OrbitSchedule.Controls;

public sealed record InfoItem(string Tag, string Text);

/// <summary>
/// 星轨信息轮播底座（320×46 大字号单行烟熏玻璃胶囊）：左侧分类胶囊 + 中间标题（放不下自动两行完整展示）+ 右侧页码 + 底部彗星光点进度条。
/// 每 WidgetSeconds 秒以轻回弹缓动切换一条，切换时带镜面高光扫过；字体、页码与画笔全部预缓存，
/// 由显示器 vsync 驱动（帧率跟随设置），脱离界面即停表。
/// </summary>
public abstract class InfoCarouselControl : Control
{
    public const double ControlWidth = 320;
    public const double ControlHeight = 46;
    private const double Radius = 19.0;
    private const double AnimSec = 0.48;
    private readonly OrbitFrameTicker _ticker = new();
    protected readonly List<InfoItem> Items = new();
    private readonly List<List<FormattedText>> _textCache = new();
    private readonly List<bool> _twoLineCache = new();
    private readonly List<FormattedText> _tags = new();
    private readonly List<FormattedText> _pages = new();
    private bool _textReady;
    private int _textLookVer = -1;
    private double _safeMaxW = 180;
    private bool _attached;

    private int _index;
    private int _prev = -1;
    private double _elapsed;
    private double _anim = 1;
    private double _lastFrameMs;
    private double _nextPaintMs;
    private double _frameSec;
    private int _lookVer = -1;
    private IBrush _accentBrush = Brushes.Transparent;
    private IBrush _accentLightBrush = Brushes.Transparent;
    private IPen _pillBorder = new Pen(Brushes.Transparent);
    private IBrush _pillFill = Brushes.Transparent;
    private IBrush _dotGlow = Brushes.Transparent;
    private IPen _trackDarkPen = new Pen(new SolidColorBrush(Color.FromArgb(120, 0, 0, 0)), 5.4) { LineCap = PenLineCap.Round };
    private IPen _trackPen = new Pen(new SolidColorBrush(Color.FromArgb(86, 255, 255, 255)), 3.0) { LineCap = PenLineCap.Round };
    private IPen _progressPen = new Pen(Brushes.Transparent, 4.0) { LineCap = PenLineCap.Round };
    private IPen _progressGlowPen = new Pen(Brushes.Transparent, 10.0) { LineCap = PenLineCap.Round };
    private IPen _progressGlintPen = new Pen(new SolidColorBrush(Color.FromArgb(150, 255, 255, 255)), 1.1) { LineCap = PenLineCap.Round };
    private IBrush _shimmerBrush = Brushes.Transparent;
    private Geometry? _topBand;
    private static readonly IBrush White = new SolidColorBrush(Colors.White);
    private static readonly IBrush Dimmer = new SolidColorBrush(Color.FromArgb(150, 255, 255, 255));
    private static readonly IPen TopGlintPen = new Pen(new SolidColorBrush(Color.FromArgb(56, 255, 255, 255)), 0.85)
    {
        LineCap = PenLineCap.Round
    };
    private static readonly IPen SparkGlintPen = new Pen(new SolidColorBrush(Color.FromArgb(235, 255, 255, 255)), 1.0)
    {
        LineCap = PenLineCap.Round
    };
    private static readonly IBrush SheenBrush = new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 0.5, RelativeUnit.Relative),
        EndPoint = new RelativePoint(1, 0.5, RelativeUnit.Relative),
        GradientStops =
        {
            new GradientStop(Color.FromArgb(0, 255, 255, 255), 0.0),
            new GradientStop(Color.FromArgb(42, 255, 255, 255), 0.5),
            new GradientStop(Color.FromArgb(0, 255, 255, 255), 1.0)
        }
    };

    protected InfoCarouselControl()
    {
        Width = ControlWidth;
        Height = ControlHeight;
        ClipToBounds = true;
    }

    protected abstract void LoadItems();

    protected void EnsureItems()
    {
        try
        {
            LoadItems();
        }
        catch
        {
            // 数据源失败时保留现有条目
        }
    }

    protected void SetItems(List<InfoItem> items)
    {
        if (items.Count == 0)
        {
            return;
        }

        // 数据源周期刷新时内容没变就不打断轮播；内容有更新则尽量停在用户正在看的那一条，不跳回第 1 条
        var hadItems = Items.Count > 0;
        var prevItem = hadItems && _index >= 0 && _index < Items.Count ? Items[_index] : null;
        if (prevItem != null && items.Count == Items.Count && items.SequenceEqual(Items))
        {
            return;
        }

        Items.Clear();
        Items.AddRange(items);
        var mapped = prevItem != null ? Items.IndexOf(prevItem) : -1;
        if (mapped >= 0)
        {
            _index = mapped;
            _prev = -1;
            _anim = 1;
        }
        else
        {
            if (_index >= Items.Count)
            {
                _index = 0;
            }

            _prev = -1;
            _elapsed = 0;
            _anim = 1;
        }

        _textReady = false;
        _nextPaintMs = 0;
        UpdateTicker();
        InvalidateVisual();
    }

    protected override void OnAttachedToVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _attached = true;
        EnsureItems();
        var now = OrbitFrameTicker.NowMs();
        _lastFrameMs = now;
        _frameSec = now / 1000.0;
        _nextPaintMs = 0;
        BeautyConfig.Changed -= OnBeautyChanged;
        BeautyConfig.Changed += OnBeautyChanged;
        _ticker.Attach(this);
        UpdateTicker();
        InvalidateVisual();
    }

    protected override void OnDetachedFromVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        _attached = false;
        BeautyConfig.Changed -= OnBeautyChanged;
        _ticker.Detach();
        base.OnDetachedFromVisualTree(e);
    }

    private void OnBeautyChanged()
    {
        _nextPaintMs = 0;
        InvalidateVisual();
    }

    private void UpdateTicker()
    {
        if (!_attached || Items.Count <= 1)
        {
            _ticker.Stop();
            return;
        }

        _ticker.Start(OnFrame);
    }

    /// <summary>显示器 vsync 回调：按设置帧率节流，光点呼吸、进度流光与回弹切换全部高帧驱动。</summary>
    private void OnFrame()
    {
        try
        {
            if (!_attached || Items.Count <= 1)
            {
                _ticker.Stop();
                return;
            }

            var nowMs = OrbitFrameTicker.NowMs();
            if (!_ticker.ShouldPaint(nowMs, BeautyConfig.FrameCap, ref _nextPaintMs))
            {
                return;
            }

            var dt = Math.Clamp((nowMs - _lastFrameMs) / 1000.0, 0, 0.4);
            _lastFrameMs = nowMs;
            _frameSec = nowMs / 1000.0;

            var span = Math.Max(3, Tune.WidgetSeconds);
            _elapsed += dt;
            if (_elapsed >= span)
            {
                _elapsed %= span;
                _prev = _index;
                _index = (_index + 1) % Items.Count;
                _anim = 0;
            }
            else if (_anim < 1)
            {
                _anim = Math.Min(1, _anim + dt / AnimSec);
            }

            InvalidateVisual();
        }
        catch
        {
            // 单帧异常不影响宿主
        }
    }

    private void EnsurePaint()
    {
        if (_lookVer == BeautyPaint.LookVersion)
        {
            return;
        }

        _lookVer = BeautyPaint.LookVersion;
        var a = BeautyPaint.WidgetAccent;
        var light = Color.FromRgb(
            (byte)Math.Min(255, a.R + (255 - a.R) * 0.62),
            (byte)Math.Min(255, a.G + (255 - a.G) * 0.62),
            (byte)Math.Min(255, a.B + (255 - a.B) * 0.62));
        _accentBrush = new SolidColorBrush(a);
        _accentLightBrush = new SolidColorBrush(light);
        _pillFill = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(Color.FromArgb(92, a.R, a.G, a.B), 0.0),
                new GradientStop(Color.FromArgb(40, a.R, a.G, a.B), 0.6),
                new GradientStop(Color.FromArgb(26, 255, 255, 255), 1.0)
            }
        };
        _pillBorder = new Pen(new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(Color.FromArgb(196, 255, 255, 255), 0.0),
                new GradientStop(Color.FromArgb(136, a.R, a.G, a.B), 1.0)
            }
        }, 1.15);
        _dotGlow = new RadialGradientBrush
        {
            GradientStops =
            {
                new GradientStop(Color.FromArgb(128, a.R, a.G, a.B), 0.0),
                new GradientStop(Color.FromArgb(38, a.R, a.G, a.B), 0.58),
                new GradientStop(Color.FromArgb(0, a.R, a.G, a.B), 1.0)
            }
        };
        // 底部进度条：深色凹槽 + 亮白轨道，让未读部分也清晰可辨
        _trackDarkPen = new Pen(new SolidColorBrush(Color.FromArgb(120, 0, 0, 0)), 5.4) { LineCap = PenLineCap.Round };
        _trackPen = new Pen(new SolidColorBrush(Color.FromArgb(86, 255, 255, 255)), 3.0) { LineCap = PenLineCap.Round };
        var progressBrush = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0.5, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1, 0.5, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(Color.FromArgb(205, a.R, a.G, a.B), 0.0),
                new GradientStop(Color.FromArgb(245, a.R, a.G, a.B), 0.55),
                new GradientStop(light, 1.0)
            }
        };
        _progressPen = new Pen(progressBrush, 4.0) { LineCap = PenLineCap.Round };
        _progressGlowPen = new Pen(new SolidColorBrush(Color.FromArgb(150, a.R, a.G, a.B)), 10.0) { LineCap = PenLineCap.Round };
        _shimmerBrush = new RadialGradientBrush
        {
            GradientStops =
            {
                new GradientStop(Color.FromArgb(210, 255, 255, 255), 0.0),
                new GradientStop(Color.FromArgb(120, 255, 255, 255), 0.42),
                new GradientStop(Color.FromArgb(0, 255, 255, 255), 1.0)
            }
        };
        _topBand = BeautyPaint.BuildTopBand(new Rect(0, 1, ControlWidth, ControlHeight - 2), Radius, 0.42);
    }

    private void EnsureTexts()
    {
        if (_textReady && _textCache.Count == Items.Count && _textLookVer == BeautyPaint.LookVersion)
        {
            return;
        }

        _textLookVer = BeautyPaint.LookVersion;

        _textCache.Clear();
        _twoLineCache.Clear();
        _tags.Clear();
        _pages.Clear();
        for (var i = 0; i < Items.Count; i++)
        {
            var it = Items[i];
            _tags.Add(BeautyPaint.Text(it.Tag, 12.8, White, FontWeight.Bold));
            _pages.Add(BeautyPaint.Text($"{i + 1}/{Items.Count}", 11.2, Dimmer, FontWeight.Medium));
        }

        // 标题宽度必须按每条自己的标签胶囊 / 页码宽度算：旧逻辑固定按 208px 排版，
        // 「冷知识」等 3 字标签或两位数页码时文字会压到右侧页码上；这里取全部条目里最窄的可用宽度统一排版。
        var safeMaxW = double.MaxValue;
        for (var i = 0; i < Items.Count; i++)
        {
            var badgeW = Math.Clamp(_tags[i].Width + 22, 48, 74);
            var textX = 11 + badgeW + 10;
            var pageX = ControlWidth - 12 - _pages[i].Width;
            safeMaxW = Math.Min(safeMaxW, Math.Max(80, pageX - 9 - textX));
        }

        _safeMaxW = double.IsFinite(safeMaxW) && safeMaxW > 0 ? Math.Min(200, safeMaxW) : 180;
        for (var i = 0; i < Items.Count; i++)
        {
            BuildCaption(Items[i].Text, _safeMaxW, out var lines, out var twoLine);
            _textCache.Add(lines);
            _twoLineCache.Add(twoLine);
        }

        _textReady = true;
    }

    /// <summary>把字符串按文本元素（兼容中文、表情、组合字符）安全切成两行：优先单行大字，放不下则 14.2px 两行，超出才省略。</summary>
    private static void BuildCaption(string text, double maxW, out List<FormattedText> lines, out bool twoLine)
    {
        lines = new List<FormattedText>(2);
        twoLine = false;
        const double singleMax = 18.4;
        const double singleMin = 15.6;
        const double twoSize = 14.2;
        maxW = Math.Clamp(maxW, 80, 208);
        var size = singleMax;
        while (size >= singleMin)
        {
            var ft = BeautyPaint.Text(text, size, White, FontWeight.SemiBold);
            if (ft.Width <= maxW)
            {
                lines.Add(ft);
                return;
            }

            size -= 0.4;
        }

        static string Head(string source, int maxElements, string suffix = "")
        {
            if (string.IsNullOrEmpty(source) || maxElements <= 0)
            {
                return suffix;
            }

            try
            {
                var starts = StringInfo.ParseCombiningCharacters(source);
                if (starts.Length <= maxElements)
                {
                    return source + suffix;
                }

                return source.Substring(0, starts[maxElements]) + suffix;
            }
            catch
            {
                return source.Length <= maxElements ? source + suffix : source.Substring(0, maxElements) + suffix;
            }
        }

        static int ElementCount(string source)
        {
            if (string.IsNullOrEmpty(source))
            {
                return 0;
            }

            try
            {
                return StringInfo.ParseCombiningCharacters(source).Length;
            }
            catch
            {
                return source.Length;
            }
        }

        var remain = text ?? "";
        for (var lineNo = 0; lineNo < 2 && remain.Length > 0; lineNo++)
        {
            if (BeautyPaint.Text(remain, twoSize, White, FontWeight.SemiBold).Width <= maxW)
            {
                lines.Add(BeautyPaint.Text(remain, twoSize, White, FontWeight.SemiBold));
                remain = "";
                break;
            }

            var total = ElementCount(remain);
            var fit = Math.Max(1, total - 1);
            while (fit > 1 && BeautyPaint.Text(Head(remain, fit), twoSize, White, FontWeight.SemiBold).Width > maxW)
            {
                fit--;
            }

            if (lineNo == 0 && fit < total)
            {
                var prefix = Head(remain, fit);
                lines.Add(BeautyPaint.Text(prefix, twoSize, White, FontWeight.SemiBold));
                remain = remain.Substring(prefix.Length);
            }
            else
            {
                var fitEllipsis = Math.Max(1, total);
                while (fitEllipsis > 1 && BeautyPaint.Text(Head(remain, fitEllipsis, "…"), twoSize, White, FontWeight.SemiBold).Width > maxW)
                {
                    fitEllipsis--;
                }

                lines.Add(BeautyPaint.Text(Head(remain, fitEllipsis, "…"), twoSize, White, FontWeight.SemiBold));
                remain = "";
            }
        }

        twoLine = lines.Count > 1;
    }

    private static void DrawCaption(DrawingContext ctx, List<FormattedText> lines, bool twoLine, double textX, double maxW, double dx)
    {
        if (lines.Count == 0)
        {
            return;
        }

        if (twoLine && lines.Count > 1)
        {
            // 两行紧凑排：14.2px 行高约 19.2，第二行结束在 36.2，距底部进度条上沿仍有约 2.7px 呼吸空间
            const double y1 = 1.4;
            const double y2 = 17.0;
            ctx.DrawText(lines[0], new Point(textX + Math.Max(0, (maxW - lines[0].Width) / 2.0) + dx, y1));
            ctx.DrawText(lines[1], new Point(textX + Math.Max(0, (maxW - lines[1].Width) / 2.0) + dx, y2));
            return;
        }

        var ft = lines[0];
        ctx.DrawText(ft, new Point(textX + Math.Max(0, (maxW - ft.Width) / 2.0) + dx, 21.2 - ft.Height / 2.0));
    }

    public override void Render(DrawingContext ctx)
    {
        base.Render(ctx);
        EnsurePaint();
        if (Items.Count == 0)
        {
            EnsureItems();
            if (Items.Count == 0)
            {
                return;
            }
        }

        EnsureTexts();
        var rect = new Rect(0, 1, ControlWidth, ControlHeight - 2);
        // 与主界面胶囊同款透明玻璃：不铺深色底，让桌面背景自然透出
        BeautyPaint.DrawGlassRect(ctx, rect, Radius, 0, 0.42, _topBand);
        ctx.DrawLine(TopGlintPen, new Point(Radius + 12, 2.5), new Point(ControlWidth - Radius - 12, 2.5));

        if (_anim < 1)
        {
            // 滑动切换期间裁切到胶囊圆角内，只对正在过渡的内容建立透明层
            using (ctx.PushClip(new RoundedRect(new Rect(1, 2, ControlWidth - 2, ControlHeight - 4), Radius - 1)))
            {
                DrawCarouselContent(ctx);
                DrawSheen(ctx);
            }
        }
        else
        {
            // 静止帧：不建立裁剪 / 透明蒙版层，整条渲染路径零分配
            DrawCarouselContent(ctx);
        }
    }

    private void DrawSheen(DrawingContext ctx)
    {
        var p = Math.Clamp(_anim, 0, 1);
        var e = EaseOutCubic(Math.Clamp(p / 0.9, 0, 1));
        const double band = 68.0;
        const double skew = 18.0;
        var x = -band - 24 + (ControlWidth + band * 2 + 48) * e;
        var geo = new StreamGeometry();
        using (var g = geo.Open())
        {
            g.BeginFigure(new Point(x + skew, 2), true);
            g.LineTo(new Point(x + band + skew, 2));
            g.LineTo(new Point(x + band - skew, ControlHeight - 2));
            g.LineTo(new Point(x - skew, ControlHeight - 2));
            g.EndFigure(true);
        }

        ctx.DrawGeometry(SheenBrush, null, geo);
    }

    private static double EaseOutCubic(double p)
    {
        p = Math.Clamp(p, 0, 1);
        var q = 1 - p;
        return 1 - q * q * q;
    }

    private void DrawCarouselContent(DrawingContext ctx)
    {
        // 分类胶囊（随当前条目的 Tag 变化，如 快讯 / 冷知识 / 学习 / 历史）
        var tag = _tags[_index];
        var badgeW = Math.Clamp(tag.Width + 22, 48, 74);
        var badgeRect = new Rect(11, 9.5, badgeW, 27);
        ctx.DrawRectangle(_pillFill, _pillBorder, badgeRect, 13.5, 13.5);
        var dotX = badgeRect.X + 10.2;
        var dotY = 23.0;
        if (Tune.Glow)
        {
            var tw = 0.5 + 0.5 * Math.Sin(_frameSec * 3.8);
            ctx.DrawEllipse(_dotGlow, null, new Point(dotX, dotY), 4.4 + 0.9 * tw, 4.4 + 0.9 * tw);
        }
        ctx.DrawEllipse(_accentBrush, null, new Point(dotX, dotY), 2.4, 2.4);
        ctx.DrawText(tag, new Point(badgeRect.X + 16.8, dotY - tag.Height / 2.0));

        // 页码（预缓存，渲染路径零分配）
        var page = _pages[_index];
        var pageX = ControlWidth - 12 - page.Width;
        ctx.DrawText(page, new Point(pageX, dotY - page.Height / 2.0 - 1.0));

        // 标题区域：切换时旧条目左滑淡出、新条目带回弹从右侧滑入；统一使用对全部条目都安全的最大宽度
        var textX = 11 + badgeW + 10;
        var maxW = Math.Max(80, Math.Min(_safeMaxW, pageX - 9 - textX));
        if (_anim < 1)
        {
            var p = Math.Clamp(_anim, 0, 1);
            if (p < 0.46 && _prev >= 0 && _prev < _textCache.Count)
            {
                var q = Math.Clamp(p / 0.46, 0, 1);
                using (ctx.PushOpacity(Math.Clamp(1 - q * q, 0.02, 1)))
                {
                    DrawCaption(ctx, _textCache[_prev], _twoLineCache[_prev], textX, maxW, -26 * EaseOutCubic(q));
                }
            }

            if (p > 0.30)
            {
                var q = Math.Clamp((p - 0.30) / 0.70, 0, 1);
                var ease = CubicBezier.OutSoft.Ease(q);
                using (ctx.PushOpacity(Math.Clamp(1 - (1 - q) * (1 - q), 0, 1)))
                {
                    DrawCaption(ctx, _textCache[_index], _twoLineCache[_index], textX, maxW, 28 * (1 - ease));
                }
            }
        }
        else
        {
            DrawCaption(ctx, _textCache[_index], _twoLineCache[_index], textX, maxW, 0);
        }

        // 底部流光进度胶囊：深色凹槽 + 亮白轨道 + 主题渐变粗进度 + 内嵌流光 + 彗星头
        var span = Math.Max(3, Tune.WidgetSeconds);
        var prog = Items.Count <= 1 ? 1.0 : Math.Clamp(_elapsed / span, 0, 1);
        const double trackL = 14;
        var trackR = ControlWidth - 14;
        const double ty = 41.6;
        ctx.DrawLine(_trackDarkPen, new Point(trackL, ty), new Point(trackR, ty));
        ctx.DrawLine(_trackPen, new Point(trackL, ty), new Point(trackR, ty));
        if (prog > 0.004)
        {
            var ex = trackL + (trackR - trackL) * prog;
            var effect = Math.Clamp(Tune.ProgressEffect, 0, 3);
            var sec = _frameSec;
            if (Tune.Glow && effect != 3)
            {
                ctx.DrawLine(_progressGlowPen, new Point(trackL, ty), new Point(ex, ty));
            }

            // 纯净光点：只保留干净进度条与端点光珠，不画 10px 柔光尾迹
            ctx.DrawLine(_progressPen, new Point(trackL, ty), new Point(ex, ty));
            // 上沿镜面细高光，让进度条像一颗立体的液态玻璃轨道
            if (ex - trackL > 3)
            {
                ctx.DrawLine(_progressGlintPen, new Point(trackL + 2.0, ty - 1.0), new Point(Math.Max(trackL + 2.0, ex - 1.6), ty - 1.0));
            }

            if (effect == 1)
            {
                // 雪花：贴近进度条上方飘落的小雪粒（两行标题时也留出文字下缘空隙）
                for (var k = 0; k < 6; k++)
                {
                    var fx = prog * (0.12 + k * 0.15);
                    var px = trackL + (trackR - trackL) * fx;
                    var py = ty - 0.9 - 0.7 * (0.5 + 0.5 * Math.Sin(sec * 3.0 + k * 1.7));
                    var rr = 1.0 + 0.6 * (0.5 + 0.5 * Math.Sin(sec * 2.6 + k * 1.3));
                    ctx.DrawEllipse(White, null, new Point(px, py), rr, rr);
                }
            }
            else if (effect == 2)
            {
                // 星芒：贴近进度条上沿闪烁的小四角星，不压两行标题的下缘
                var sy = ty - 2.2;
                for (var k = 0; k < 4; k++)
                {
                    var fx = prog * (0.22 + k * 0.22);
                    var px = trackL + (trackR - trackL) * fx;
                    var tw = 0.5 + 0.5 * Math.Sin(sec * 4.1 + k * 2.0);
                    var sr = 1.1 + 1.0 * tw;
                    ctx.DrawLine(SparkGlintPen, new Point(px - sr, sy), new Point(px + sr, sy));
                    ctx.DrawLine(SparkGlintPen, new Point(px, sy - sr), new Point(px, sy + sr));
                }
            }
            else if (effect == 0)
            {
                // 彗星：进度内部缓缓滑动的白色流光（仅进度足够长时出现，不抢标题风头）
                if (Tune.Glow && ex - trackL > 14)
                {
                    var sh = 0.16 + 0.68 * (0.5 + 0.5 * Math.Sin(sec * 2.2));
                    var sx = trackL + (ex - trackL) * sh;
                    var sr = 4.4 + 0.8 * Math.Sin(sec * 3.4);
                    ctx.DrawEllipse(_shimmerBrush, null, new Point(sx, ty), sr, sr * 0.78);
                }

                // 彗星头：大柔光 + 亮色珠 + 白热内核
                var hp = Tune.Glow ? 1.0 + 0.08 * Math.Sin(sec * 4.2) : 1.0;
                ctx.DrawEllipse(_dotGlow, null, new Point(ex, ty), 8.8 * hp, 8.8 * hp);
            }

            // 进度头珠子（四种特效通用）
            ctx.DrawEllipse(_accentLightBrush, null, new Point(ex, ty), effect == 3 ? 2.5 : 3.2, effect == 3 ? 2.5 : 3.2);
            ctx.DrawEllipse(White, null, new Point(ex, ty), effect == 3 ? 1.3 : 1.55, effect == 3 ? 1.3 : 1.55);
        }
    }
}
