using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace KakaGuard.Services;

/// <summary>
/// 进程内运行时加固：不改宿主磁盘文件、不新增窗口、不弹窗。
/// 1) ConfigureFileHelper.WriteAllTextSafe 遇文件锁退避重试；
/// 2) MemoryWatchDogService.CheckMemoryAndRestartIfNeeded 前先紧凑 GC，能回收就不触发无意义重启；
/// 3) 记录未处理异常线索到 KakaGuard.log，便于定位问题。
/// </summary>
internal static class HostHardening
{
    private const string HarmonyId = "cn.kankan.kakaguard.hostpatch";
    private static readonly object InstallGate = new();
    private static readonly object IoGate = new();
    private static readonly object EventGate = new();
    private static readonly Queue<string> Recent = new();
    private static bool _done;
    private static string _logPath = "";
    private static DateTime _startedAt = DateTime.Now;
    private static int _patchCount;
    private static int _writes;
    private static int _writeRetries;
    private static int _writeFails;
    private static int _gcRuns;
    private static int _gcSaved;
    private static int _manualGcs;
    private static int _lastGcBeforeMb;
    private static int _lastGcAfterMb;

    public static DateTime StartedAt => _startedAt;
    public static int PatchCount => Volatile.Read(ref _patchCount);
    public static int Writes => Volatile.Read(ref _writes);
    public static int WriteRetries => Volatile.Read(ref _writeRetries);
    public static int WriteFails => Volatile.Read(ref _writeFails);
    public static int GcRuns => Volatile.Read(ref _gcRuns);
    public static int GcSaved => Volatile.Read(ref _gcSaved);
    public static int ManualGcs => Volatile.Read(ref _manualGcs);
    public static int LastGcBeforeMb => Volatile.Read(ref _lastGcBeforeMb);
    public static int LastGcAfterMb => Volatile.Read(ref _lastGcAfterMb);

    [ModuleInitializer]
    internal static void ModuleInit() => Install();

    public static void Install()
    {
        lock (InstallGate)
        {
            if (_done) return;
            _done = true;
        }

        try
        {
            _startedAt = DateTime.Now;
            GuardConfig.Load();
            if (!string.IsNullOrEmpty(GuardConfig.SettingsPath) && !File.Exists(GuardConfig.SettingsPath)) GuardConfig.Save();
            try
            {
                var dataDir = !string.IsNullOrEmpty(GuardConfig.DataDir)
                    ? GuardConfig.DataDir
                    : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "data"));
                if (Directory.Exists(dataDir)) _logPath = Path.Combine(dataDir, "KakaGuard.log");
            }
            catch { }

            try
            {
                AppDomain.CurrentDomain.UnhandledException += (_, e) =>
                {
                    try
                    {
                        var ex = e.ExceptionObject as Exception;
                        Log("unhandled " + (ex == null ? "unknown" : ex.GetType().Name + ": " + ex.Message), true);
                    }
                    catch { }
                };
                TaskScheduler.UnobservedTaskException += (_, e) =>
                {
                    try
                    {
                        var ex = e.Exception.GetBaseException();
                        Log("task-unobserved " + ex.GetType().Name + ": " + ex.Message);
                    }
                    catch { }
                };
            }
            catch { }

            var harmonyAsm = FindHarmony();
            if (harmonyAsm == null) { Log("skip: no-harmony"); return; }
            var harmonyType = harmonyAsm.GetType("HarmonyLib.Harmony");
            var hmType = harmonyAsm.GetType("HarmonyLib.HarmonyMethod");
            if (harmonyType == null || hmType == null) { Log("skip: no-harmony-types"); return; }
            var harmony = Activator.CreateInstance(harmonyType, new object[] { HarmonyId });
            if (harmony == null) { Log("skip: no-harmony-instance"); return; }
            var patchMethod = harmonyType.GetMethods(BindingFlags.Public | BindingFlags.Instance).FirstOrDefault(m =>
            {
                if (m.Name != "Patch") return false;
                var ps = m.GetParameters();
                return ps.Length == 5 && ps[0].ParameterType == typeof(MethodBase) && ps[1].ParameterType == hmType;
            });
            if (patchMethod == null) { Log("skip: no-patch-method"); return; }

