using Avalonia.Threading;
using ClassIsland.Core.Abstractions.Services;
using ClassIsland.Shared;
using ClassIsland.Shared.Enums;
using ClassIsland.Shared.Models.Profile;

namespace OrbitSchedule.Services;

public enum BeautyLessonMode
{
    Idle,
    OnClass,
    Prepare,
    Breaking,
    AfterSchool
}

/// <summary>一节课程（紧凑七节课表组件用）。</summary>
public sealed class LessonEntry
{
    public string Subject { get; init; } = "自习";

    /// <summary>官方科目档案里的单字缩写（Subject.Initial）；为空时界面自动回退到科目首字。</summary>
    public string Short { get; init; } = "";
    public TimeSpan Start { get; init; }
    public TimeSpan End { get; init; }
    public bool IsChanged { get; init; }

    /// <summary>官方时间表中的节次序号（从 1 起，按全部正课槽位计数，停用课程也占节次）。</summary>
    public int Period { get; init; }
}

/// <summary>同一时刻的课程快照，供全部组件共用。</summary>
public sealed class LessonSnapshot
{
    public BeautyLessonMode Mode { get; init; } = BeautyLessonMode.Idle;
    public string Key { get; init; } = "idle";
    public string Kicker { get; init; } = "CLASSISLAND";
    public string Title { get; init; } = "暂无课程";
    public string Pill { get; init; } = "";
    public string Label { get; init; } = "待机中";
    public bool HasRange { get; init; }
    public TimeSpan Start { get; init; }
    public TimeSpan End { get; init; }
    public int TotalLessons { get; init; }
    public int DoneLessons { get; init; }

    /// <summary>课间 / 准备状态的显示名称（优先采用时间表里的自定义课间名，其次按真实间隔智能推断）。</summary>
    public string BreakTitle { get; init; } = "";

    /// <summary>当天全部正课（顺序排列，仅 TimeType==0 的课程时间点）。</summary>
    public IReadOnlyList<LessonEntry> Lessons { get; init; } = Array.Empty<LessonEntry>();

    /// <summary>明日全部正课（放学后 / 今日无课时用于明日课表预告）。</summary>
    public IReadOnlyList<LessonEntry> TomorrowLessons { get; init; } = Array.Empty<LessonEntry>();

    /// <summary>当前聚焦课程在 <see cref="Lessons"/> 中的下标（上课=本节，课间/准备=下一节，放学=最后一节，无课=-1）。</summary>
    public int FocusIndex { get; init; } = -1;
}

/// <summary>
/// 课程数据中枢：只读宿主的 ILessonsService / IProfileService，1 秒轮询一次，
/// 内容（课程 / 模式）变化时才通知界面，避免反复触发动画。
/// </summary>
public static class LessonHub
{
    private static DispatcherTimer? _timer;
    private static ILessonsService? _lessons;
    private static IProfileService? _profile;
    private static LessonSnapshot _current = new();

    public static LessonSnapshot Current => _current;

    /// <summary>当前科目/模式发生变化时触发（UI 线程）。</summary>
    public static event Action<LessonSnapshot>? Changed;

