using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;

namespace OrbitSchedule.Services;

/// <summary>
/// 按显示器刷新节拍驱动动画：<see cref="TopLevel.RequestAnimationFrame"/> 与合成器同频，
/// 避免 DispatcherTimer 的固定间隔抖动与低帧节拍；帧率上限由设置中的「动画帧率」统一控制。
/// </summary>
public sealed class OrbitFrameTicker
{
    private TopLevel? _top;
    private Action? _onFrame;
    private bool _running;
    private int _generation;
    private double _lastCallbackMs;
    private double _tickMs = 16.7;

    public bool IsRunning => _running;

    /// <summary>当前显示器 vsync 间隔（毫秒，指数平滑）。</summary>
    public double TickMs => _tickMs;

    /// <summary>
    /// 按目标帧率做相位累加节流：60Hz 屏上「60fps」每拍都画、「30fps」隔一拍画一次、
    /// 「15fps」每四拍画一次；高刷屏上自动在相邻拍之间交替，长期平均严格贴近目标帧率且不抖动。
    /// </summary>
    public bool ShouldPaint(double nowMs, int frameCap, ref double nextPaintMs)
    {
        var target = 1000.0 / Math.Clamp(frameCap <= 0 ? 120 : frameCap, 1, 240);
        // 屏幕刷新率与目标档位基本一致（相差 8% 内）时逐拍输出，避免相位滑步造成偶发双倍间隔
        if (_tickMs >= target * 0.93 && _tickMs <= target * 1.08)
        {
            nextPaintMs = nowMs;
            return true;
        }

        var early = Math.Min(target * 0.25, _tickMs * 0.5);
        if (nextPaintMs <= 0)
        {
            nextPaintMs = nowMs;
        }

        if (nowMs + early < nextPaintMs)
        {
            return false;
        }

        nextPaintMs += target;
        if (nextPaintMs < nowMs - target * 0.5)
        {
            nextPaintMs = nowMs + target;
        }

        return true;
    }

    /// <summary>绑定到控件所在的顶层窗口；未挂到可视树时安全返回。</summary>
    public void Attach(Visual visual)
    {
        try
        {
            _top = TopLevel.GetTopLevel(visual);
        }
        catch
        {
            _top = null;
        }
    }

    public void Start(Action onFrame)
    {
        _onFrame = onFrame;
        if (_running || _top == null)
        {
            return;
        }

        _running = true;
        _lastCallbackMs = 0;
        Schedule(++_generation);
    }

    public void Stop()
    {
        _running = false;
        _generation++;
    }

    public void Detach()
    {
        Stop();
        _top = null;
        _onFrame = null;
    }

    private void Schedule(int generation)
    {
        var top = _top;
        if (top == null)
        {
            _running = false;
            return;
        }

        try
        {
            top.RequestAnimationFrame(_ => OnFrame(generation));
        }
        catch
        {
            _running = false;
        }
    }

    private void OnFrame(int generation)
    {
        if (!_running || generation != _generation)
        {
            return;
        }

        try
        {
            var now = NowMs();
            if (_lastCallbackMs > 0)
            {
                var dt = now - _lastCallbackMs;
                if (dt is > 2 and < 100)
                {
                    _tickMs += (dt - _tickMs) * 0.08;
                }
            }

            _lastCallbackMs = now;
            _onFrame?.Invoke();
        }
        catch
        {
            // 单帧绘制异常不能影响宿主
        }

        if (_running && generation == _generation)
        {
            Schedule(generation);
        }
    }

    /// <summary>单调高精度毫秒时钟（不受系统校时影响）。</summary>
    public static double NowMs() => Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency;
}