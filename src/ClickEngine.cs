using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace AutoClicker
{
    internal enum ClickButton
    {
        Left,
        Right,
        Middle
    }

    internal enum ClickResult
    {
        Completed,
        Stopped,
        Failed
    }

    /// <summary>
    /// Background worker that injects mouse clicks at a fixed screen position.
    /// The worker times each click with a Stopwatch so the configured interval
    /// does not drift, and stays responsive to Stop() even for long intervals.
    /// </summary>
    internal sealed class ClickEngine
    {
        private const int MinIntervalMs = 1;

        private readonly object _sync = new object();
        private Thread _thread;
        private volatile bool _cancel;
        private volatile bool _running;
        private int _done;
        private string _lastError;

        public event Action<ClickResult, int> Finished;

        public bool IsRunning
        {
            get { return _running; }
        }

        public int ClicksDone
        {
            get { return _done; }
        }

        public string LastError
        {
            get { return _lastError; }
        }

        public bool Start(int x, int y, int intervalMs, int totalClicks, ClickButton button, bool restoreCursor)
        {
            lock (_sync)
            {
                if (_running)
                {
                    return false;
                }

                _cancel = false;
                _running = true;
                _done = 0;
                _lastError = null;

                Thread t = new Thread(delegate() { Run(x, y, Math.Max(MinIntervalMs, intervalMs), totalClicks, button, restoreCursor); });
                t.IsBackground = true;
                t.Priority = ThreadPriority.AboveNormal;
                t.Name = "AutoClickerWorker";
                _thread = t;
                t.Start();
                return true;
            }
        }

        public void Stop()
        {
            _cancel = true;
            Thread t = _thread;
            if (t != null && t.IsAlive && t != Thread.CurrentThread)
            {
                t.Join(2000);
            }
        }

        private void Run(int x, int y, int intervalMs, int totalClicks, ClickButton button, bool restoreCursor)
        {
            Native.POINT original;
            Native.GetCursorPos(out original);

            Native.timeBeginPeriod(1);
            ClickResult result = ClickResult.Completed;
            try
            {
                Stopwatch clock = Stopwatch.StartNew();
                long nextTick = 0;
                while (true)
                {
                    if (_cancel)
                    {
                        result = ClickResult.Stopped;
                        break;
                    }

                    if (totalClicks > 0 && _done >= totalClicks)
                    {
                        result = ClickResult.Completed;
                        break;
                    }

                    if (!ClickAt(x, y, button))
                    {
                        _lastError = "SendInput 失败，错误码 " + Marshal.GetLastWin32Error();
                        result = ClickResult.Failed;
                        break;
                    }

                    _done++;
                    nextTick += intervalMs;
                    WaitUntil(clock, nextTick);
                }
            }
            catch (Exception ex)
            {
                _lastError = ex.Message;
                result = ClickResult.Failed;
            }
            finally
            {
                if (restoreCursor)
                {
                    // Give the final click a moment to be consumed before moving the pointer back.
                    Thread.Sleep(15);
                    Native.SetCursorPos(original.X, original.Y);
                }

                Native.timeEndPeriod(1);
                _running = false;
                OnFinished(result, _done);
            }
        }

        private void WaitUntil(Stopwatch clock, long targetMs)
        {
            while (!_cancel)
            {
                long remaining = targetMs - clock.ElapsedMilliseconds;
                if (remaining <= 0)
                {
                    return;
                }

                if (remaining > 4)
                {
                    Thread.Sleep((int)Math.Min(remaining - 2, 10));
                }
                else
                {
                    Thread.SpinWait(400);
                }
            }
        }

        private static bool ClickAt(int x, int y, ClickButton button)
        {
            int vx = Native.GetSystemMetrics(Native.SM_XVIRTUALSCREEN);
            int vy = Native.GetSystemMetrics(Native.SM_YVIRTUALSCREEN);
            int vw = Native.GetSystemMetrics(Native.SM_CXVIRTUALSCREEN);
            int vh = Native.GetSystemMetrics(Native.SM_CYVIRTUALSCREEN);

            int nx = Normalize(x, vx, vw);
            int ny = Normalize(y, vy, vh);

            uint down;
            uint up;
            switch (button)
            {
                case ClickButton.Right:
                    down = Native.MOUSEEVENTF_RIGHTDOWN;
                    up = Native.MOUSEEVENTF_RIGHTUP;
                    break;
                case ClickButton.Middle:
                    down = Native.MOUSEEVENTF_MIDDLEDOWN;
                    up = Native.MOUSEEVENTF_MIDDLEUP;
                    break;
                default:
                    down = Native.MOUSEEVENTF_LEFTDOWN;
                    up = Native.MOUSEEVENTF_LEFTUP;
                    break;
            }

            Native.INPUT[] inputs = new Native.INPUT[3];

            inputs[0].type = Native.INPUT_MOUSE;
            inputs[0].mi.dx = nx;
            inputs[0].mi.dy = ny;
            inputs[0].mi.dwFlags = Native.MOUSEEVENTF_MOVE | Native.MOUSEEVENTF_ABSOLUTE | Native.MOUSEEVENTF_VIRTUALDESK;

            inputs[1].type = Native.INPUT_MOUSE;
            inputs[1].mi.dx = nx;
            inputs[1].mi.dy = ny;
            inputs[1].mi.dwFlags = down;

            inputs[2].type = Native.INPUT_MOUSE;
            inputs[2].mi.dx = nx;
            inputs[2].mi.dy = ny;
            inputs[2].mi.dwFlags = up;

            uint sent = Native.SendInput(3, inputs, Marshal.SizeOf(typeof(Native.INPUT)));
            return sent == 3;
        }

        private static int Normalize(int value, int origin, int size)
        {
            if (size <= 1)
            {
                return 0;
            }

            double scaled = (value - origin) * 65535.0 / (size - 1);
            return (int)Math.Round(scaled, MidpointRounding.AwayFromZero);
        }

        private void OnFinished(ClickResult result, int clicks)
        {
            Action<ClickResult, int> handler = Finished;
            if (handler != null)
            {
                try
                {
                    handler(result, clicks);
                }
                catch
                {
                    // Never let a UI callback break the worker thread.
                }
            }
        }
    }
}
