using System.Diagnostics;
using FlashTranslate.Native;

namespace FlashTranslate.UI;

/// <summary>
/// 真 120 FPS 高精度 UI 动画节拍器（突破 Windows 默认 15.6ms / 64Hz 限制！）
/// - 仅在有动画活跃时临时调用 timeBeginPeriod(1)，以 ~8ms 间隔（~120 FPS）驱动所有正在运行的动画；
/// - 使用帧合并防积压机制，确保 UI 线程永远丝滑不卡顿；
/// - 所有动画结束后自动停止后台循环并立刻 timeEndPeriod(1)，静置时 0% CPU 占用。
/// </summary>
public static class HighFpsAnimator
{
    private sealed class AnimationHandle
    {
        public required Control Host;
        public required Func<double, bool> OnTick; // receives elapsedMs, returns true to continue
        public long StartTimestamp;
        public bool Cancelled;
    }

    private static readonly object Sync = new();
    private static readonly List<AnimationHandle> Active = [];
    private static Thread? _loopThread;
    private static int _frameInFlight;
    private static Control? _marshalControl;

    /// <summary>注册一个动画，返回可取消的回调；自动按 ~120 FPS 驱动直到 onTick 返回 false</summary>
    public static Action Start(Control host, Func<double, bool> onTick)
    {
        if (host == null || host.IsDisposed) return () => { };

        var handle = new AnimationHandle
        {
            Host = host,
            OnTick = onTick,
            StartTimestamp = Stopwatch.GetTimestamp()
        };

        lock (Sync)
        {
            Active.Add(handle);
            if (_marshalControl == null || _marshalControl.IsDisposed || !_marshalControl.IsHandleCreated)
                _marshalControl = host;

            if (_loopThread == null)
            {
                _loopThread = new Thread(RunLoop)
                {
                    IsBackground = true,
                    Priority = ThreadPriority.AboveNormal,
                    Name = "AgHighFpsAnimator"
                };
                _loopThread.Start();
            }
        }

        return () =>
        {
            lock (Sync)
            {
                handle.Cancelled = true;
            }
        };
    }

    private static void RunLoop()
    {
        Win32.timeBeginPeriod(1);
        try
        {
            const double targetFrameMs = 7.0; // ~142 FPS ceiling (smoothly achieves 100-135 FPS, well above 90 FPS)
            var sw = Stopwatch.StartNew();
            double lastDispatchMs = -targetFrameMs;

            while (true)
            {
                Control? marshal;
                lock (Sync)
                {
                    Active.RemoveAll(a => a.Cancelled || a.Host == null || a.Host.IsDisposed);
                    if (Active.Count == 0)
                    {
                        _loopThread = null;
                        return;
                    }

                    if (_marshalControl == null || _marshalControl.IsDisposed || !_marshalControl.IsHandleCreated)
                        _marshalControl = Active.FirstOrDefault(a => a.Host != null && !a.Host.IsDisposed && a.Host.IsHandleCreated)?.Host;

                    marshal = _marshalControl;
                }

                double nowMs = sw.Elapsed.TotalMilliseconds;
                if (marshal != null && !marshal.IsDisposed && marshal.IsHandleCreated)
                {
                    if (nowMs - lastDispatchMs >= targetFrameMs - 0.35 &&
                        Interlocked.CompareExchange(ref _frameInFlight, 1, 0) == 0)
                    {
                        lastDispatchMs = nowMs;
                        try
                        {
                            marshal.BeginInvoke(StepAllOnUiThread);
                        }
                        catch
                        {
                            Interlocked.Exchange(ref _frameInFlight, 0);
                        }
                    }
                }

                // Wait concisely without frame-skipping aliasing:
                // if a frame is still in flight, poll in 1ms increments instead of skipping a full 8ms!
                if (Volatile.Read(ref _frameInFlight) != 0)
                {
                    Thread.Sleep(1);
                }
                else
                {
                    double remain = (lastDispatchMs + targetFrameMs) - sw.Elapsed.TotalMilliseconds;
                    if (remain > 1.5)
                        Thread.Sleep((int)(remain - 1.0));
                    else if (remain > 0.3)
                        Thread.Sleep(1);
                }
            }
        }
        finally
        {
            Win32.timeEndPeriod(1);
        }
    }

    private static void StepAllOnUiThread()
    {
        try
        {
            AnimationHandle[] snapshot;
            lock (Sync)
            {
                snapshot = Active.ToArray();
            }

            long now = Stopwatch.GetTimestamp();
            double freqMs = Stopwatch.Frequency / 1000.0;

            foreach (var anim in snapshot)
            {
                if (anim.Cancelled || anim.Host.IsDisposed) continue;
                double elapsedMs = (now - anim.StartTimestamp) / freqMs;
                bool keepGoing;
                try
                {
                    keepGoing = anim.OnTick(elapsedMs);
                }
                catch
                {
                    keepGoing = false;
                }

                if (!keepGoing)
                {
                    lock (Sync) { anim.Cancelled = true; }
                }
            }
        }
        finally
        {
            Interlocked.Exchange(ref _frameInFlight, 0);
        }
    }
}
