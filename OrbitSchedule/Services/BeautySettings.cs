using System.Globalization;
using System.Text.Json;
using Avalonia.Media;

namespace OrbitSchedule.Services;

/// <summary>配色主题预设：只换主强调色（未单独指定分区颜色时，课表 / 进度 / 轮播一起跟随）。</summary>
public sealed class BeautyTheme
{
    public string Id { get; }
    public string Name { get; }
    public Color Accent { get; }

    public BeautyTheme(string id, string name, Color accent)
    {
        Id = id;
        Name = name;
        Accent = accent;
    }

    public static readonly BeautyTheme[] All =
    {
        new("green", "翠绿 · 默认", Color.FromRgb(25, 195, 125)),
        new("blue", "晴空蓝", Color.FromRgb(46, 158, 255)),
        new("violet", "极光紫", Color.FromRgb(150, 118, 255)),
        new("pink", "霞光粉", Color.FromRgb(255, 111, 164)),
        new("amber", "琥珀金", Color.FromRgb(255, 176, 52)),
        new("silver", "月白", Color.FromRgb(186, 214, 240)),
        new("teal", "青瓷", Color.FromRgb(44, 197, 184)),
        new("coral", "珊瑚红", Color.FromRgb(255, 107, 107)),
        new("sunset", "落日橙", Color.FromRgb(255, 138, 61)),
        new("lemon", "柠檬黄", Color.FromRgb(255, 210, 63)),
        new("indigo", "星夜靛", Color.FromRgb(98, 116, 255)),
        new("matcha", "抹茶", Color.FromRgb(124, 186, 92)),
        new("seasalt", "海盐", Color.FromRgb(72, 196, 214)),
        new("peach", "蜜桃", Color.FromRgb(255, 140, 120)),
        new("champagne", "香槟金", Color.FromRgb(214, 178, 110))
    };

    public static BeautyTheme Resolve(string? id)
    {
        foreach (var t in All)
        {
            if (string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase))
            {
                return t;
            }
        }

        return All[0];
    }
}

/// <summary>调色盘色卡：莫兰迪色系 + 明快光谱色。设置页以色块呈现，点一下即可给指定部位上色。</summary>
public sealed class PaletteSwatch
{
    public string Name { get; }
    public string Hex { get; }
    public bool Morandi { get; }

    public PaletteSwatch(string name, string hex, bool morandi)
    {
        Name = name;
        Hex = hex;
        Morandi = morandi;
    }

    public static readonly PaletteSwatch[] All =
    {
        // 莫兰迪色系（低饱和、带灰调的高级灰色彩）
        new("莫兰迪·雾蓝", "#8FA9BA", true),
        new("莫兰迪·豆绿", "#9DB1A5", true),
        new("莫兰迪·烟粉", "#C59EA1", true),
        new("莫兰迪·奶咖", "#B8A28E", true),
        new("莫兰迪·灰紫", "#A79BB5", true),
        new("莫兰迪·陶土", "#C28B7D", true),
        new("莫兰迪·燕麦", "#CDBE9F", true),
        new("莫兰迪·鼠尾草", "#A8B7A0", true),
        new("莫兰迪·藕荷", "#B9A7B0", true),
        new("莫兰迪·青灰", "#8FA7A5", true),
        new("莫兰迪·橄榄", "#9EA88A", true),
        new("莫兰迪·米灰", "#C9C3B7", true),
        // 明快光谱色
        new("晴空蓝", "#2E9EFF", false),
        new("星夜靛", "#6274FF", false),
        new("极光紫", "#9676FF", false),
        new("霞光粉", "#FF6FA4", false),
        new("珊瑚红", "#FF6B6B", false),
        new("落日橙", "#FF8A3D", false),
        new("琥珀金", "#FFB034", false),
        new("柠檬黄", "#FFD23F", false),
        new("翠绿", "#19C37D", false),
        new("薄荷青", "#2CC5B8", false),
        new("海盐蓝", "#48C4D6", false),
        new("月白", "#BAD6F0", false),
        new("香槟金", "#D6B26E", false),
        new("荔枝白", "#F4ECE4", false)
    };
}

/// <summary>可持久化的用户设置（写入插件目录下的 settings.json，设置页修改后即时生效并自动保存）。</summary>
public sealed class BeautySettings
{
    // ---------- 全局与主题 ----------
    public string Theme { get; set; } = "blue";

