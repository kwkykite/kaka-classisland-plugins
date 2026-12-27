using System.Globalization;
using Avalonia;
using Avalonia.Media;

namespace OrbitSchedule.Services;

/// <summary>
/// 三个组件共用的 ColorOS 17 画材：静态缓存所有画刷/画笔，逐帧绘制时零分配。
/// 主题色与玻璃浓度由 <see cref="ApplyLook"/> 动态重建（设置页改配色/浓度时调用），控件只读这些字段。
/// 1.4.1：外观恢复 1.3 经典亮色磨砂玻璃；彗星升级为「流线光带」（渐变变细拖尾 + 柔光 + 星芒 + 白热彗核）。
/// </summary>
public static class BeautyPaint
{
    /// <summary>当前主强调色（课表主色，默认 ColorOS 翠绿 #19C37D）。</summary>
    public static Color Accent { get; private set; } = Color.FromRgb(25, 195, 125);

    /// <summary>分区独立色：进度环 / 剩余胶囊 / 轮播小组件（空设置时由 BeautyConfig 回退为主色）。</summary>
    public static Color ProgressAccent { get; private set; } = Color.FromRgb(25, 195, 125);
    public static Color RemainAccent { get; private set; } = Color.FromRgb(25, 195, 125);
    public static Color WidgetAccent { get; private set; } = Color.FromRgb(25, 195, 125);

    /// <summary>设置页选择的字体系列；未指定或加载失败时回退系统默认。</summary>
    private static FontFamily _uiFont = FontFamily.Default;

    /// <summary>纯强调色画刷（胶囊图标等使用）。</summary>
    public static IBrush AccentBrush { get; private set; } = new SolidColorBrush(Color.FromRgb(25, 195, 125));

    /// <summary>每次 <see cref="ApplyLook"/> 递增，控件可用它判断是否需要重建文字缓存。</summary>
    public static int LookVersion { get; private set; }

    // ---------- 玻璃（随浓度重建） ----------
    public static readonly IBrush ShadowBrush = new SolidColorBrush(Color.FromArgb(74, 0, 0, 0));
    public static IBrush GlassFillBrush { get; private set; } = null!;
    public static IBrush GlassTintBrush { get; private set; } = null!;
    public static IBrush TopHighlightBrush { get; private set; } = null!;
    public static IPen BorderPen { get; private set; } = null!;
    public static IPen DividerPen { get; private set; } = null!;

    // ---------- 文字 ----------
    public static readonly IBrush WhiteBrush = new SolidColorBrush(Colors.White);
    public static readonly IBrush Text78Brush = new SolidColorBrush(Color.FromArgb(199, 255, 255, 255));
    public static readonly IBrush Text72Brush = new SolidColorBrush(Color.FromArgb(184, 255, 255, 255));
    public static readonly IBrush PillTextBrush = new SolidColorBrush(Color.FromRgb(11, 15, 14));
    public static IBrush MetaBrush { get; private set; } = null!;
    public static IBrush PillBgBrush { get; private set; } = null!;

    // ---------- 时间胶囊（随主题重建） ----------
    public const int GlowLevels = 33;
    public static IBrush[] CapsuleGlowBrushes { get; private set; } = null!;
    public static IBrush DotGlowBrush { get; private set; } = null!;
    public static IBrush DotFillBrush { get; private set; } = null!;

    // ---------- 彗星进度条（旧版独立条用） ----------
    public static readonly IBrush CometTrackBrush = new SolidColorBrush(Color.FromArgb(41, 255, 255, 255));
    public static IBrush CometTailBrush { get; private set; } = null!;
    public static readonly IBrush SweepBrush = Linear(0, 0, 1, 0,
        Stop(0, 255, 255, 255, 0.0),
        Stop(51, 255, 255, 255, 0.5),
        Stop(0, 255, 255, 255, 0.0));
    public static IBrush CometHaloBrush { get; private set; } = null!;
    public static readonly IBrush CometHeadBrush = new SolidColorBrush(Color.FromArgb(250, 255, 255, 255));

    // ---------- 流光 / 星点（随主题重建） ----------
    public const int FlowDotLevels = 31;
    public static IBrush[] FlowDotBrushes { get; private set; } = null!;

    /// <summary>兼容旧版彗星环（1.3 圆点拖尾）的 31 档画刷。</summary>
    public const int RingTailLevels = 31;
    public static IBrush[] RingTailBrushes { get; private set; } = null!;

    public const int SparkLevels = 16;
    public static IBrush[] SparkBrushes { get; private set; } = null!;

    /// <summary>四角星芒的十字画笔（白色、圆头）。</summary>
    public static readonly IPen SparkPen = new Pen(new SolidColorBrush(Color.FromArgb(228, 255, 255, 255)), 1.05)
    {
        LineCap = PenLineCap.Round
    };

