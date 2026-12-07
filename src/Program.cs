using System;
using System.Windows.Forms;

namespace AutoClicker
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            Native.EnableDpiAwareness();

            bool selfTest = false;
            bool target = false;
            foreach (string arg in args)
            {
                if (string.Equals(arg, "--selftest", StringComparison.OrdinalIgnoreCase))
                {
                    selfTest = true;
                }
                else if (string.Equals(arg, "--target", StringComparison.OrdinalIgnoreCase))
                {
                    target = true;
                }
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            if (selfTest)
            {
                return SelfTest.Run();
            }

            if (target)
            {
                return TargetHost.Run();
            }

            Application.Run(new MainForm());
            return 0;
        }
    }
}
