namespace OrbitSchedule.Services;

/// <summary>CSS 同款 cubic-bezier 缓动（允许 y 超过 1 形成克制的回弹）。</summary>
public readonly struct CubicBezier
{
    private readonly double _x1, _y1, _x2, _y2;

    public CubicBezier(double x1, double y1, double x2, double y2)
    {
        _x1 = x1;
        _y1 = y1;
        _x2 = x2;
        _y2 = y2;
    }

    /// <summary>秒数滚动：cubic-bezier(.22,1.28,.38,1)，约 5% 轻回弹。</summary>
    public static readonly CubicBezier Roll = new(0.22, 1.28, 0.38, 1.0);

    /// <summary>课程卡小标题入场：cubic-bezier(.2,1.4,.4,1)。</summary>
    public static readonly CubicBezier OutSoft = new(0.2, 1.4, 0.4, 1.0);

    /// <summary>课程卡标题入场：cubic-bezier(.2,1.5,.36,1)。</summary>
    public static readonly CubicBezier OutStrong = new(0.2, 1.5, 0.36, 1.0);

    /// <summary>课程卡信息行入场：cubic-bezier(.2,1.3,.4,1)。</summary>
    public static readonly CubicBezier OutMid = new(0.2, 1.3, 0.4, 1.0);

    /// <summary>淡入淡出：ease。</summary>
    public static readonly CubicBezier EaseInOut = new(0.25, 0.1, 0.25, 1.0);

    public double Ease(double t)
    {
        if (t <= 0)
        {
            return 0;
        }

        if (t >= 1)
        {
            return 1;
        }

        // x(u) 单调递增，二分求 u 使 x(u) = t
        double lo = 0, hi = 1, u = t;
        for (var i = 0; i < 20; i++)
        {
            u = (lo + hi) * 0.5;
            if (SampleX(u) < t)
            {
                lo = u;
            }
            else
            {
                hi = u;
            }
        }

        return SampleY(u);
    }

    private double SampleX(double u)
    {
        var v = 1 - u;
        return 3 * v * v * u * _x1 + 3 * v * u * u * _x2 + u * u * u;
    }

    private double SampleY(double u)
    {
        var v = 1 - u;
        return 3 * v * v * u * _y1 + 3 * v * u * u * _y2 + u * u * u;
    }
}