    // ---------- 彗星流线光带（1.4.1 新彗星） ----------
    /// <summary>拖尾分档数：0 = 尾端（近乎透明、最细），末档 = 贴近彗核（最亮、最粗、偏白）。</summary>
    public const int CometRibbonLevels = 36;

    /// <summary>彗星核心拖尾画笔：圆头线段，越靠近彗核越粗越亮。</summary>
    public static IPen[] CometRibbonPens { get; private set; } = null!;

    /// <summary>彗星外层柔光画笔：主题色低透明度宽线，叠在核心拖尾下面形成光晕带。</summary>
    public static IPen[] CometGlowPens { get; private set; } = null!;

    // ---------- 彗星配色风格（1.5 个性化：0 主题渐变 / 1 彩虹光谱 / 2 极光 / 3 鎏金流光） ----------
    public const int CometStyleCount = 4;

    /// <summary>渐变进度弧的画笔档数（从弧起点到弧终点）。</summary>
    public const int ProgressArcLevels = 32;

    /// <summary>渐变进度弧画笔 [风格][档位]：均匀 2.4px 粗线，颜色由主题色渐变到亮色，无拖尾。</summary>
    public static IPen[][] ProgressArcPens { get; private set; } = null!;

    /// <summary>渐变进度弧的柔光底带画笔 [风格][档位]。</summary>
    public static IPen[][] ProgressArcGlowPens { get; private set; } = null!;

    /// <summary>[风格][分档] 彗星核心拖尾画笔。</summary>
    public static IPen[][] CometStyleRibbons { get; private set; } = null!;

    /// <summary>[风格][分档] 彗星外层柔光画笔。</summary>
    public static IPen[][] CometStyleGlows { get; private set; } = null!;

    // ---------- 独立进度环配色（1.3 与课表主色分开） ----------
    public static IPen[][] ProgressOnlyArcPens { get; private set; } = null!;
    public static IPen[][] ProgressOnlyArcGlowPens { get; private set; } = null!;
    public static IPen[][] ProgressOnlyRibbons { get; private set; } = null!;
    public static IPen[][] ProgressOnlyGlows { get; private set; } = null!;
    public static IBrush[] ProgressOnlyHalos { get; private set; } = null!;
    public static IBrush[] ProgressOnlyDotGlows { get; private set; } = null!;
    public static IBrush[] ProgressOnlyDotFills { get; private set; } = null!;

    public static IBrush[] CometStyleHalos { get; private set; } = null!;
    public static IBrush[] CometStyleDotGlows { get; private set; } = null!;
    public static IBrush[] CometStyleDotFills { get; private set; } = null!;

    // ---------- 胶囊活动图标（1.5 个性化，几何一次构建，每帧直接填充） ----------
    public static Geometry CapsuleStarIcon { get; } = BuildStarIcon(20.5, 20, 7.4, 2.1);
    public static Geometry CapsuleHeartIcon { get; } = BuildHeartIcon(20.5, 20);
    public static Geometry CapsuleBoltIcon { get; } = BuildBoltIcon();
    public static IPen IconPen { get; private set; } = null!;

    // ---------- 透明度分档（淡入淡出直接换画刷/换 FormattedText，不用 PushOpacity 离屏图层） ----------
    public const int AlphaLevels = 6;
    public static readonly IBrush[] WhiteAlphaBrushes = BuildAlphaBrushes(255, 255, 255, 255);
    public static IBrush[] MetaAlphaBrushes { get; private set; } = null!;
    public static IBrush[] PillAlphaBrushes { get; private set; } = null!;

    static BeautyPaint()
    {
        // 默认外观：翠绿主题 + 100% 玻璃浓度，分区色默认跟随主色
        ApplyLook(Color.FromRgb(25, 195, 125), 1.0);
        ApplyPartColors(Color.FromRgb(25, 195, 125), Color.FromRgb(25, 195, 125), Color.FromRgb(25, 195, 125));
    }