    /// <summary>动画帧率上限：0 自动（跟随屏幕刷新，最高 120fps，推荐）/ 1 60fps / 2 30fps / 3 15fps。</summary>
    public int Motion { get; set; } = 0;

    /// <summary>课表外观样式：0 经典玻璃胶囊 / 1 极简纯文字 / 2 分段卡片 / 3 霓虹流光。</summary>
    public int ScheduleStyle { get; set; } = 0;

    /// <summary>玻璃浓度百分比：40 = 更通透，100 = 默认，160 = 更厚重。</summary>
    public int Glass { get; set; } = 100;

    /// <summary>呼吸柔光。</summary>
    public bool Glow { get; set; } = true;

    /// <summary>外圈彗星拖尾动画。</summary>
    public bool Comet { get; set; } = true;

    /// <summary>换课时向左滑动过渡。</summary>
    public bool Trans { get; set; } = true;

    /// <summary>换课瞬间的镜面流光扫过玻璃胶囊。</summary>
    public bool Sheen { get; set; } = true;

    /// <summary>放学后显示的寄语（最多 12 字）。</summary>
    public string AfterSchoolText { get; set; } = "辛苦了";

    /// <summary>自定义主强调色（#RRGGBB，空 = 使用所选主题）。</summary>
    public string CustomAccent { get; set; } = "";

    // ---------- 分区独立配色（空 = 跟随主强调色） ----------
    /// <summary>课表主色：主胶囊 / 徽章 / 当前课程状态色。</summary>
    public string ScheduleColor { get; set; } = "";

    /// <summary>外圈进度环颜色。</summary>
    public string ProgressColor { get; set; } = "";

    /// <summary>「剩N节」胶囊与其底部进度条颜色。</summary>
    public string RemainColor { get; set; } = "";

    /// <summary>快讯 / 冷知识轮播小组件颜色（徽章、进度条）。</summary>
    public string WidgetColor { get; set; } = "";

    /// <summary>彗星配色风格：0 主题渐变 / 1 彩虹光谱 / 2 极光 / 3 鎏金流光。</summary>
    public int CometStyle { get; set; } = 0;

    // ---------- 进度条个性化 ----------
    /// <summary>进度条特效：0 彗星流光 / 1 雪花飘落 / 2 星芒闪烁 / 3 纯净光点。</summary>
    public int ProgressEffect { get; set; } = 0;

    public string EndCapText { get; set; } = "距下课";

    public string StartCapText { get; set; } = "距上课";

    /// <summary>课间 / 午休 / 晚饭等状态自动配语义色。</summary>
    public bool ScheduleTone { get; set; } = true;

    /// <summary>进度条 / 课表按剩余时间变色开关（充足跟随进度环配色、将尽黄、告急红）。</summary>
    public bool RampEnabled { get; set; } = true;

    public int WarnMinutes { get; set; } = 15;

    public int DangerMinutes { get; set; } = 5;

    /// <summary>「充足」档覆盖色；留空时跟随进度环独立配色 / 主题色，避免整体主题或自定义进度环颜色被默认绿色盖掉。</summary>
    public string RampCalmColor { get; set; } = "";

    public string RampWarnColor { get; set; } = "#FFC247";

    public string RampDangerColor { get; set; } = "#FF5A5F";

    /// <summary>整条课表（当前课程 / 徽章 / 高亮）是否随剩余时间同步变黄、变红。</summary>
    public bool CourseTint { get; set; } = true;

    /// <summary>进度条方向：0 顺计（已进行）/ 1 倒计（还剩）。</summary>
    public int ProgressMode { get; set; } = 0;

    /// <summary>趣味小组件轮播间隔（秒）。</summary>
    public int WidgetSeconds { get; set; } = 6;

    // ---------- 课表字体与显示内容 ----------
    /// <summary>字体预设：默认 / 圆体 / 楷体 / 宋体 / 等线 / 西文。缺失字体自动回退。</summary>
    public string FontFamily { get; set; } = "默认";

    public int PastCount { get; set; } = 2;

    public int FutureCount { get; set; } = 3;

    /// <summary>已上课程是否显示「已上」小字。</summary>
    public bool ShowPastLabel { get; set; } = true;

    /// <summary>未上课程是否显示上课时间点。</summary>
    public bool ShowFutureTime { get; set; } = false;

