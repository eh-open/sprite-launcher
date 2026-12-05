using System;
using System.Threading;
using System.Windows.Forms;

namespace ResolutionLauncher
{
    internal static class Program
    {
        [STAThread]
        public static void Main()
        {
            bool first;
            using (var instance = new Mutex(true, @"Local\ResolutionLauncher.Profiles", out first))
            {
                if (!first)
                {
                    MessageBox.Show("游戏窗口启动器已经打开。", "游戏窗口启动器");
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new PetForm());
            }
        }
    }
}