    /// <summary>按主题色 + 玻璃浓度（0.4 ~ 1.6）重建全部颜色相关画刷。</summary>
    public static void ApplyLook(Color accent, double glass)
    {
        Accent = accent;
        AccentBrush = new SolidColorBrush(accent);
        var k = Math.Clamp(glass, 0.4, 1.6);
        var light = Mix(accent, Colors.White, 0.62);
        var meta = Mix(accent, Colors.White, 0.80);

        // 背景与 ClassIsland 主界面保持一致：完全透明，不再叠加任何深色底或染色层；
        // 玻璃浓度 k 只用于调节外圈细描边与顶部镜面高光的强弱，避免把主界面越盖越黑。
        GlassFillBrush = Brushes.Transparent;
        GlassTintBrush = Brushes.Transparent;
        TopHighlightBrush = Linear(0, 0, 0, 1,
            Stop(Scale(20, k), 255, 255, 255, 0.0),
            Stop(0, 255, 255, 255, 0.82));
        BorderPen = new Pen(new SolidColorBrush(Color.FromArgb(Scale(24, k), 255, 255, 255)), 1);
        DividerPen = new Pen(new SolidColorBrush(Color.FromArgb(Scale(32, k), 255, 255, 255)), 1);

        // 文字
        MetaBrush = new SolidColorBrush(meta);
        MetaAlphaBrushes = BuildAlphaBrushes(meta.R, meta.G, meta.B, 255);
        PillBgBrush = new SolidColorBrush(Color.FromArgb(230, accent.R, accent.G, accent.B));
        PillAlphaBrushes = BuildAlphaBrushes(accent.R, accent.G, accent.B, 230);

        // 呼吸柔光 33 档（把 alpha 写进渐变停靠点，免去离屏图层）
        var glow = new IBrush[GlowLevels];
        for (var i = 0; i < GlowLevels; i++)
        {
            var a = i / (double)(GlowLevels - 1);
            glow[i] = new RadialGradientBrush
            {
                Center = new RelativePoint(0.5, 0.5, RelativeUnit.Relative),
                GradientOrigin = new RelativePoint(0.5, 0.5, RelativeUnit.Relative),
                GradientStops =
                {
                    new GradientStop(Color.FromArgb((byte)Math.Round(77 * a), accent.R, accent.G, accent.B), 0.0),
                    new GradientStop(Color.FromArgb(0, accent.R, accent.G, accent.B), 0.74),
                    new GradientStop(Color.FromArgb(0, accent.R, accent.G, accent.B), 1.0)
                }
            };
        }

        CapsuleGlowBrushes = glow;

        DotGlowBrush = new RadialGradientBrush
        {
            GradientStops =
            {
                new GradientStop(Color.FromArgb(150, accent.R, accent.G, accent.B), 0.0),
                new GradientStop(Color.FromArgb(0, accent.R, accent.G, accent.B), 1.0)
            }
        };

        DotFillBrush = new RadialGradientBrush
        {
            Center = new RelativePoint(0.5, 0.5, RelativeUnit.Relative),
            GradientOrigin = new RelativePoint(0.34, 0.30, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(light, 0.0),
                new GradientStop(Color.FromArgb(230, accent.R, accent.G, accent.B), 0.58),
                new GradientStop(Color.FromArgb(128, accent.R, accent.G, accent.B), 1.0)
            }
        };

        // 彗星（旧版独立条用）
        CometTailBrush = Linear(0, 0, 1, 0,
            Stop(0, accent.R, accent.G, accent.B, 0.0),
            Stop(140, accent.R, accent.G, accent.B, 0.55),
            Stop(242, 255, 255, 255, 1.0));
        CometHaloBrush = new RadialGradientBrush
        {
            GradientStops =
            {
                new GradientStop(Color.FromArgb(87, 255, 255, 255), 0.0),
                new GradientStop(Color.FromArgb(51, accent.R, accent.G, accent.B), 0.55),
                new GradientStop(Color.FromArgb(0, 255, 255, 255), 1.0)
            }
        };

        // 流光描边点：31 档
        var flow = new IBrush[FlowDotLevels];
        for (var i = 0; i < FlowDotLevels; i++)
        {
            var fade = 1.0 * i / (FlowDotLevels - 1);
            var alpha = (byte)Math.Clamp((0.04 + 0.8 * fade * fade) * 255.0, 0, 255);
            flow[i] = new SolidColorBrush(Color.FromArgb(alpha, accent.R, accent.G, accent.B));
        }

        FlowDotBrushes = flow;

        // 彗星环拖尾：31 档（主题色 → 白）
        var ring = new IBrush[RingTailLevels];
        for (var i = 0; i < RingTailLevels; i++)
        {
            var f = i / (double)(RingTailLevels - 1);
            var c = Mix(accent, Colors.White, Math.Pow(f, 2.2) * 0.88);
            var alpha = (byte)Math.Clamp((0.03 + 0.93 * Math.Pow(f, 1.35)) * 255.0, 0, 255);
            ring[i] = new SolidColorBrush(Color.FromArgb(alpha, c.R, c.G, c.B));
        }

        RingTailBrushes = ring;

        // 彗星流线光带画笔（1.5 个性化：4 套配色风格；尾端细而透明 → 彗核处粗、亮、略带白）
        var ribbons = new IPen[CometStyleCount][];
        var glowsArr = new IPen[CometStyleCount][];
        var halos = new IBrush[CometStyleCount];
        var dotGlows = new IBrush[CometStyleCount];
        var dotFills = new IBrush[CometStyleCount];
        for (var style = 0; style < CometStyleCount; style++)
        {
            var headTint = BuildCometStyle(style, accent, out ribbons[style], out glowsArr[style]);
            BuildCometHead(headTint, out halos[style], out dotGlows[style], out dotFills[style]);
        }

        CometStyleRibbons = ribbons;
        CometStyleGlows = glowsArr;
        CometStyleHalos = halos;
        CometStyleDotGlows = dotGlows;
        CometStyleDotFills = dotFills;

        // 1.5.2 渐变进度弧：走一点是一点，无拖尾，沿弧长做颜色渐变（起点略淡 → 终点亮白）
        var arcPens = new IPen[CometStyleCount][];
        var arcGlows = new IPen[CometStyleCount][];
        for (var style = 0; style < CometStyleCount; style++)
        {
            BuildProgressArc(style, accent, out arcPens[style], out arcGlows[style]);
        }

        ProgressArcPens = arcPens;
        ProgressArcGlowPens = arcGlows;

        CometRibbonPens = ribbons[0];
        CometGlowPens = glowsArr[0];
        CometHaloBrush = halos[0];
        DotGlowBrush = dotGlows[0];
        DotFillBrush = dotFills[0];
        IconPen = new Pen(AccentBrush, 1.9)
        {
            LineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round
        };

        // 星点：白色 16 档（不随主题变）
        if (SparkBrushes == null)
        {
            var sparks = new IBrush[SparkLevels];
            for (var i = 0; i < SparkLevels; i++)
            {
                var alpha = (byte)Math.Clamp((0.10 + 0.85 * i / (SparkLevels - 1)) * 255.0, 0, 255);
                sparks[i] = new SolidColorBrush(Color.FromArgb(alpha, 255, 255, 255));
            }

            SparkBrushes = sparks;
        }

        LookVersion++;
    }

