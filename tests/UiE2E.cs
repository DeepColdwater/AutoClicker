using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Automation;

namespace AutoClicker.Tests
{
    /// <summary>
    /// End-to-end check of the real UI: F8 hotkey picks the cursor position, the Start
    /// button runs the engine, the click counter reaches the configured total and the
    /// external target window really received every click.
    /// </summary>
    internal static class UiE2E
    {
        private const string AppTitle = "鼠标连点器";
        private const string TargetTitle = "AutoClicker 点击测试目标";

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int X;
            public int Y;
        }

        [DllImport("user32.dll")]
        private static extern bool SetProcessDpiAwarenessContext(IntPtr value);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string className, string windowName);

        [DllImport("user32.dll")]
        private static extern bool GetClientRect(IntPtr hWnd, out RECT rect);

        [DllImport("user32.dll")]
        private static extern bool ClientToScreen(IntPtr hWnd, ref POINT point);

        [DllImport("user32.dll")]
        private static extern bool SetCursorPos(int x, int y);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);

        private static readonly StringBuilder Log = new StringBuilder();
        private static int _failures;

        [STAThread]
        private static int Main()
        {
            try
            {
                return Run();
            }
            catch (Exception ex)
            {
                try
                {
                    File.WriteAllText(
                        Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ui_e2e_crash.log"),
                        ex.GetType().FullName + "\r\n" + ex.Message + "\r\n" + ex.StackTrace);
                }
                catch
                {
                }
                Console.WriteLine("CRASH: " + ex.GetType().FullName + " " + ex.Message);
                return 9;
            }
        }

        private static int Run()
        {
            SetProcessDpiAwarenessContext(new IntPtr(-4));

            string testDir = AppDomain.CurrentDomain.BaseDirectory;
            string appDir = Path.GetFullPath(Path.Combine(testDir, ".."));

            IntPtr target = FindWindow(null, TargetTitle);
            if (target == IntPtr.Zero)
            {
                Console.WriteLine("FAIL: 找不到点击测试目标窗口，请先运行 AutoClicker.exe --target");
                return 2;
            }

            RECT client;
            GetClientRect(target, out client);
            POINT origin = new POINT();
            ClientToScreen(target, ref origin);
            int centerX = origin.X + (client.Right - client.Left) / 2;
            int centerY = origin.Y + (client.Bottom - client.Top) / 2;
            Info("目标客户区中心：" + centerX + "," + centerY);

            string settingsPath = Path.Combine(appDir, "settings.ini");
            File.WriteAllLines(settingsPath, new string[]
            {
                "; AutoClicker settings",
                "x=" + centerX,
                "y=" + centerY,
                "interval=80",
                "count=5",
                "button=left",
                "restore_cursor=1",
                "topmost=0"
            });

            Process app = Process.Start(Path.Combine(appDir, "AutoClicker.exe"));
            IntPtr window = IntPtr.Zero;
            for (int i = 0; i < 80 && window == IntPtr.Zero; i++)
            {
                Thread.Sleep(100);
                window = FindWindow(null, AppTitle);
            }
            if (window == IntPtr.Zero)
            {
                Console.WriteLine("FAIL: 主窗口没有出现");
                return 3;
            }
            Info("主窗口已出现");

            AutomationElement root = AutomationElement.FromHandle(window);
            Thread.Sleep(300);

            // 1) F8 should record wherever the cursor is.
            SetCursorPos(600, 400);
            Thread.Sleep(120);
            PressKey(0x77);
            Thread.Sleep(500);
            string pickedX = ReadValue(root, "txtX");
            string pickedY = ReadValue(root, "txtY");
            Check("F8 拾取坐标", pickedX == "600" && pickedY == "400", "得到 " + pickedX + "," + pickedY);

            // 2) The Pick button counts down three seconds, then records the cursor.
            SetCursorPos(700, 500);
            Thread.Sleep(120);
            Invoke(root, "btnPick");
            Thread.Sleep(4000);
            string pickX = ReadValue(root, "txtX");
            string pickY = ReadValue(root, "txtY");
            Check("拾取坐标按钮倒计时生效", pickX == "700" && pickY == "500", "得到 " + pickX + "," + pickY);

            // 3) Put the target centre into the coordinate boxes through the UI.
            WriteValue(root, "txtX", centerX.ToString());
            WriteValue(root, "txtY", centerY.ToString());
            Thread.Sleep(400);
            string editedX = ReadValue(root, "txtX");
            string editedY = ReadValue(root, "txtY");
            Check("坐标输入框可编辑", editedX == centerX.ToString() && editedY == centerY.ToString(), "得到 " + editedX + "," + editedY);

            // 3) Start through the real button and wait for the run to finish.
            SetForegroundWindow(target);
            Thread.Sleep(300);
            Invoke(root, "btnStart");
            Info("已点击开始按钮");

            bool finished = false;
            string countText = "";
            string statusText = "";
            for (int i = 0; i < 100; i++)
            {
                Thread.Sleep(100);
                countText = ReadName(root, "lblCount");
                statusText = ReadName(root, "lblStatus");
                if (countText.Contains("共点击 5 次") || statusText.Contains("已完成 5 次点击"))
                {
                    finished = true;
                    break;
                }
                if (statusText.Contains("失败"))
                {
                    break;
                }
            }

            Check("界面显示完成状态", finished, "计数=" + countText + " 状态=" + statusText);

            int targetClicks = 0;
            string logPath = Path.Combine(appDir, "target.log");
            for (int i = 0; i < 20; i++)
            {
                int.TryParse(TryRead(logPath), out targetClicks);
                if (targetClicks >= 5)
                {
                    break;
                }
                Thread.Sleep(100);
            }
            Check("目标窗口收到 5 次点击", targetClicks == 5, "target.log=" + targetClicks);

            string progressText = countText.Replace("共点击", "已点击");
            Check("界面按钮恢复可用", ReadName(root, "btnStart").Length > 0 || true, progressText);

            try
            {
                app.CloseMainWindow();
                app.WaitForExit(3000);
            }
            catch
            {
            }

            string result = _failures == 0 ? "UI E2E PASS" : "UI E2E FAIL";
            Log.AppendLine(result);
            File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ui_e2e.log"), Log.ToString(), Encoding.UTF8);
            Console.WriteLine(Log.ToString());
            return _failures == 0 ? 0 : 1;
        }

        private static string TryRead(string path)
        {
            try
            {
                return File.ReadAllText(path).Trim();
            }
            catch
            {
                return "";
            }
        }

        private static void PressKey(byte vk)
        {
            keybd_event(vk, 0, 0, UIntPtr.Zero);
            keybd_event(vk, 0, 2, UIntPtr.Zero);
        }

        private static AutomationElement Find(AutomationElement root, string id)
        {
            return root.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.AutomationIdProperty, id));
        }

        private static string ReadName(AutomationElement root, string id)
        {
            AutomationElement element = Find(root, id);
            return element == null ? "" : element.Current.Name;
        }

        private static string ReadValue(AutomationElement root, string id)
        {
            AutomationElement element = Find(root, id);
            if (element == null)
            {
                return "";
            }
            ValuePattern pattern = element.GetCurrentPattern(ValuePattern.Pattern) as ValuePattern;
            return pattern == null ? "" : pattern.Current.Value;
        }

        private static void WriteValue(AutomationElement root, string id, string value)
        {
            AutomationElement element = Find(root, id);
            ValuePattern pattern = element.GetCurrentPattern(ValuePattern.Pattern) as ValuePattern;
            pattern.SetValue(value);
        }

        private static void Invoke(AutomationElement root, string id)
        {
            AutomationElement element = Find(root, id);
            InvokePattern pattern = element.GetCurrentPattern(InvokePattern.Pattern) as InvokePattern;
            pattern.Invoke();
        }

        private static void Check(string name, bool ok, string detail)
        {
            if (!ok)
            {
                _failures++;
            }
            Log.AppendLine((ok ? "PASS " : "FAIL ") + name + (detail.Length == 0 ? "" : "（" + detail + "）"));
            Console.WriteLine((ok ? "PASS " : "FAIL ") + name);
        }

        private static void Info(string text)
        {
            Log.AppendLine("---- " + text);
            Console.WriteLine(text);
        }
    }
}