            var patched = 0;
            var writeTarget = Type.GetType("ClassIsland.Shared.Helpers.ConfigureFileHelper, ClassIsland.Shared")
                ?.GetMethod("WriteAllTextSafe", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            if (TryPatch(patchMethod, harmony, hmType, writeTarget, nameof(WriteAllTextSafePrefix))) patched++;

            var watchdog = Type.GetType("ClassIsland.Services.MemoryWatchDogService, ClassIsland")
                ?.GetMethod("CheckMemoryAndRestartIfNeeded", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (TryPatch(patchMethod, harmony, hmType, watchdog, nameof(WatchdogPrefix))) patched++;

            // 3) 修复底部“添加组件”打开组件库时没有目标列表、点“添加”无效的问题：
            //    当 TargetComponentsList 为空时，默认落到主界面第一行的组件列表，让组件库显示蓝色“添加”按钮。
            var openLib = Type.GetType("ClassIsland.Controls.EditMode.EditModeView, ClassIsland")
                ?.GetMethod("OpenComponentsLibDrawer", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (TryPatch(patchMethod, harmony, hmType, openLib, nameof(OpenComponentsLibDrawerPrefix))) patched++;

            // 4) 防止多个插件重复注册同一个设置页分组（SystemTools 在样式注入器存在时会重复注册
            //    导致 “An item with the same key has already been added. Key: systemtools.settings”）。
            //    已有同 ID 分组时直接跳过原方法，不抛异常。
            var addGroup = Type.GetType("ClassIsland.Core.Extensions.Registry.SettingsWindowRegistryExtensions, ClassIsland.Core")
                ?.GetMethods(BindingFlags.Static | BindingFlags.Public)
                .FirstOrDefault(m => m.Name == "AddSettingsPageGroup" && m.GetParameters().Length == 3);
            if (TryPatch(patchMethod, harmony, hmType, addGroup, nameof(AddSettingsPageGroupPrefix))) patched++;

            Interlocked.Exchange(ref _patchCount, patched);
            Log("installed patches=" + patched);

            // 5) AIIsland 值日生读取 ExtraIsland 的持久化配置时把枚举数字当成字符串而反序列化失败；
            //    该插件可能比卡卡守护晚加载，所以后台等它就绪后再补一次补丁（只补一次）。
            _ = Task.Run(async () =>
            {
                for (var i = 0; i < 360; i++)
                {
                    try
                    {
                        await Task.Delay(500);
                        var dutySvc = AppDomain.CurrentDomain.GetAssemblies()
                            .Select(a => { try { return a.GetType("ClassIsland.AISmartClass.Services.DutyStudentService", false); } catch { return null; } })
                            .FirstOrDefault(t => t != null);
                        var dutyTarget = dutySvc?.GetMethod("TryReadExtraIsland", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                        if (dutyTarget == null) continue;
                        if (TryPatch(patchMethod, harmony, hmType, dutyTarget, nameof(DutyExtraIslandPrefix)))
                        {
                            Interlocked.Increment(ref _patchCount);
                            Log("installed patches=" + Volatile.Read(ref _patchCount) + " (duty-compat)");
                        }
                        break;
                    }
                    catch { break; }
                }
            });
        }
        catch (Exception ex)
        {
            Log("fail: " + ex.GetType().Name + ": " + ex.Message);
        }
    }

    private static Assembly? FindHarmony()
    {
        var asm = AppDomain.CurrentDomain.GetAssemblies()
            .FirstOrDefault(a => string.Equals(a.GetName().Name, "0Harmony", StringComparison.OrdinalIgnoreCase));
        if (asm != null) return asm;
        var cand = Path.Combine(AppContext.BaseDirectory, "0Harmony.dll");
        if (File.Exists(cand))
        {
            try { return Assembly.LoadFrom(cand); } catch { }
        }
        try { return Assembly.Load("0Harmony"); } catch { return null; }
    }

    private static bool TryPatch(MethodInfo patchMethod, object harmony, Type hmType, MethodBase? target, string prefixName)
    {
        if (target == null) { Log("skip: no-target " + prefixName); return false; }
        var prefix = typeof(HostHardening).GetMethod(prefixName, BindingFlags.Static | BindingFlags.NonPublic);
        if (prefix == null) return false;
        var hm = CreateHarmonyMethod(hmType, prefix);
        if (hm == null) return false;
        try
        {
            patchMethod.Invoke(harmony, new object?[] { target, hm, null, null, null });
            return true;
        }
        catch (Exception ex)
        {
            Log("patch-fail " + prefixName + " " + ex.GetType().Name);
            return false;
        }
    }

    private static object? CreateHarmonyMethod(Type hmType, MethodInfo method)
    {
        foreach (var ctor in hmType.GetConstructors(BindingFlags.Public | BindingFlags.Instance))
        {
            var ps = ctor.GetParameters();
            if (ps.Length == 0) continue;
            if (ps[0].ParameterType != typeof(MethodInfo) && ps[0].ParameterType != typeof(MethodBase)) continue;
            var ok = true;
            var args = new object?[ps.Length];
            args[0] = method;
            for (var i = 1; i < ps.Length; i++)
            {
                if (!ps[i].IsOptional) { ok = false; break; }
                args[i] = ps[i].DefaultValue;
            }
            if (!ok) continue;
            try { return ctor.Invoke(args); } catch { }
        }
        return null;
    }

    /// <summary>Harmony 前缀：返回 false 表示已自行完成写入，跳过原方法；返回 true 交回原方法。</summary>
    private static bool WriteAllTextSafePrefix(string path, string content)
    {
        var cfg = GuardConfig.Current;
        if (!cfg.Enabled || !cfg.WriteRetry) return true;

        var attempt = 0;
        var max = cfg.RetryCount;
        var delay = cfg.RetryDelayMs;
        while (true)
        {
            try
            {
                // FileShare.Read 与宿主 ConfigWriteGuard 保持一致：允许并发读取，
                // 同时仍然独占写入，避免读取方在写入瞬间遇到共享冲突。
                using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read))
                using (var sw = new StreamWriter(fs))
                {
                    sw.Write(content);
                    // 先把 StreamWriter 的内部字符缓冲写进 FileStream，再真正落盘；否则 Flush(true) 可能刷的是空缓冲
                    sw.Flush();
                    fs.Flush(true);
                }

                var n = Interlocked.Increment(ref _writes);
                if (attempt > 0) Interlocked.Add(ref _writeRetries, attempt);
                if (n <= 2 || attempt > 0) Log($"write-ok #{n} {Path.GetFileName(path)}" + (attempt > 0 ? $" retries={attempt}" : ""));
                return false;
            }
            catch (IOException) when (attempt < max)
            {
                attempt++;
                Thread.Sleep(delay);
            }
            catch (UnauthorizedAccessException) when (attempt < max)
            {
                attempt++;
                Thread.Sleep(delay);
            }
            catch (Exception ex)
            {
                Interlocked.Increment(ref _writeFails);
                if (attempt > 0 || ex is not IOException)
                {
                    Log("fallback " + Path.GetFileName(path) + " after=" + attempt + " " + ex.GetType().Name);
                }
                return true;
            }
        }
    }