    /// <summary>设置课表字体预设（缺失字体由 Avalonia 自动回退到系统字体）。</summary>
    public static void UseFontFamily(string? preset)
    {
        var name = (preset ?? "").Trim();
        var family = name switch
        {
            "圆体" => "Microsoft YaHei UI, HarmonyOS Sans SC, Noto Sans CJK SC, sans-serif",
            "楷体" => "KaiTi, STKaiti, Kaiti SC, serif",
            "宋体" => "SimSun, Songti SC, Noto Serif CJK SC, serif",
            "等线" => "DengXian, Microsoft YaHei UI, Noto Sans CJK SC",
            "西文" => "Segoe UI, SF Pro Text, Roboto, sans-serif",
            _ => ""
        };
        try
        {
            _uiFont = family.Length == 0 ? FontFamily.Default : new FontFamily(family);
        }
        catch
        {
            _uiFont = FontFamily.Default;
        }

        LookVersion++;
    }

    /// <summary>应用分区独立色（外圈进度环 / 剩余胶囊 / 轮播小组件）；不改动课表主色相关的画材。</summary>
    public static void ApplyPartColors(Color progress, Color remain, Color widget)
    {
        ProgressAccent = progress;
        RemainAccent = remain;
        WidgetAccent = widget;

        var arcs = new IPen[CometStyleCount][];
        var arcGlows = new IPen[CometStyleCount][];
        var ribbons = new IPen[CometStyleCount][];
        var glows = new IPen[CometStyleCount][];
        var halos = new IBrush[CometStyleCount];
        var dotGlows = new IBrush[CometStyleCount];
        var dotFills = new IBrush[CometStyleCount];
        for (var style = 0; style < CometStyleCount; style++)
        {
            BuildProgressArc(style, progress, out arcs[style], out arcGlows[style]);
            var head = BuildCometStyle(style, progress, out ribbons[style], out glows[style]);
            BuildCometHead(head, out halos[style], out dotGlows[style], out dotFills[style]);
        }

        ProgressOnlyArcPens = arcs;
        ProgressOnlyArcGlowPens = arcGlows;
        ProgressOnlyRibbons = ribbons;
        ProgressOnlyGlows = glows;
        ProgressOnlyHalos = halos;
        ProgressOnlyDotGlows = dotGlows;
        ProgressOnlyDotFills = dotFills;
        LookVersion++;
    }

    /// <summary>按指定基色生成的一套进度条/彗星配色（用于剩余时间绿→黄→红分段染色）。</summary>
    public sealed class RampPalette
    {
        public IPen[] ArcPens { get; init; } = null!;
        public IPen[] ArcGlowPens { get; init; } = null!;
        public IPen[] Ribbons { get; init; } = null!;
        public IPen[] RibbonGlows { get; init; } = null!;
        public IBrush Halo { get; init; } = null!;
        public IBrush DotGlow { get; init; } = null!;
        public IBrush DotFill { get; init; } = null!;
    }

    private static readonly Dictionary<uint, RampPalette> RampCache = new();

    public static RampPalette GetRamp(Color color)
    {
        var key = 0xFF000000u | ((uint)color.R << 16) | ((uint)color.G << 8) | color.B;
        RampPalette? palette;
        lock (RampCache)
        {
            if (RampCache.TryGetValue(key, out palette))
            {
                return palette;
            }
        }

        BuildCometStyle(0, color, out var ribbons, out var ribbonGlows);
        BuildProgressArc(0, color, out var arcPens, out var arcGlows);
        BuildCometHead(color, out var halo, out var dotGlow, out var dotFill);
        palette = new RampPalette
        {
            ArcPens = arcPens,
            ArcGlowPens = arcGlows,
            Ribbons = ribbons,
            RibbonGlows = ribbonGlows,
            Halo = halo,
            DotGlow = dotGlow,
            DotFill = dotFill
        };
        lock (RampCache)
        {
            if (RampCache.Count > 64)
            {
                RampCache.Clear();
            }

            RampCache[key] = palette;
        }

        return palette;
    }

