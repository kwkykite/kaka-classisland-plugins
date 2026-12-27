using ClassIsland.Core.Abstractions.Services;
using ClassIsland.Shared;

namespace OrbitSchedule.Services;

/// <summary>
/// 课表统一时钟：优先读取宿主的 ExactTimeService（服务器时间 + 时间偏移），
/// 获取失败时退回系统本地时间，保证课表与 ClassIsland 主时钟一致。
/// </summary>
public static class OrbitClock
{
    private static IExactTimeService? _exact;

    public static DateTime Now
    {
        get
        {
            var svc = _exact;
            if (svc == null)
            {
                try
                {
                    svc = IAppHost.Host?.Services.GetService(typeof(IExactTimeService)) as IExactTimeService;
                    _exact = svc;
                }
                catch
                {
                    svc = null;
                }
            }

            if (svc != null)
            {
                try
                {
                    return svc.GetCurrentLocalDateTime();
                }
                catch
                {
                    // 忽略，退回系统时间
                }
            }

            return DateTime.Now;
        }
    }

    public static TimeSpan TimeOfDay => Now.TimeOfDay;

    public static DayOfWeek DayOfWeek => Now.DayOfWeek;
}