    /// <summary>正在进行：是否显示倒计时。</summary>
    public bool ShowCountdown { get; set; } = true;

    /// <summary>正在进行：是否显示底部元信息（第几节 · 时间 · 距下课）。</summary>
    public bool ShowCurrentMeta { get; set; } = true;

    /// <summary>正在进行：是否显示科目首字圆徽章。</summary>
    public bool ShowBadge { get; set; } = true;

    /// <summary>课间是否在 480×46 胶囊内横向展开今日未上课程（不弹浮层、不遮挡课件）。</summary>
    public bool BreakExpand { get; set; } = true;

    /// <summary>放学后 / 无课日的明日课表预告：0 关闭 / 1 放学后与今日无课时 / 2 仅今日无课时。</summary>
    public int TomorrowMode { get; set; } = 1;

    /// <summary>临时调课 / 换课节显示金色「调课」标记。</summary>
    public bool HighlightChanged { get; set; } = true;

    /// <summary>已上课程是否淡化显示（关闭后已上课程仍保持清晰亮度）。</summary>
    public bool FadePast { get; set; } = true;

    /// <summary>今日无课日的副标题寄语；留空自动使用默认文案。</summary>
    public string NoClassText { get; set; } = "";

    // 各部位独立字号（像素）
    public double PastNameSize { get; set; } = 23.0;

    public double PastLabelSize { get; set; } = 10.8;

    public double CurrentTitleSize { get; set; } = 22.2;

    public double CurrentValueSize { get; set; } = 19.2;

    public double CurrentBadgeSize { get; set; } = 15.5;

    public double CurrentMetaSize { get; set; } = 11.8;

    public double FutureNameSize { get; set; } = 23.0;

    public double FutureTimeSize { get; set; } = 10.8;

    public double RemainTextSize { get; set; } = 15.0;

    // ---------- 后部「剩余 N 节」样式 ----------
    /// <summary>0 剩N节 / 1 还有N节 / 2 余N节 / 3 仅 N 节 / 4 自定义模板。</summary>
    public int RemainStyle { get; set; } = 0;

    /// <summary>自定义剩余样式模板，{n} 会被替换为剩余节数，最多 10 字。</summary>
    public string RemainTemplate { get; set; } = "剩{n}节";

    public string ResolveRemainText(int remaining)
    {
        if (remaining <= 0)
        {
            return "已放学";
        }

        return RemainStyle switch
        {
            1 => $"还有{remaining}节",
            2 => $"余{remaining}节",
            3 => $"仅 {remaining} 节",
            4 => NormalizeTemplate(RemainTemplate).Replace("{n}", remaining.ToString(CultureInfo.InvariantCulture)),
            _ => remaining == 1 ? "最后1节" : $"剩{remaining}节"
        };
    }

    public void Normalize()
    {
        Theme = BeautyTheme.Resolve(Theme).Id;
        Motion = Math.Clamp(Motion, 0, 3);
        ScheduleStyle = Math.Clamp(ScheduleStyle, 0, 3);
        Glass = Math.Clamp(Glass, 40, 160);
        AfterSchoolText = NormalizeText(AfterSchoolText, "辛苦了", 12);
        NoClassText = NormalizeOptionalText(NoClassText, 14);
        CustomAccent = NormalizeOptionalHex(CustomAccent);
        ScheduleColor = NormalizeOptionalHex(ScheduleColor);
        ProgressColor = NormalizeOptionalHex(ProgressColor);
        RemainColor = NormalizeOptionalHex(RemainColor);
        WidgetColor = NormalizeOptionalHex(WidgetColor);
        CometStyle = Math.Clamp(CometStyle, 0, 3);
        ProgressEffect = Math.Clamp(ProgressEffect, 0, 3);
        EndCapText = NormalizeText(EndCapText, "距下课", 5);
        StartCapText = NormalizeText(StartCapText, "距上课", 5);
        WarnMinutes = Math.Clamp(WarnMinutes, 1, 120);
        DangerMinutes = Math.Clamp(DangerMinutes, 1, WarnMinutes);
        RampCalmColor = NormalizeOptionalHex(RampCalmColor);
        RampWarnColor = NormalizeHex(RampWarnColor, "#FFC247");
        RampDangerColor = NormalizeHex(RampDangerColor, "#FF5A5F");
        ProgressMode = Math.Clamp(ProgressMode, 0, 1);
        WidgetSeconds = Math.Clamp(WidgetSeconds, 3, 20);
        FontFamily = NormalizeFont(FontFamily);
        PastCount = Math.Clamp(PastCount, 0, 3);
        FutureCount = Math.Clamp(FutureCount, 0, 4);
        PastNameSize = ClampSize(PastNameSize, 14, 30, 23.0);
        PastLabelSize = ClampSize(PastLabelSize, 7, 14, 10.8);
        CurrentTitleSize = ClampSize(CurrentTitleSize, 13, 30, 22.2);
        CurrentValueSize = ClampSize(CurrentValueSize, 11, 28, 19.2);
        CurrentBadgeSize = ClampSize(CurrentBadgeSize, 9, 22, 15.5);
        CurrentMetaSize = ClampSize(CurrentMetaSize, 7, 16, 11.8);
        FutureNameSize = ClampSize(FutureNameSize, 14, 30, 23.0);
        FutureTimeSize = ClampSize(FutureTimeSize, 7, 14, 10.8);
        RemainTextSize = ClampSize(RemainTextSize, 9, 22, 15.0);
        RemainStyle = Math.Clamp(RemainStyle, 0, 4);
        RemainTemplate = NormalizeTemplate(RemainTemplate);
        TomorrowMode = Math.Clamp(TomorrowMode, 0, 2);
    }