    /// <summary>解析 #RRGGBB 形式的自定义强调色（失败返回 false）。</summary>
    public static bool TryParseHexColor(string? hex, out Color color)
    {
        color = default;
        if (string.IsNullOrWhiteSpace(hex))
        {
            return false;
        }

        var t = hex.Trim();
        if (t.Length == 0 || t[0] != '#')
        {
            t = "#" + t;
        }

        if (t.Length != 7)
        {
            return false;
        }

        try
        {
            var r = Convert.ToByte(t.Substring(1, 2), 16);
            var g = Convert.ToByte(t.Substring(3, 2), 16);
            var b = Convert.ToByte(t.Substring(5, 2), 16);
            color = Color.FromRgb(r, g, b);
            return true;
        }
        catch
        {
            return false;
        }
    }

    // ---------- 1.5 彗星配色风格 / 图标构造辅助 ----------
    private static Color BuildCometStyle(int style, Color accent, out IPen[] ribbon, out IPen[] glowPens)
    {
        ribbon = new IPen[CometRibbonLevels];
        glowPens = new IPen[CometRibbonLevels];
        var aurora = new (double T, Color C)[]
        {
            (0.0, Color.FromRgb(36, 220, 160)),
            (0.42, Color.FromRgb(40, 195, 230)),
            (0.74, Color.FromRgb(95, 135, 255)),
            (1.0, Color.FromRgb(170, 105, 255))
        };
        var gold = new (double T, Color C)[]
        {
            (0.0, Color.FromRgb(255, 140, 40)),
            (0.55, Color.FromRgb(255, 190, 70)),
            (1.0, Color.FromRgb(255, 224, 120))
        };

        for (var i = 0; i < CometRibbonLevels; i++)
        {
            var f = i / (double)(CometRibbonLevels - 1); // 0 = 尾端，1 = 贴近彗核
            Color c, gc;
            switch (style)
            {
                case 1:
                {
                    var h = Hsv(182 + 196 * f, 0.86, 1.0);
                    c = Mix(h, Colors.White, Math.Pow(f, 2.3) * 0.58);
                    gc = Mix(h, Colors.White, 0.18);
                    break;
                }
                case 2:
                {
                    var h = GradientColor(aurora, f);
                    c = Mix(h, Colors.White, Math.Pow(f, 2.4) * 0.52);
                    gc = Mix(h, Colors.White, 0.16);
                    break;
                }
                case 3:
                {
                    var h = GradientColor(gold, f);
                    c = Mix(h, Colors.White, Math.Pow(f, 2.3) * 0.76);
                    gc = Mix(h, Colors.White, 0.22);
                    break;
                }
                default:
                    c = Mix(accent, Colors.White, Math.Pow(f, 2.4) * 0.86);
                    gc = Mix(accent, Colors.White, f * 0.22);
                    break;
            }

            var alpha = (byte)Math.Clamp((0.16 + 0.84 * Math.Pow(f, 1.05)) * 255.0, 0, 255);
            var width = 1.5 + 2.7 * Math.Pow(f, 0.85);
            ribbon[i] = new Pen(new SolidColorBrush(Color.FromArgb(alpha, c.R, c.G, c.B)), width)
            {
                LineCap = PenLineCap.Round,
                LineJoin = PenLineJoin.Round
            };

            var gAlpha = (byte)Math.Clamp((0.06 + 0.32 * Math.Pow(f, 1.45)) * 255.0, 0, 255);
            var gWidth = 5.0 + 5.6 * f;
            glowPens[i] = new Pen(new SolidColorBrush(Color.FromArgb(gAlpha, gc.R, gc.G, gc.B)), gWidth)
            {
                LineCap = PenLineCap.Round,
                LineJoin = PenLineJoin.Round
            };
        }

        return style switch
        {
            1 => Hsv(22, 0.82, 1.0),
            2 => Color.FromRgb(160, 108, 255),
            3 => Color.FromRgb(255, 186, 60),
            _ => accent
        };
    }