    public static void EnsureStarted()
    {
        if (_timer != null)
        {
            return;
        }

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1000) };
        _timer.Tick += (_, _) => Poll();
        _timer.Start();
        Poll();
    }

    private static void Poll()
    {
        ILessonsService? svc = _lessons;
        if (svc == null)
        {
            try
            {
                svc = IAppHost.Host?.Services.GetService(typeof(ILessonsService)) as ILessonsService;
                _lessons = svc;
            }
            catch
            {
                svc = null;
            }
        }

        if (_profile == null)
        {
            try
            {
                _profile = IAppHost.Host?.Services.GetService(typeof(IProfileService)) as IProfileService;
            }
            catch
            {
                _profile = null;
            }
        }

        LessonSnapshot snap;
        try
        {
            snap = svc == null ? new LessonSnapshot() : Build(svc);
        }
        catch
        {
            snap = new LessonSnapshot();
        }

        var keyChanged = !string.Equals(snap.Key, _current.Key, StringComparison.Ordinal);
        _current = snap;
        if (keyChanged)
        {
            try
            {
                Changed?.Invoke(snap);
            }
            catch
            {
                // 通知异常忽略
            }
        }
    }

    private static List<LessonEntry> BuildLessons(ClassPlan? plan, bool requirePlan = false, Profile? profileOverride = null)
    {
        var lessons = new List<LessonEntry>();
        try
        {
            if (plan == null)
            {
                return lessons;
            }

            // 明日预告只过滤「没有配置任何课程」的占位课表；显式排入日程的课表即使未参与自动匹配也应正常预告
            if (requirePlan && (plan.Classes == null || plan.Classes.Count == 0))
            {
                return lessons;
            }

            var items = plan.ValidTimeLayoutItems;
            if (items == null)
            {
                return lessons;
            }

            var profile = profileOverride ?? _profile?.Profile;
            var classes = plan.Classes;
            var periodNo = 0;
            foreach (var item in items)
            {
                if (item == null || item.TimeType != 0 || item.EndTime <= item.StartTime)
                {
                    continue; // 只保留正课，过滤课间 / 分割线
                }

                periodNo++;
                ClassInfo? ci = null;
                if (classes != null)
                {
                    foreach (var c in classes)
                    {
                        if (c != null && ReferenceEquals(c.CurrentTimeLayoutItem, item))
                        {
                            ci = c;
                            break;
                        }
                    }

                    if (ci == null)
                    {
                        foreach (var c in classes)
                        {
                            var t = c?.CurrentTimeLayoutItem;
                            if (t != null && t.StartTime == item.StartTime && t.EndTime == item.EndTime)
                            {
                                ci = c;
                                break;
                            }
                        }
                    }
                }

                if (ci != null && !ci.IsEnabled)
                {
                    continue; // 调休 / 停用的课节不显示
                }

                var name = "";
                var shortName = "";
                if (ci != null && profile != null)
                {
                    try
                    {
                        if (profile.Subjects.TryGetValue(ci.SubjectId, out var subj) && subj != null)
                        {
                            name = (subj.Name ?? "").Trim();
                            shortName = (subj.Initial ?? "").Trim();
                        }
                    }
                    catch
                    {
                        // 忽略
                    }
                }

                if (name.Length == 0)
                {
                    name = "自习";
                }

                lessons.Add(new LessonEntry
                {
                    Subject = name,
                    Short = shortName,
                    Start = item.StartTime,
                    End = item.EndTime,
                    IsChanged = ci?.IsChangedClass == true,
                    Period = periodNo
                });
            }
        }
        catch
        {
            // 课表映射失败时保持空列表，不影响其它组件
        }

        return lessons;
    }

    private static int ComputeFocus(IReadOnlyList<LessonEntry> lessons, ILessonsService svc, TimeState state, TimeSpan nowT)
    {
        if (lessons.Count == 0)
        {
            return -1;
        }

        if (state == TimeState.AfterSchool)
        {
            return lessons.Count - 1;
        }

        // 优先用宿主给出的当前 / 下一节时间点精确匹配
        try
        {
            TimeLayoutItem? target = state == TimeState.OnClass ? svc.CurrentTimeLayoutItem : svc.NextClassTimeLayoutItem;
            // 宿主状态切换有一小段延迟：已结束的当前时间点不能再当作聚焦课程，否则会短暂显示成无课
            if (target != null && target.EndTime > target.StartTime && target.EndTime >= nowT)
            {
                for (var i = 0; i < lessons.Count; i++)
                {
                    if (lessons[i].Start == target.StartTime && lessons[i].End == target.EndTime)
                    {
                        return i;
                    }
                }
            }
        }
        catch
        {
            // 忽略
        }

        // 按时间兜底：正在上的课 → 否则第一节还没结束的课 → 最后一节
        for (var i = 0; i < lessons.Count; i++)
        {
            if (nowT >= lessons[i].Start && nowT <= lessons[i].End)
            {
                return i;
            }
        }

        for (var i = 0; i < lessons.Count; i++)
        {
            if (lessons[i].End >= nowT)
            {
                return i;
            }
        }

        return lessons.Count - 1;
    }

    private static string ScheduleSignature(IReadOnlyList<LessonEntry> lessons)
    {
        if (lessons.Count == 0)
        {
            return "0";
        }

        var sb = new System.Text.StringBuilder();
        foreach (var l in lessons)
        {
            sb.Append((int)l.Start.TotalMinutes).Append('-').Append((int)l.End.TotalMinutes).Append(':')
                .Append(l.Subject).Append('|').Append(l.Short).Append(l.IsChanged ? "*" : "").Append(';');
        }

        return sb.ToString();
    }

    private static List<LessonEntry> BuildTomorrowLessons(ILessonsService svc)
    {
        try
        {
            var plan = svc.GetClassPlanByDate(OrbitClock.Now + TimeSpan.FromDays(1));
            return BuildLessons(plan, requirePlan: true);
        }
        catch
        {
            return new List<LessonEntry>();
        }
    }

    /// <summary>所有低于当前课的已上正课里，结束时间最晚的一节（用于确定真实课间区间）。</summary>
    private static TimeSpan PreviousLessonEnd(IReadOnlyList<LessonEntry> lessons, TimeSpan nextStart)
    {
        var prev = TimeSpan.Zero;
        foreach (var l in lessons)
        {
            if (l.End <= nextStart && l.End > prev)
            {
                prev = l.End;
            }
        }

        return prev;
    }

    /// <summary>
    /// 课间 / 午休 / 晚饭 / 大课间名称：先读时间表里 TimeType==1 的官方课间项自定义名称（别的学校可自由命名），
    /// 未命名时再按真实空档长度与时段智能推断，不把某一所学校的作息写死。
    /// </summary>
    private static string TakeHead(string text, int maxTextElements)
    {
        if (string.IsNullOrEmpty(text) || maxTextElements <= 0)
        {
            return "";
        }

        try
        {
            var starts = System.Globalization.StringInfo.ParseCombiningCharacters(text);
            return starts.Length <= maxTextElements ? text : text.Substring(0, starts[maxTextElements]);
        }
        catch
        {
            return text.Length <= maxTextElements ? text : text.Substring(0, maxTextElements);
        }
    }

    private static string ResolveBreakTitle(ClassPlan? plan, TimeSpan prevEnd, TimeSpan nextStart, bool prepare)
    {
        if (prevEnd <= TimeSpan.Zero)
        {
            return prepare ? "准备上课" : "课前准备";
        }

        if (nextStart <= prevEnd)
        {
            return "准备上课";
        }

        var minutes = (nextStart - prevEnd).TotalMinutes;
        if (minutes <= 0.5)
        {
            return "准备上课";
        }

        var windowStart = prevEnd;
        var windowEnd = nextStart;
        var hasWindow = false;
        try
        {
            var items = plan?.ValidTimeLayoutItems;
            if (items != null)
            {
                foreach (var it in items)
                {
                    if (it == null || it.TimeType != 1)
                    {
                        continue;
                    }

                    // 只认真正覆盖这段空档的课间项（时间表一般与空档首尾对齐）
                    if (it.EndTime <= prevEnd || it.StartTime >= nextStart)
                    {
                        continue;
                    }

                    var custom = (it.BreakName ?? "").Replace("\r", "").Replace("\n", "").Trim();
                    if (custom.Length > 0)
                    {
                        // 保留 6 字以内，较长名称在 480×46 中央胶囊里会与倒计时争位
                        return TakeHead(custom, 6);
                    }

                    // 没有自定义名称时，取最靠近下一节课的课间项作为真实空档窗口
                    if (!hasWindow || it.StartTime >= windowStart)
                    {
                        windowStart = it.StartTime;
                        windowEnd = it.EndTime;
                        hasWindow = true;
                    }
                }
            }
        }
        catch
        {
            // 时间表读取异常时继续走通用推断
        }

        if (hasWindow && windowEnd > windowStart)
        {
            minutes = (windowEnd - windowStart).TotalMinutes;
        }

        // 通用推断：不依赖具体学校
        var startHour = windowStart.TotalHours;
        if (startHour >= 10.5 && startHour < 15.0 && minutes >= 40.0)
        {
            return "午休";
        }

        if (startHour >= 16.0 && startHour < 21.0 && minutes >= 30.0)
        {
            return "晚饭";
        }

        if (minutes >= 20.0)
        {
            return "大课间";
        }

        return prepare ? "准备上课" : "课间休息";
    }

    private static LessonSnapshot Build(ILessonsService svc)
    {
        var now = OrbitClock.Now;
        var nowT = now.TimeOfDay;
        var state = svc.CurrentState;
        var plan = svc.CurrentClassPlan;
        var lessons = BuildLessons(plan);
        int totalLessons = lessons.Count, doneLessons = 0;
        foreach (var l in lessons)
        {
            if (l.End < nowT && l.End > l.Start)
            {
                doneLessons++;
            }
        }

        var focus = ComputeFocus(lessons, svc, state, nowT);
        // 最后一节已经结束：即使宿主因为时间表末尾还有分割线 / 课间项而暂时停留在 Breaking / None，
        // 也应当按「放学」收尾，而不是退回「今日课程」或空状态。
        var dayFinished = lessons.Count > 0 && lessons[^1].End < nowT;
        var afterLike = state == TimeState.AfterSchool || dayFinished;
        IReadOnlyList<LessonEntry> tomorrow = afterLike || lessons.Count == 0
            ? BuildTomorrowLessons(svc)
            : Array.Empty<LessonEntry>();
        // 日期参与 Key：跨天后即使课表完全相同也会刷新一次，周末 / 节假日连续无课时日期章不会停留在昨天
        var keySig = now.Date.Ticks + "/" + ScheduleSignature(lessons) + "/" + ScheduleSignature(tomorrow);

        if (state == TimeState.OnClass && !dayFinished)
        {
            var subj = svc.CurrentSubject;
            var item = svc.CurrentTimeLayoutItem;
            var focusLesson = focus >= 0 && focus < lessons.Count ? lessons[focus] : null;
            var itemMatchesFocus = item != null && focusLesson != null
                && item.StartTime == focusLesson.Start && item.EndTime == focusLesson.End;
            var hostName = (subj?.Name ?? "").Trim();
            var hostValid = !string.IsNullOrWhiteSpace(hostName) && hostName != "???"
                && itemMatchesFocus && item!.EndTime > item.StartTime && item.EndTime >= nowT;
            if (hostValid)
            {
                var title = hostName;
                var num = focusLesson!.Period > 0 ? focusLesson.Period : focus + 1;
                return new LessonSnapshot
                {
                    Mode = BeautyLessonMode.OnClass,
                    Kicker = "CURRENT CLASS",
                    Title = title,
                    Pill = num > 0 ? $"第{num}节" : "上课中",
                    Label = "正在上课",
                    HasRange = true,
                    Start = item!.StartTime,
                    End = item.EndTime,
                    TotalLessons = totalLessons,
                    DoneLessons = doneLessons,
                    Lessons = lessons,
                    TomorrowLessons = tomorrow,
                    FocusIndex = focus,
                    Key = $"on|{title}|{num}|{item.StartTime.TotalSeconds}|{keySig}"
                };
            }
            // 宿主正处于 OnClass，但科目缺失（宿主回退成 "???"）或时间点不匹配：
            // 若当前时段本身是一节启用中的正课（只是没填科目），仍按「正在上课」显示该节（BuildLessons 已回退为自习），
            // 避免把整节空科目课上成 00:00 的「课间休息」；只有当前时段被停用/跳过时才看下一节可用课程。
            if (focusLesson != null && nowT >= focusLesson.Start && nowT <= focusLesson.End)
            {
                var title = (focusLesson.Subject ?? "").Trim();
                if (title.Length == 0 || title == "???")
                {
                    title = "自习";
                }

                var num = focusLesson.Period > 0 ? focusLesson.Period : focus + 1;
                return new LessonSnapshot
                {
                    Mode = BeautyLessonMode.OnClass,
                    Kicker = "CURRENT CLASS",
                    Title = title,
                    Pill = num > 0 ? $"第{num}节" : "上课中",
                    Label = "正在上课",
                    HasRange = true,
                    Start = focusLesson.Start,
                    End = focusLesson.End,
                    TotalLessons = totalLessons,
                    DoneLessons = doneLessons,
                    Lessons = lessons,
                    TomorrowLessons = tomorrow,
                    FocusIndex = focus,
                    Key = $"on|{title}|{num}|{focusLesson.Start.TotalSeconds}|{keySig}"
                };
            }

            if (focusLesson != null && focusLesson.End >= nowT)
            {
                var startAt = focusLesson.Start;
                var endAt = focusLesson.End;
                var prep = nowT < startAt;
                var breakTitle = prep ? "准备上课" : ResolveBreakTitle(plan, PreviousLessonEnd(lessons, startAt), startAt, false);
                return new LessonSnapshot
                {
                    Mode = prep ? BeautyLessonMode.Prepare : BeautyLessonMode.Breaking,
                    Kicker = "NEXT CLASS",
                    Title = focusLesson.Subject,
                    Pill = prep ? "即将上课" : "课间休息",
                    Label = prep ? "即将上课" : "课间休息",
                    BreakTitle = breakTitle,
                    HasRange = true,
                    Start = startAt,
                    End = endAt,
                    TotalLessons = totalLessons,
                    DoneLessons = doneLessons,
                    Lessons = lessons,
                    TomorrowLessons = tomorrow,
                    FocusIndex = focus,
                    Key = $"{(prep ? "prep" : "break")}|{focusLesson.Subject}|{breakTitle}|{startAt.TotalSeconds}|{focusLesson.Period}|{keySig}"
                };
            }
        }

        if (!dayFinished && state is TimeState.OnClass or TimeState.PrepareOnClass or TimeState.Breaking or TimeState.None)
        {
            var item = svc.NextClassTimeLayoutItem;
            var focusLesson = focus >= 0 && focus < lessons.Count ? lessons[focus] : null;
            var itemMatchesFocus = item != null && focusLesson != null
                && item.StartTime == focusLesson.Start && item.EndTime == focusLesson.End
                && item.EndTime > item.StartTime && item.EndTime >= nowT;
            if (focusLesson != null && (itemMatchesFocus || focusLesson.End >= nowT))
            {
                var useHostItem = itemMatchesFocus && item != null;
                var startAt = useHostItem ? item!.StartTime : focusLesson.Start;
                var endAt = useHostItem ? item!.EndTime : focusLesson.End;
                var nextSubj = svc.NextClassSubject;
                var hostNext = (nextSubj?.Name ?? "").Trim();
                var title = useHostItem && !string.IsNullOrWhiteSpace(hostNext) && hostNext != "???"
                    ? hostNext
                    : focusLesson.Subject;
                var prep = state == TimeState.PrepareOnClass
                    || (state == TimeState.None && nowT < startAt)
                    || (state == TimeState.OnClass && nowT < startAt);
                var prevEnd = PreviousLessonEnd(lessons, startAt);
                var breakTitle = ResolveBreakTitle(plan, prevEnd, startAt, prep);
                var periodNo = focusLesson.Period > 0 ? focusLesson.Period : focus + 1;
                return new LessonSnapshot
                {
                    Mode = prep ? BeautyLessonMode.Prepare : BeautyLessonMode.Breaking,
                    Kicker = state == TimeState.OnClass || prep ? "NEXT CLASS" : "BREAKING",
                    Title = title,
                    Pill = prep ? "即将上课" : "课间休息",
                    Label = prep ? "即将上课" : "课间休息",
                    BreakTitle = breakTitle,
                    HasRange = true,
                    Start = startAt,
                    End = endAt,
                    TotalLessons = totalLessons,
                    DoneLessons = doneLessons,
                    Lessons = lessons,
                    TomorrowLessons = tomorrow,
                    FocusIndex = focus,
                    Key = $"{(prep ? "prep" : "break")}|{title}|{breakTitle}|{startAt.TotalSeconds}|{periodNo}|{keySig}"
                };
            }
        }

        if (afterLike)
        {
            return new LessonSnapshot
            {
                Mode = BeautyLessonMode.AfterSchool,
                Kicker = "AFTER SCHOOL",
                Title = "课程已结束",
                Pill = "已放学",
                Label = "已放学",
                TotalLessons = totalLessons,
                DoneLessons = totalLessons,
                Lessons = lessons,
                TomorrowLessons = tomorrow,
                FocusIndex = lessons.Count > 0 ? lessons.Count - 1 : focus,
                Key = $"after|{keySig}"
            };
        }

        return new LessonSnapshot
        {
            TotalLessons = totalLessons,
            DoneLessons = doneLessons,
            Lessons = lessons,
            TomorrowLessons = tomorrow,
            FocusIndex = focus,
            Key = $"idle|{totalLessons}|{focus}|{keySig}"
        };
    }
}