    private static string NormalizeTemplate(string? text)
    {
        var t = (text ?? "").Replace("\r", "").Replace("\n", "").Trim();
        var idx = t.IndexOf("{n}", StringComparison.Ordinal);
        if (t.Length == 0 || idx < 0)
        {
            return "剩{n}节";
        }

        // 最多 10 字：先保留 {n} 占位符，再围绕它裁前后文案，避免旧逻辑从中间截断把 {n} 截坏
        const int maxLen = 10;
        const string placeholder = "{n}";
        var budget = Math.Max(0, maxLen - placeholder.Length);
        var pre = t.Substring(0, idx);
        var post = t.Substring(idx + placeholder.Length);
        if (post.Length > budget)
        {
            post = TakeHead(post, budget);
        }

        var preBudget = budget - post.Length;
        if (pre.Length > preBudget)
        {
            pre = TakeTail(pre, preBudget);
        }

        var result = pre + placeholder + post;
        return result.Contains(placeholder, StringComparison.Ordinal) ? result : "剩{n}节";
    }

    private static string TakeHead(string text, int maxTextElements)
    {
        if (maxTextElements <= 0)
        {
            return "";
        }

        try
        {
            var starts = StringInfo.ParseCombiningCharacters(text);
            if (starts.Length <= maxTextElements)
            {
                return text;
            }

            return text.Substring(0, starts[maxTextElements]);
        }
        catch
        {
            return text.Length <= maxTextElements ? text : text.Substring(0, maxTextElements);
        }
    }

    private static string TakeTail(string text, int maxTextElements)
    {
        if (maxTextElements <= 0)
        {
            return "";
        }

        try
        {
            var starts = StringInfo.ParseCombiningCharacters(text);
            return starts.Length <= maxTextElements ? text : text.Substring(starts[starts.Length - maxTextElements]);
        }
        catch
        {
            return text.Length <= maxTextElements ? text : text.Substring(text.Length - maxTextElements);
        }
    }

    private static double ClampSize(double value, double min, double max, double fallback) =>
        double.IsFinite(value) ? Math.Round(Math.Clamp(value, min, max), 1) : fallback;

    private static string NormalizeFont(string? font)
    {
        var f = (font ?? "").Trim();
        return f.Length == 0 ? "默认" : f;
    }

    private static string NormalizeOptionalHex(string? hex)
    {
        if (string.IsNullOrWhiteSpace(hex))
        {
            return "";
        }

        return BeautyPaint.TryParseHexColor(hex, out _) ? hex!.Trim().ToUpperInvariant() : "";
    }

    private static string NormalizeHex(string? hex, string fallback) =>
        BeautyPaint.TryParseHexColor(hex, out _) ? (hex ?? "").Trim().ToUpperInvariant() : fallback;

    private static string NormalizeOptionalText(string? text, int maxLen)
    {
        var t = (text ?? "").Replace("\r", "").Replace("\n", "").Trim();
        return TakeHead(t, maxLen);
    }