    private static void BuildProgressArc(int style, Color accent, out IPen[] pens, out IPen[] glowPens)
    {
        pens = new IPen[ProgressArcLevels];
        glowPens = new IPen[ProgressArcLevels];
        var aurora = new (double T, Color C)[]
        {
            (0.0, Color.FromRgb(36, 220, 160)),
            (0.42, Color.FromRgb(40, 195, 230)),
            (0.74, Color.FromRgb(95, 135, 255)),
            (1.0, Color.FromRgb(170, 105, 255))
        };
        var gold = new (double T, Color C)[]
        {
            (0.0, Color.FromRgb(255, 140, 40)),
            (0.55, Color.FromRgb(255, 190, 70)),
            (1.0, Color.FromRgb(255, 224, 120))
        };

        for (var i = 0; i < ProgressArcLevels; i++)
        {
            var f = i / (double)(ProgressArcLevels - 1); // 0 = 弧起点，1 = 弧终点（当前进度处）
            Color c, gc;
            switch (style)
            {
                case 1:
                {
                    var h = Hsv(178 + 150 * f, 0.84, 1.0);
                    c = Mix(h, Colors.White, Math.Pow(f, 2.0) * 0.42);
                    gc = Mix(h, Colors.White, 0.10);
                    break;
                }
                case 2:
                {
                    var h = GradientColor(aurora, f);
                    c = Mix(h, Colors.White, Math.Pow(f, 2.0) * 0.38);
                    gc = Mix(h, Colors.White, 0.10);
                    break;
                }
                case 3:
                {
                    var h = GradientColor(gold, f);
                    c = Mix(h, Colors.White, Math.Pow(f, 2.0) * 0.55);
                    gc = Mix(h, Colors.White, 0.16);
                    break;
                }
                default:
                    c = Mix(accent, Colors.White, 0.16 + Math.Pow(f, 1.8) * 0.64);
                    gc = Mix(accent, Colors.White, 0.10 + f * 0.10);
                    break;
            }

            // 深色磨砂底上的流光进度环：4.0–4.8px 清晰明亮，起点高饱和、终点白热
            byte alpha = 255;
            pens[i] = new Pen(new SolidColorBrush(Color.FromArgb(alpha, c.R, c.G, c.B)), 3.6 + 0.7 * f)
            {
                LineCap = PenLineCap.Round,
                LineJoin = PenLineJoin.Round
            };

            var gAlpha = (byte)Math.Clamp((0.22 + 0.26 * f) * 255.0, 0, 255);
            glowPens[i] = new Pen(new SolidColorBrush(Color.FromArgb(gAlpha, gc.R, gc.G, gc.B)), 8.8 + 2.2 * f)
            {
                LineCap = PenLineCap.Round,
                LineJoin = PenLineJoin.Round
            };
        }
    }

    private static void BuildCometHead(Color tint, out IBrush halo, out IBrush dotGlow, out IBrush dotFill)
    {
        var light = Mix(tint, Colors.White, 0.62);
        halo = new RadialGradientBrush
        {
            GradientStops =
            {
                new GradientStop(Color.FromArgb(132, 255, 255, 255), 0.0),
                new GradientStop(Color.FromArgb(82, tint.R, tint.G, tint.B), 0.55),
                new GradientStop(Color.FromArgb(0, 255, 255, 255), 1.0)
            }
        };
        dotGlow = new RadialGradientBrush
        {
            GradientStops =
            {
                new GradientStop(Color.FromArgb(205, tint.R, tint.G, tint.B), 0.0),
                new GradientStop(Color.FromArgb(0, tint.R, tint.G, tint.B), 1.0)
            }
        };
        dotFill = new RadialGradientBrush
        {
            Center = new RelativePoint(0.5, 0.5, RelativeUnit.Relative),
            GradientOrigin = new RelativePoint(0.34, 0.30, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(light, 0.0),
                new GradientStop(Color.FromArgb(230, tint.R, tint.G, tint.B), 0.58),
                new GradientStop(Color.FromArgb(128, tint.R, tint.G, tint.B), 1.0)
            }
        };
    }

    private static Color GradientColor((double T, Color C)[] stops, double f)
    {
        if (f <= stops[0].T)
        {
            return stops[0].C;
        }

        for (var i = 1; i < stops.Length; i++)
        {
            if (f <= stops[i].T)
            {
                var t = (f - stops[i - 1].T) / Math.Max(1e-6, stops[i].T - stops[i - 1].T);
                return Mix(stops[i - 1].C, stops[i].C, t);
            }
        }

        return stops[^1].C;
    }

    private static Color Hsv(double h, double s, double v)
    {
        h = ((h % 360) + 360) % 360;
        var c = v * s;
        var x = c * (1 - Math.Abs((h / 60.0) % 2 - 1));
        var m = v - c;
        double r = 0, g = 0, b = 0;
        if (h < 60) { r = c; g = x; }
        else if (h < 120) { r = x; g = c; }
        else if (h < 180) { g = c; b = x; }
        else if (h < 240) { g = x; b = c; }
        else if (h < 300) { r = x; b = c; }
        else { r = c; b = x; }
        return Color.FromRgb((byte)Math.Round((r + m) * 255), (byte)Math.Round((g + m) * 255), (byte)Math.Round((b + m) * 255));
    }