    /// <summary>Harmony 前缀：底部“添加组件”打开组件库时若没有目标列表，默认指向主界面某一行的组件集合。</summary>
    private static void OpenComponentsLibDrawerPrefix(object __instance, object[] __args)
    {
        try
        {
            if (!GuardConfig.Current.Enabled) return;
            if (__args == null || __args.Length < 1 || __args[0] != null) return;
            var vm = __instance.GetType().GetProperty("ViewModel", BindingFlags.Public | BindingFlags.Instance)?.GetValue(__instance);
            var comps = vm?.GetType().GetProperty("ComponentsService", BindingFlags.Public | BindingFlags.Instance)?.GetValue(vm);
            var cur = comps?.GetType().GetProperty("CurrentComponents", BindingFlags.Public | BindingFlags.Instance)?.GetValue(comps);
            var lines = cur?.GetType().GetProperty("Lines", BindingFlags.Public | BindingFlags.Instance)?.GetValue(cur) as System.Collections.IEnumerable;
            if (lines == null) return;
            var lineList = lines as System.Collections.IList;
            object? firstChildren = null;
            object? chosen = null;
            foreach (var line in lines)
            {
                if (line == null) continue;
                var children = line.GetType().GetProperty("Children", BindingFlags.Public | BindingFlags.Instance)?.GetValue(line);
                if (children == null) continue;
                firstChildren ??= children;
                var isMain = line.GetType().GetProperty("IsMainLine", BindingFlags.Public | BindingFlags.Instance)?.GetValue(line);
                if (isMain is true) { chosen = children; break; }
            }
            chosen ??= firstChildren;
            // 空白课表/新档案可能一行都没有：此时自动补一条主界面行，
            // 否则组件库仍然没有可添加的目标，底部「添加组件」会再次失效。
            if (chosen == null && lineList != null && cur != null)
            {
                try
                {
                    var lineType = lines.GetType().IsGenericType ? lines.GetType().GetGenericArguments().FirstOrDefault() : null;
                    var newLine = lineType == null ? null : Activator.CreateInstance(lineType);
                    if (newLine != null)
                    {
                        lineList.Add(newLine);
                        var children = lineType!.GetProperty("Children", BindingFlags.Public | BindingFlags.Instance)?.GetValue(newLine);
                        if (children != null)
                        {
                            var mainProp = lineType.GetProperty("IsMainLine", BindingFlags.Public | BindingFlags.Instance);
                            if (mainProp != null && mainProp.CanWrite && mainProp.PropertyType == typeof(bool)) mainProp.SetValue(newLine, true);
                            chosen = children;
                            Log("addtarget -> created empty main line");
                        }
                    }
                }
                catch (Exception ex)
                {
                    Log("addtarget-newline-fail " + ex.GetType().Name + ": " + ex.Message);
                }
            }
            if (chosen == null) return;
            __args[0] = chosen;
            var count = chosen is System.Collections.ICollection c ? c.Count : -1;
            Log("addtarget -> line children count=" + count);
        }
        catch (Exception ex)
        {
            Log("addtarget-fail " + ex.GetType().Name + ": " + ex.Message);
        }
    }

