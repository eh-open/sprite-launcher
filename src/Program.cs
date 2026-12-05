using System;
using System.Threading;
using System.Windows.Forms;

namespace SpriteLauncher
{
    internal static class Program
    {
        [STAThread]
        public static void Main()
        {
            bool first;
            using (var instance = new Mutex(true, @"Local\SpriteLauncher.Profiles", out first))
            {
                if (!first)
                {
                    MessageBox.Show("sprite-launcher 已经打开。", "sprite-launcher");
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new PetForm());
            }
        }
    }
}