    /// <summary>四角星芒图标（8 顶点交替长短半径）。</summary>
    private static Geometry BuildStarIcon(double cx, double cy, double rOuter, double rInner)
    {
        var geo = new StreamGeometry();
        using (var g = geo.Open())
        {
            for (var k = 0; k < 8; k++)
            {
                var a = -Math.PI / 2 + k * Math.PI / 4;
                var r = (k & 1) == 0 ? rOuter : rInner;
                var p = new Point(cx + Math.Cos(a) * r, cy + Math.Sin(a) * r);
                if (k == 0)
                {
                    g.BeginFigure(p, true);
                }
                else
                {
                    g.LineTo(p);
                }
            }

            g.EndFigure(true);
        }

        return geo;
    }

    /// <summary>爱心图标（两段曲线 + 两段贝塞尔，约 13×11）。</summary>
    private static Geometry BuildHeartIcon(double cx, double cy)
    {
        var geo = new StreamGeometry();
        using (var g = geo.Open())
        {
            g.BeginFigure(new Point(cx, cy + 5.6), true);
            g.CubicBezierTo(new Point(cx - 6.8, cy + 1.0), new Point(cx - 6.6, cy - 5.2), new Point(cx - 3.2, cy - 5.4));
            g.CubicBezierTo(new Point(cx - 1.6, cy - 5.5), new Point(cx - 0.4, cy - 4.6), new Point(cx, cy - 2.8));
            g.CubicBezierTo(new Point(cx + 0.4, cy - 4.6), new Point(cx + 1.6, cy - 5.5), new Point(cx + 3.2, cy - 5.4));
            g.CubicBezierTo(new Point(cx + 6.6, cy - 5.2), new Point(cx + 6.8, cy + 1.0), new Point(cx, cy + 5.6));
            g.EndFigure(true);
        }

        return geo;
    }

    /// <summary>闪电图标（折线多边形）。</summary>
    private static Geometry BuildBoltIcon()
    {
        var geo = new StreamGeometry();
        using (var g = geo.Open())
        {
            g.BeginFigure(new Point(22.6, 13.2), true);
            g.LineTo(new Point(16.4, 21.2));
            g.LineTo(new Point(20.0, 21.2));
            g.LineTo(new Point(18.4, 26.8));
            g.LineTo(new Point(24.8, 18.6));
            g.LineTo(new Point(21.0, 18.6));
            g.EndFigure(true);
        }

        return geo;
    }

    // ---------- 构造辅助 ----------
    private static byte Scale(int baseAlpha, double k) => (byte)Math.Clamp(Math.Round(baseAlpha * k), 0, 255);

    private static Color Mix(Color a, Color b, double t)
    {
        t = Math.Clamp(t, 0, 1);
        return Color.FromRgb(
            (byte)Math.Round(a.R + (b.R - a.R) * t),
            (byte)Math.Round(a.G + (b.G - a.G) * t),
            (byte)Math.Round(a.B + (b.B - a.B) * t));
    }

    private static GradientStop Stop(byte a, byte r, byte g, byte b, double offset) =>
        new(Color.FromArgb(a, r, g, b), offset);

    private static LinearGradientBrush Linear(double x1, double y1, double x2, double y2, params GradientStop[] stops)
    {
        var brush = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(x1, y1, RelativeUnit.Relative),
            EndPoint = new RelativePoint(x2, y2, RelativeUnit.Relative)
        };
        foreach (var s in stops)
        {
            brush.GradientStops.Add(s);
        }

