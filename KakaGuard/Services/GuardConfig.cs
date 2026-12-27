using System.Text.Json;

namespace KakaGuard.Services;

/// <summary>卡卡守护的持久化设置（写入插件目录 settings.json；修改后即时生效，无需重启）。</summary>
public sealed class GuardConfig
{
    public bool Enabled { get; set; } = true;
    public bool WriteRetry { get; set; } = true;
    public int RetryDelayMs { get; set; } = 30;
    public int RetryCount { get; set; } = 60;
    public bool MemoryPreGc { get; set; } = true;
    public int PreGcThresholdMb { get; set; } = 1000;
    public bool BackgroundKeeper { get; set; } = true;
    public int KeeperIntervalSec { get; set; } = 45;
    public int KeeperThresholdMb { get; set; } = 1100;
    public bool Logging { get; set; } = true;

    private static readonly object Gate = new();
    public static GuardConfig Current { get; private set; } = new();
    public static string PluginDir { get; private set; } = "";
    public static string DataDir { get; private set; } = "";
    public static string SettingsPath { get; private set; } = "";

    public static void Load()
    {
        try
        {
            // 优先以插件 DLL 实际所在目录为插件目录（其他学校 / 不同安装布局都适用），
            // 找不到 manifest.yml 时再回退到 ClassIsland 标准目录结构。
            var asmDir = Path.GetDirectoryName(typeof(GuardConfig).Assembly.Location);
            var asmIsPluginDir = !string.IsNullOrWhiteSpace(asmDir) && File.Exists(Path.Combine(asmDir!, "manifest.yml"));
            PluginDir = asmIsPluginDir
                ? Path.GetFullPath(asmDir!)
                : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "data", "Plugins", "cn.kankan.kakaguard"));
            DataDir = Path.GetFullPath(Path.Combine(PluginDir, "..", ".."));
            if (!Directory.Exists(PluginDir)) Directory.CreateDirectory(PluginDir);
            SettingsPath = Path.Combine(PluginDir, "settings.json");
            if (File.Exists(SettingsPath))
            {
                var loaded = JsonSerializer.Deserialize<GuardConfig>(File.ReadAllText(SettingsPath));
                if (loaded != null)
                {
                    loaded.Clamp();
                    Current = loaded;
                    return;
                }
            }
        }
        catch
        {
            // 配置损坏或目录不可写时使用安全默认值
        }
        Current = new GuardConfig();
    }

    public void Clamp()
    {
        RetryDelayMs = Math.Clamp(RetryDelayMs, 10, 200);
        RetryCount = Math.Clamp(RetryCount, 10, 120);
        PreGcThresholdMb = Math.Clamp(PreGcThresholdMb, 600, 1800);
        KeeperIntervalSec = Math.Clamp(KeeperIntervalSec, 15, 180);
        KeeperThresholdMb = Math.Clamp(KeeperThresholdMb, 700, 2200);
    }

    public static bool Save()
    {
        try
        {
            Current.Clamp();
            if (string.IsNullOrEmpty(SettingsPath)) return false;
            lock (Gate)
            {
                var json = JsonSerializer.Serialize(Current, new JsonSerializerOptions { WriteIndented = true });
                var tmp = SettingsPath + ".tmp";
                try
                {
                    File.WriteAllText(tmp, json);
                    File.Move(tmp, SettingsPath, true);
                }
                finally
                {
                    try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                }
            }
            return true;
        }
        catch
        {
            // 设置保存失败不影响守护线程本身
            return false;
        }
    }

    public static bool ResetDefaults()
    {
        Current = new GuardConfig();
        return Save();
    }
}