    /// <summary>Harmony 前缀：设置页分组 ID 已存在时跳过原 AddSettingsPageGroup，避免重复键异常。</summary>
    private static bool AddSettingsPageGroupPrefix(IServiceCollection services, string id, object info, ref IServiceCollection? __result)
    {
        try
        {
            if (!GuardConfig.Current.Enabled) return true;
            var reg = Type.GetType("ClassIsland.Core.Services.Registry.SettingsWindowRegistryService, ClassIsland.Core");
            var groups = reg?.GetProperty("Groups", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
            if (groups is System.Collections.IDictionary dict && id != null && dict.Contains(id))
            {
                // AddSettingsPageGroup 返回 IServiceCollection（供链式调用），跳过原方法时必须补上同样的返回值，
                // 否则调用方继续 .AddSettingsPage(...) 时可能因 null 抛异常。
                __result = services;
                Log("skip duplicate settings group: " + id);
                return false;
            }
        }
        catch { }
        return true;
    }

    /// <summary>Harmony 前缀：兼容 AIIsland 读取 ExtraIsland 的 OnDuty.json（DutyState 在 ExtraIsland 中为数字枚举）。</summary>
    private static bool DutyExtraIslandPrefix(ref object? __result)
    {
        try
        {
            if (!GuardConfig.Current.Enabled) return true;
            var dataDir = !string.IsNullOrEmpty(GuardConfig.DataDir)
                ? GuardConfig.DataDir
                : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "data"));
            var baseCfg = Path.Combine(dataDir, "Config", "Plugins");
            var path = Path.Combine(baseCfg, "ink.lipoly.ext.extraisland", "Persisted", "OnDuty.json");
            if (!File.Exists(path)) path = Path.Combine(baseCfg, "ExtraIsland", "Persisted", "OnDuty.json");
            if (!File.Exists(path)) return true;

            using var doc = System.Text.Json.JsonDocument.Parse(ReadAllTextShared(path));
            var root = doc.RootElement;
            if (!root.TryGetProperty("Peoples", out var peoples) || peoples.ValueKind != System.Text.Json.JsonValueKind.Array) return true;

            var cur = GetIntProp(root, "CurrentPeopleIndex", 0);
            var num = Math.Clamp(GetIntProp(root, "NumberOfPeoples", 1), 0, 64); // 与 ExtraIsland 原逻辑一致，支持较多人数的小组；0 人时交给原方法返回空
            var grouped = true;
            var inout = false;
            if (root.TryGetProperty("DutyState", out var ds))
            {
                if (ds.ValueKind == System.Text.Json.JsonValueKind.Number)
                {
                    var v = ds.TryGetInt32(out var n) ? n : 0;
                    grouped = v == 0;
                    inout = v == 1;
                }
                else if (ds.ValueKind == System.Text.Json.JsonValueKind.String)
                {
                    var st = (ds.GetString() ?? "").Trim();
                    if (int.TryParse(st, out var sn))
                    {
                        // 某些版本的 ExtraIsland 把枚举序列化成数字字符串（"0" / "1"），一并兼容
                        grouped = sn == 0;
                        inout = sn == 1;
                    }
                    else
                    {
                        inout = string.Equals(st, "InOut", StringComparison.OrdinalIgnoreCase);
                        grouped = string.Equals(st, "Grouped", StringComparison.OrdinalIgnoreCase);
                    }
                }
            }
            if (!grouped && !inout) return true;

            var picked = new List<(string Name, int Index)>();
            if (inout)
            {
                var a = cur;
                var b = cur % 2 == 1 ? cur - 1 : cur + 1;
                foreach (var idx in new[] { a, b })
                {
                    var item = PickPerson(peoples, idx);
                    if (item != null) picked.Add(item.Value);
                }
            }
            else
            {
                for (var i = 0; i < num; i++)
                {
                    var item = PickPerson(peoples, cur + i);
                    if (item != null) picked.Add(item.Value);
                }
            }
            var names = picked.Select(p => p.Name).Where(n => !string.IsNullOrWhiteSpace(n)).ToList();
            if (names.Count == 0) return true;

            var infoType = Type.GetType("ClassIsland.AISmartClass.Services.DutyStudentInfo, ClassIsland.AISmartClass");
            if (infoType == null)
            {
                foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
                {
                    try { infoType = a.GetType("ClassIsland.AISmartClass.Services.DutyStudentInfo", false); } catch { }
                    if (infoType != null) break;
                }
            }
            if (infoType == null) return true;
            var info = Activator.CreateInstance(infoType);
            if (info == null) return true;
            infoType.GetProperty("Source")?.SetValue(info, "ExtraIsland");
            infoType.GetProperty("Students")?.SetValue(info, names);
            infoType.GetProperty("Projects")?.SetValue(info, new List<string>());

            try
            {
                var itemType = infoType.Assembly.GetType("ClassIsland.AISmartClass.Services.ExtraIslandPeopleItem");
                if (itemType != null)
                {
                    var listType = typeof(List<>).MakeGenericType(itemType);
                    var list = Activator.CreateInstance(listType);
                    var add = listType.GetMethod("Add");
                    foreach (var p in picked)
                    {
                        var it = Activator.CreateInstance(itemType);
                        itemType.GetProperty("Name")?.SetValue(it, p.Name);
                        itemType.GetProperty("Index")?.SetValue(it, p.Index);
                        add?.Invoke(list, new[] { it });
                    }
                    infoType.GetProperty("RawData")?.SetValue(info, list);
                }
            }
            catch { }

            __result = info;
            return false;
        }
        catch (Exception ex)
        {
            Log("duty-compat-fail " + ex.GetType().Name + ": " + ex.Message);
            return true;
        }
    }

    private static int GetIntProp(System.Text.Json.JsonElement root, string name, int fallback)
    {
        try
        {
            if (root.TryGetProperty(name, out var v))
            {
                if (v.ValueKind == System.Text.Json.JsonValueKind.Number && v.TryGetInt32(out var n)) return n;
                if (v.ValueKind == System.Text.Json.JsonValueKind.String && int.TryParse(v.GetString(), out var m)) return m;
            }
        }
        catch { }
        return fallback;
    }

    private static string ReadAllTextShared(string path)
    {
        for (var i = 0; i < 3; i++)
        {
            try
            {
                using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var sr = new StreamReader(fs, System.Text.Encoding.UTF8, true);
                return sr.ReadToEnd();
            }
            catch (IOException) when (i < 2)
            {
                Thread.Sleep(40);
            }
        }
        return File.ReadAllText(path);
    }

    private static (string Name, int Index)? PickPerson(System.Text.Json.JsonElement peoples, int index)
    {
        try
        {
            var arr = peoples.EnumerateArray().ToList();
            if (arr.Count == 0) return null;
            var anyIndexField = false;
            foreach (var p in arr)
            {
                if (p.TryGetProperty("Index", out _)) { anyIndexField = true; break; }
            }
            if (anyIndexField)
            {
                foreach (var p in arr)
                {
                    var pi = GetIntProp(p, "Index", int.MinValue);
                    if (pi != index) continue;
                    var nm = p.TryGetProperty("Name", out var n) && n.ValueKind == System.Text.Json.JsonValueKind.String ? n.GetString() ?? "" : "";
                    return (nm, index);
                }
                // 与 ExtraIsland / AIIsland 原始语义一致：索引越界或人员缺失时视为没有值日生，不拿别人顶替。
                return null;
            }
            // 极旧格式没有 Index 字段时按数组下标兜底。
            var fallback = arr[((index % arr.Count) + arr.Count) % arr.Count];
            var fname = fallback.TryGetProperty("Name", out var fn) && fn.ValueKind == System.Text.Json.JsonValueKind.String ? fn.GetString() ?? "" : "";
            return (fname, index);
        }
        catch { return null; }
    }

    /// <summary>宿主内存看门狗的前置 GC：回收可回收内存，降低无谓重启；仍超限则交回宿主原逻辑。</summary>
    private static void WatchdogPrefix()
    {
        try
        {
            var cfg = GuardConfig.Current;
            if (!cfg.Enabled || !cfg.MemoryPreGc) return;

            var proc = Process.GetCurrentProcess();
            var before = proc.PrivateMemorySize64;
            var threshold = (long)cfg.PreGcThresholdMb * 1024L * 1024L;
            if (before < threshold) return;
            CollectQuietly();
            proc.Refresh();
            var after = proc.PrivateMemorySize64;
            var n = Interlocked.Increment(ref _gcRuns);
            Volatile.Write(ref _lastGcBeforeMb, (int)(before >> 20));
            Volatile.Write(ref _lastGcAfterMb, (int)(after >> 20));
            if (after < 1_500_000_000L && before >= 1_500_000_000L)
            {
                Interlocked.Increment(ref _gcSaved);
                Log($"watchdog-gc-saved #{n} {before >> 20}MB -> {after >> 20}MB");
            }
            else if (after < before - 16 * 1024 * 1024)
            {
                Log($"watchdog-gc #{n} {before >> 20}MB -> {after >> 20}MB");
            }
        }
        catch
        {
            // 加固逻辑绝不抛出到宿主
        }
    }

    public static void ManualCollect()
    {
        try
        {
            var proc = Process.GetCurrentProcess();
            var before = proc.PrivateMemorySize64;
            CollectQuietly();
            proc.Refresh();
            var after = proc.PrivateMemorySize64;
            var n = Interlocked.Increment(ref _manualGcs);
            Volatile.Write(ref _lastGcBeforeMb, (int)(before >> 20));
            Volatile.Write(ref _lastGcAfterMb, (int)(after >> 20));
            Log($"manual-gc #{n} {before >> 20}MB -> {after >> 20}MB");
        }
        catch { }
    }

    internal static void CollectQuietly()
    {
        try
        {
            GC.Collect(2, GCCollectionMode.Aggressive, true, true);
            GC.WaitForPendingFinalizers();
            GC.Collect(2, GCCollectionMode.Optimized, false, false);
        }
        catch { }
    }

    internal static bool TryGetProcessMemory(out long privateBytes, out long workingBytes)
    {
        try
        {
            var proc = Process.GetCurrentProcess();
            proc.Refresh();
            privateBytes = proc.PrivateMemorySize64;
            workingBytes = proc.WorkingSet64;
            return true;
        }
        catch
        {
            privateBytes = 0;
            workingBytes = 0;
            return false;
        }
    }

    public static string[] RecentEvents(int max = 14)
    {
        try
        {
            lock (EventGate)
            {
                if (Recent.Count == 0) return Array.Empty<string>();
                return Recent.Skip(Math.Max(0, Recent.Count - max)).ToArray();
            }
        }
        catch { return Array.Empty<string>(); }
    }

    internal static void Log(string msg, bool always = false)
    {
        try
        {
            if (!always && !GuardConfig.Current.Logging) return;
            var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [pid {Environment.ProcessId}] {msg}";
            lock (EventGate)
            {
                Recent.Enqueue(line);
                while (Recent.Count > 80) Recent.Dequeue();
            }
            if (_logPath.Length == 0) return;
            lock (IoGate)
            {
                try
                {
                    var fi = new FileInfo(_logPath);
                    if (fi.Exists && fi.Length > 512 * 1024)
                    {
                        var old = _logPath + ".old";
                        if (File.Exists(old)) File.Delete(old);
                        File.Move(_logPath, old);
                    }
                }
                catch { }
                File.AppendAllText(_logPath, line + Environment.NewLine);
            }
        }
        catch { }
    }
}