    private static string NormalizeText(string? text, string fallback, int maxLen)
    {
        var t = (text ?? "").Replace("\r", "").Replace("\n", "").Trim();
        if (t.Length == 0)
        {
            return fallback;
        }

        return TakeHead(t, maxLen);
    }
}

/// <summary>
/// 设置中枢：加载 / 保存 settings.json，并把外观参数应用到画材（<see cref="BeautyPaint"/>）。
/// 全部在 UI 线程使用；读写失败自动退回默认值，绝不向宿主抛异常。
/// </summary>
public static class BeautyConfig
{
    private static readonly object Gate = new();
    private static BeautySettings _current = new();
    private static bool _loaded;

    public static event Action? Changed;

    public static BeautySettings Current => _current;

    /// <summary>动画帧率上限：自动 120（由显示器 vsync 决定实际帧率）/ 60 / 30 / 15。</summary>
    public static int FrameCap => _current.Motion switch
    {
        1 => 60,
        2 => 30,
        3 => 15,
        _ => 120
    };

    private static string SettingsPath()
    {
        try
        {
            var dir = Path.GetDirectoryName(typeof(BeautyConfig).Assembly.Location);
            if (!string.IsNullOrEmpty(dir))
            {
                return Path.Combine(dir, "settings.json");
            }
        }
        catch
        {
            // 忽略
        }

        return Path.Combine(AppContext.BaseDirectory, "settings.json");
    }

    public static void Load()
    {
        lock (Gate)
        {
            if (_loaded)
            {
                return;
            }

            _loaded = true;
        }

        try
        {
            var path = SettingsPath();
            if (File.Exists(path))
            {
                var opts = new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true,
                    ReadCommentHandling = JsonCommentHandling.Skip,
                    AllowTrailingCommas = true
                };
                var loaded = JsonSerializer.Deserialize<BeautySettings>(File.ReadAllText(path), opts);
                if (loaded != null)
                {
                    // 旧版把「充足」档硬编码为默认绿色，会盖掉整体主题 / 进度环独立配色；
                    // 读到旧默认值时迁移为留空（跟随进度环配色），不影响用户自定义的其他颜色。
                    if (string.Equals(loaded.RampCalmColor, "#2ED47A", StringComparison.OrdinalIgnoreCase))
                    {
                        loaded.RampCalmColor = "";
                    }

                    loaded.Normalize();
                    _current = loaded;
                }
            }
        }
        catch
        {
            _current = new BeautySettings();
        }

        ApplyLook();
    }

    public static void NotifyChanged()
    {
        _current.Normalize();
        ApplyLook();
        Save();
        try
        {
            Changed?.Invoke();
        }
        catch
        {
            // 单个控件刷新失败不影响设置保存
        }
    }

    public static void Reset()
    {
        _current = new BeautySettings();
        NotifyChanged();
    }

    /// <summary>主强调色：自定义主色 > 主题预设。</summary>
    public static Color ResolveMainAccent()
    {
        var s = _current;
        return BeautyPaint.TryParseHexColor(s.CustomAccent, out var custom) ? custom : BeautyTheme.Resolve(s.Theme).Accent;
    }

    public static Color ResolveScheduleColor() => ResolvePartColor(_current.ScheduleColor);

    public static Color ResolveProgressColor() => ResolvePartColor(_current.ProgressColor);

    public static Color ResolveRemainColor() => ResolvePartColor(_current.RemainColor);

    public static Color ResolveWidgetColor() => ResolvePartColor(_current.WidgetColor);

    private static Color ResolvePartColor(string hex) =>
        BeautyPaint.TryParseHexColor(hex, out var c) ? c : ResolveMainAccent();

    private static void ApplyLook()
    {
        var s = _current;
        BeautyPaint.ApplyLook(ResolveScheduleColor(), s.Glass / 100.0);
        BeautyPaint.ApplyPartColors(ResolveProgressColor(), ResolveRemainColor(), ResolveWidgetColor());
        BeautyPaint.UseFontFamily(s.FontFamily);
    }

    private static void Save()
    {
        try
        {
            var path = SettingsPath();
            var json = JsonSerializer.Serialize(_current, new JsonSerializerOptions { WriteIndented = true });
            var tmp = path + ".tmp";
            File.WriteAllText(tmp, json);
            File.Move(tmp, path, overwrite: true);
        }
        catch
        {
            // 保存失败不影响本次生效
        }
    }
}