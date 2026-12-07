using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace AutoClicker
{
    /// <summary>Visible target window used to prove injected clicks really arrive.</summary>
    internal sealed class ClickTargetForm : Form
    {
        private readonly Font _titleFont = new Font("Microsoft YaHei UI", 11F, FontStyle.Regular);
        private readonly Font _countFont = new Font("Microsoft YaHei UI", 20F, FontStyle.Bold);
        private int _clicks;

        public int Clicks
        {
            get { return _clicks; }
        }

        public ClickTargetForm(int x, int y)
        {
            Text = "AutoClicker 点击测试目标";
            StartPosition = FormStartPosition.Manual;
            Location = new Point(x, y);
            ClientSize = new Size(360, 220);
            BackColor = Color.White;
            TopMost = true;
            FormBorderStyle = FormBorderStyle.FixedToolWindow;
            ShowInTaskbar = false;
            DoubleBuffered = true;
            Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Regular, GraphicsUnit.Point);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            // Count before raising the event so listeners (target.log) see the new total.
            if (e.Button == MouseButtons.Left)
            {
                _clicks++;
                Invalidate();
            }
            base.OnMouseDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.Clear(Color.White);
            using (Pen border = new Pen(Color.FromArgb(37, 99, 235), 3))
            {
                e.Graphics.DrawRectangle(border, 1, 1, ClientSize.Width - 3, ClientSize.Height - 3);
            }

            string title = "点击测试目标";
            string count = "收到点击：" + _clicks + " 次";
            TextRenderer.DrawText(e.Graphics, title, _titleFont, new Rectangle(0, 34, ClientSize.Width, 30), Color.FromArgb(100, 116, 139), TextFormatFlags.HorizontalCenter);
            TextRenderer.DrawText(e.Graphics, count, _countFont, new Rectangle(0, 80, ClientSize.Width, 60), Color.FromArgb(15, 23, 42), TextFormatFlags.HorizontalCenter);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _titleFont.Dispose();
                _countFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    /// <summary>--target: keeps the click target open and mirrors the count into target.log.</summary>
    internal static class TargetHost
    {
        public static int Run()
        {
            string logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "target.log");
            ClickTargetForm target = new ClickTargetForm(2100, 300);
            target.MouseDown += delegate { WriteCount(logPath, target.Clicks); };
            target.FormClosed += delegate { WriteCount(logPath, target.Clicks); };
            WriteCount(logPath, 0);
            Application.Run(target);
            return 0;
        }

        private static void WriteCount(string path, int clicks)
        {
            try
            {
                File.WriteAllText(path, clicks.ToString());
            }
            catch
            {
            }
        }
    }

    /// <summary>
    /// --selftest: shows the target window, injects a fixed number of clicks at its centre,
    /// then verifies that the target received exactly that number and that Stop() works.
    /// </summary>
    internal static class SelfTest
    {
        public static int Run()
        {
            try
            {
                Native.AttachConsole(0xFFFFFFFF);
            }
            catch
            {
            }

            SelfTestRunner runner = new SelfTestRunner();
            return runner.Execute();
        }
    }

    internal sealed class SelfTestRunner
    {
        private readonly List<string> _lines = new List<string>();
        private ClickTargetForm _target;
        private ClickEngine _engine;
        private int _phase;
        private int _exitCode = 1;
        private int _phase1Clicks;
        private int _phase2Baseline;
        private int _phase2Delta;
        private bool _phase1Ok;
        private bool _phase2Ok;
        private ClickResult _lastResult;

        public int Execute()
        {
            _target = new ClickTargetForm(320, 220);
            _engine = new ClickEngine();
            _engine.Finished += OnEngineFinished;
            _target.Shown += delegate { Schedule(Phase1, 500); };
            Application.Run(_target);
            return _exitCode;
        }

        private void Phase1()
        {
            _phase = 1;
            Point point = _target.PointToScreen(new Point(_target.ClientSize.Width / 2, _target.ClientSize.Height / 2));
            _lines.Add(string.Format("目标窗口位置：{0},{1}  尺寸 {2}x{3}", _target.Location.X, _target.Location.Y, _target.ClientSize.Width, _target.ClientSize.Height));
            _lines.Add(string.Format("测试点击点：{0},{1}", point.X, point.Y));
            _lines.Add("阶段 1：发送 8 次左键点击，间隔 40ms");
            _engine.Start(point.X, point.Y, 40, 8, ClickButton.Left, true);
        }

        private void Phase2()
        {
            _phase = 2;
            _phase2Baseline = _target.Clicks;
            Point point = _target.PointToScreen(new Point(_target.ClientSize.Width / 2, _target.ClientSize.Height / 2));
            _lines.Add("阶段 2：无限模式运行 400ms 后调用 Stop()");
            _engine.Start(point.X, point.Y, 25, 0, ClickButton.Left, true);
            Schedule(delegate { _engine.Stop(); }, 400);
        }

        private void OnEngineFinished(ClickResult result, int clicks)
        {
            _lastResult = result;
            try
            {
                _target.BeginInvoke(new Action(delegate { OnPhaseFinished(result, clicks); }));
            }
            catch (InvalidOperationException)
            {
                Finish();
            }
        }

        private void OnPhaseFinished(ClickResult result, int clicks)
        {
            if (_phase == 1)
            {
                _phase1Clicks = _target.Clicks;
                _phase1Ok = result == ClickResult.Completed && clicks == 8 && _phase1Clicks == 8;
                _lines.Add(string.Format("阶段 1 结果：{0}，引擎计数 {1}，目标窗口计数 {2} -> {3}",
                    result, clicks, _phase1Clicks, _phase1Ok ? "PASS" : "FAIL"));
                Schedule(Phase2, 250);
                return;
            }

            if (_phase == 2)
            {
                _phase2Delta = _target.Clicks - _phase2Baseline;
                _lines.Add(string.Format("阶段 2 停止结果：{0}，停止前新增点击 {1}", result, _phase2Delta));
                Schedule(VerifyStopped, 350);
            }
        }

        private void VerifyStopped()
        {
            int before = _target.Clicks;
            Schedule(delegate
            {
                int after = _target.Clicks;
                _phase2Ok = _lastResult == ClickResult.Stopped && _phase2Delta >= 5 && after == before;
                _lines.Add(string.Format("阶段 2 结果：停止后计数保持 {0}（{1}）-> {2}", after, after == before ? "稳定" : "仍在增长", _phase2Ok ? "PASS" : "FAIL"));
                Finish();
            }, 350);
        }

        private void Finish()
        {
            bool pass = _phase1Ok && _phase2Ok;
            _exitCode = pass ? 0 : 1;
            _lines.Add(pass ? "SELFTEST PASS" : "SELFTEST FAIL");

            try
            {
                File.WriteAllLines(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "selftest.log"), _lines.ToArray(), Encoding.UTF8);
            }
            catch
            {
            }

            try
            {
                Console.WriteLine(string.Join(Environment.NewLine, _lines.ToArray()));
            }
            catch
            {
            }

            if (_target != null && !_target.IsDisposed)
            {
                _target.Close();
            }
        }

        private void Schedule(Action action, int delayMs)
        {
            Timer timer = new Timer();
            timer.Interval = delayMs;
            timer.Tick += delegate
            {
                timer.Stop();
                timer.Dispose();
                if (!_target.IsDisposed)
                {
                    action();
                }
            };
            timer.Start();
        }
    }
}