/// <summary>轻量后台内存守护：按设定周期查看一次进程私有内存，偏高才温和回收；平时不干扰宿主。</summary>
internal sealed class KakaMemoryKeeper : BackgroundService
{
    private static int KeeperGcCounter;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            var clock = Stopwatch.StartNew();
            var lastTick = 0.0;
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    // 按剩余时间动态等待（1–5 秒）：既保留配置热更新响应，又不会让 15 秒间隔被 5 秒轮询拖成 20 秒
                    var cfg = GuardConfig.Current;
                    var wait = 5.0;
                    if (cfg.Enabled && cfg.BackgroundKeeper)
                    {
                        wait = Math.Clamp(cfg.KeeperIntervalSec - (clock.Elapsed.TotalSeconds - lastTick), 1.0, 5.0);
                    }

                    await Task.Delay(TimeSpan.FromSeconds(wait), stoppingToken);
                    cfg = GuardConfig.Current;
                    if (!cfg.Enabled || !cfg.BackgroundKeeper) continue;
                    var nowTick = clock.Elapsed.TotalSeconds;
                    if (nowTick - lastTick < cfg.KeeperIntervalSec - 0.05) continue;
                    lastTick = nowTick;
                    if (!HostHardening.TryGetProcessMemory(out var mem, out _)) continue;
                    if (mem < (long)cfg.KeeperThresholdMb * 1024L * 1024L) continue;
                    HostHardening.CollectQuietly();
                    HostHardening.TryGetProcessMemory(out var after, out _);
                    var n = Interlocked.Increment(ref KeeperGcCounter);
                    HostHardening.Log($"keeper-gc #{n} {mem >> 20}MB -> {after >> 20}MB");
                }
                catch (OperationCanceledException) { break; }
                catch { }
            }
        }
        catch (OperationCanceledException) { }
        catch { }
    }
}