        return brush;
    }

    private static IBrush[] BuildAlphaBrushes(byte r, byte g, byte b, byte maxAlpha)
    {
        var arr = new IBrush[AlphaLevels];
        for (var i = 0; i < AlphaLevels; i++)
        {
            var a = (byte)Math.Round(maxAlpha * i / (double)(AlphaLevels - 1));
            arr[i] = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        }

        return arr;
    }

    public static FormattedText[] TextLevels(string text, double size, IBrush[] brushes, FontWeight weight = FontWeight.SemiBold)
    {
        var arr = new FormattedText[brushes.Length];
        for (var i = 0; i < brushes.Length; i++)
        {
            arr[i] = Text(text, size, brushes[i], weight);
        }

        return arr;
    }

    public static int AlphaIndex(double alpha)
        => Math.Clamp((int)Math.Round(Math.Clamp(alpha, 0, 1) * (AlphaLevels - 1)), 0, AlphaLevels - 1);

    public static FormattedText Text(string text, double size, IBrush brush, FontWeight weight = FontWeight.SemiBold)
    {
        return new FormattedText(
            text ?? string.Empty,
            CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,
            new Typeface(_uiFont, FontStyle.Normal, weight),
            size,
            brush);
    }

    /// <summary>画透明玻璃圆角轮廓：不铺任何底色，只保留 1px 细描边与顶部水滴高光，透出主界面本身。</summary>
    /// <param name="topBand">已构建好的顶部高光形状（不用裁剪层，省掉每帧蒙版开销）；为空时退回裁剪方式。</param>
    public static void DrawGlassRect(DrawingContext ctx, Rect rect, double radius, double shadowDrop = 4, double highlightFraction = 0.42, Geometry? topBand = null)
    {
        if (shadowDrop > 0)
        {
            var sr = new Rect(rect.X - 1, rect.Y + shadowDrop, rect.Width + 2, rect.Height);
            ctx.DrawRectangle(ShadowBrush, null, sr, radius + 1, radius + 1);
        }

        // 不再画半透明深色填充（与主界面同透明），只保留轮廓高光。
        ctx.DrawRectangle(null, BorderPen, rect, radius, radius);

        if (topBand != null)
        {
            ctx.DrawGeometry(TopHighlightBrush, null, topBand);
        }
        else if (highlightFraction > 0)
        {
            using (ctx.PushClip(new RoundedRect(rect, radius)))
            {
                var hr = new Rect(rect.X + Math.Min(10, radius * 0.6), rect.Y, Math.Max(0, rect.Width - 2 * Math.Min(10, radius * 0.6)), rect.Height * highlightFraction);
                ctx.DrawRectangle(TopHighlightBrush, null, hr, radius, radius);
            }
        }
    }

    /// <summary>
    /// 构造“圆角矩形顶部高光带”形状（上圆角 + 平底），一次性构建、每帧直接填充，
    /// 避免 PushClip(RoundedRect) 在 Skia 里建立抗锯齿蒙版层。
    /// </summary>
    public static Geometry BuildTopBand(Rect r, double radius, double fraction)
    {
        var bandH = Math.Max(r.Height * fraction, radius);
        bandH = Math.Min(bandH, r.Height);
        var geo = new StreamGeometry();
        using (var g = geo.Open())
        {
            g.BeginFigure(new Point(r.X + radius, r.Y), true);
            g.LineTo(new Point(r.Right - radius, r.Y));
            g.ArcTo(new Point(r.Right, r.Y + radius), new Size(radius, radius), 0, false, SweepDirection.Clockwise);
            g.LineTo(new Point(r.Right, r.Y + bandH));
            g.LineTo(new Point(r.X, r.Y + bandH));
            g.LineTo(new Point(r.X, r.Y + radius));
            g.ArcTo(new Point(r.X + radius, r.Y), new Size(radius, radius), 0, false, SweepDirection.Clockwise);
            g.EndFigure(true);
        }

        return geo;
    }

    /// <summary>圆角矩形周长。</summary>
    public static double RoundedRectPerimeter(double w, double h, double r)
    {
        var lw = Math.Max(0, w - 2 * r);
        var lh = Math.Max(0, h - 2 * r);
        return 2 * lw + 2 * lh + 2 * Math.PI * r;
    }

    /// <summary>沿圆角矩形边框顺时针走 s 像素后的坐标（s 自动绕圈）。</summary>
    public static Point PointOnRoundedRect(Rect rect, double r, double s)
    {
        var w = rect.Width;
        var h = rect.Height;
        var lw = Math.Max(0, w - 2 * r);
        var lh = Math.Max(0, h - 2 * r);
        var arc = Math.PI * r / 2.0;
        var p = RoundedRectPerimeter(w, h, r);
        if (p <= 0)
        {
            return rect.TopLeft;
        }

        s = ((s % p) + p) % p;

        // 顶边
        if (s <= lw)
        {
            return new Point(rect.X + r + s, rect.Y);
        }

        s -= lw;
        // 右上角
        if (s <= arc)
        {
            var a = -Math.PI / 2 + (arc <= 0 ? 0 : s / arc) * (Math.PI / 2);
            return new Point(rect.Right - r + r * Math.Cos(a), rect.Y + r + r * Math.Sin(a));
        }

        s -= arc;
        // 右边
        if (s <= lh)
        {
            return new Point(rect.Right, rect.Y + r + s);
        }

        s -= lh;
        // 右下角
        if (s <= arc)
        {
            var a = 0 + (arc <= 0 ? 0 : s / arc) * (Math.PI / 2);
            return new Point(rect.Right - r + r * Math.Cos(a), rect.Bottom - r + r * Math.Sin(a));
        }

        s -= arc;
        // 底边
        if (s <= lw)
        {
            return new Point(rect.Right - r - s, rect.Bottom);
        }

        s -= lw;
        // 左下角
        if (s <= arc)
        {
            var a = Math.PI / 2 + (arc <= 0 ? 0 : s / arc) * (Math.PI / 2);
            return new Point(rect.X + r + r * Math.Cos(a), rect.Bottom - r + r * Math.Sin(a));
        }

        s -= arc;
        // 左边
        if (s <= lh)
        {
            return new Point(rect.X, rect.Bottom - r - s);
        }

        s -= lh;
        // 左上角
        var la = Math.PI + (arc <= 0 ? 0 : Math.Min(1, s / arc)) * (Math.PI / 2);
        return new Point(rect.X + r + r * Math.Cos(la), rect.Y + r + r * Math.Sin(la));
    }
}
