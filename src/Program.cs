using System;
using System.Threading;
using System.Windows.Forms;

namespace MoletteYTMusic
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            bool firstInstance;
            using (new Mutex(true, @"Local\MoletteYTMusic", out firstInstance))
            {
                if (!firstInstance) return;
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new TrayApp());
            }
        }
    }
}
