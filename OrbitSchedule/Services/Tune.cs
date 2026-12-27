namespace OrbitSchedule.Services;

/// <summary>运行参数桥：统一从插件设置页（<see cref="BeautyConfig"/>）读取。</summary>
public static class Tune
{
    static Tune()
    {
        BeautyConfig.Load();
    }

    public static int CometStyle => BeautyConfig.Current.CometStyle;

    public static int ProgressEffect => BeautyConfig.Current.ProgressEffect;

    public static string EndCapText => BeautyConfig.Current.EndCapText;

    public static string StartCapText => BeautyConfig.Current.StartCapText;

    public static bool ScheduleTone => BeautyConfig.Current.ScheduleTone;

    public static string AfterSchoolText => BeautyConfig.Current.AfterSchoolText;

    public static string NoClassText => BeautyConfig.Current.NoClassText;

    public static bool Trans => BeautyConfig.Current.Trans;

    public static bool Sheen => BeautyConfig.Current.Sheen;

    public static bool Comet => BeautyConfig.Current.Comet;

    public static bool Glow => BeautyConfig.Current.Glow;

    public static bool RampEnabled => BeautyConfig.Current.RampEnabled;

    public static bool CourseTint => BeautyConfig.Current.CourseTint;

    public static int ProgressMode => BeautyConfig.Current.ProgressMode;

    public static int WidgetSeconds => BeautyConfig.Current.WidgetSeconds;

}
