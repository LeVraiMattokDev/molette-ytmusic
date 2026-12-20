using System;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MoletteYTMusic
{
    sealed class TrayApp : ApplicationContext
    {
        const string TargetProcess = "youtube-music-desktop-app";
        static readonly int[] StepChoices = { 2, 5, 10 };

        readonly Settings settings = Settings.Load();
        readonly AppVolume volume = new AppVolume(TargetProcess);
        readonly VolumeOverlay overlay = new VolumeOverlay();
        readonly NotifyIcon tray = new NotifyIcon();
        readonly Native.HookProc hookProc;
        readonly IntPtr hook;
        bool swallowKeyUp;

        public TrayApp()
        {
            hookProc = OnKey;
            hook = Native.SetWindowsHookEx(Native.WH_KEYBOARD_LL, hookProc, Native.GetModuleHandle(null), 0);
            if (hook == IntPtr.Zero)
            {
                MessageBox.Show("Impossible d'intercepter la molette (erreur " + Marshal.GetLastWin32Error() + ").",
                    "Molette YouTube Music", MessageBoxButtons.OK, MessageBoxIcon.Error);
                Environment.Exit(1);
            }

            if (settings.FirstRun)
            {
                Settings.StartWithWindows = true;
                settings.Save();
            }

            // Force la création du handle pour pouvoir y poster depuis le thread audio.
            IntPtr unused = overlay.Handle;
            volume.LevelChanged += level =>
            {
                if (settings.ShowOverlay) overlay.BeginInvoke((Action)(() => overlay.ShowLevel(level)));
            };

            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("icon.ico"))
                tray.Icon = new Icon(stream, SystemInformation.SmallIconSize);
            tray.ContextMenuStrip = BuildMenu();
            tray.Visible = true;
            UpdateTooltip();
        }

        IntPtr OnKey(int code, IntPtr wParam, IntPtr lParam)
        {
            if (code >= 0)
            {
                int vk = Marshal.ReadInt32(lParam);
                if (vk == Native.VK_VOLUME_UP || vk == Native.VK_VOLUME_DOWN)
                {
                    int message = wParam.ToInt32();
                    if (message == Native.WM_KEYDOWN || message == Native.WM_SYSKEYDOWN)
                    {
                        swallowKeyUp = volume.Available;
                        if (swallowKeyUp)
                        {
                            float step = settings.StepPercent / 100f;
                            volume.Nudge(vk == Native.VK_VOLUME_UP ? step : -step);
                            return (IntPtr)1;
                        }
                    }
                    else if ((message == Native.WM_KEYUP || message == Native.WM_SYSKEYUP) && swallowKeyUp)
                    {
                        return (IntPtr)1;
                    }
                }
            }
            return Native.CallNextHookEx(hook, code, wParam, lParam);
        }

        ContextMenuStrip BuildMenu()
        {
            var menu = new ContextMenuStrip();

            var title = new ToolStripMenuItem("Molette YouTube Music") { Enabled = false };
            menu.Items.Add(title);
            menu.Items.Add(new ToolStripSeparator());

            var stepMenu = new ToolStripMenuItem("Volume par cran");
            foreach (int choice in StepChoices)
            {
                int percent = choice;
                var item = new ToolStripMenuItem(percent + " %");
                item.Click += delegate
                {
                    settings.StepPercent = percent;
                    settings.Save();
                    UpdateTooltip();
                };
                stepMenu.DropDownItems.Add(item);
            }
            stepMenu.DropDownOpening += delegate
            {
                foreach (ToolStripMenuItem item in stepMenu.DropDownItems)
                    item.Checked = item.Text == settings.StepPercent + " %";
            };
            menu.Items.Add(stepMenu);

            var overlayItem = new ToolStripMenuItem("Afficher le volume à l'écran") { CheckOnClick = true };
            overlayItem.Click += delegate
            {
                settings.ShowOverlay = overlayItem.Checked;
                settings.Save();
            };
            menu.Items.Add(overlayItem);

            var startupItem = new ToolStripMenuItem("Lancer au démarrage de Windows") { CheckOnClick = true };
            startupItem.Click += delegate { Settings.StartWithWindows = startupItem.Checked; };
            menu.Items.Add(startupItem);

            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Quitter", null, delegate { ExitThread(); });

            menu.Opening += delegate
            {
                overlayItem.Checked = settings.ShowOverlay;
                startupItem.Checked = Settings.StartWithWindows;
            };
            return menu;
        }

        void UpdateTooltip()
        {
            tray.Text = "Molette YouTube Music (" + settings.StepPercent + " % par cran)";
        }

        protected override void ExitThreadCore()
        {
            if (hook != IntPtr.Zero) Native.UnhookWindowsHookEx(hook);
            tray.Visible = false;
            tray.Dispose();
            volume.Dispose();
            overlay.Dispose();
            base.ExitThreadCore();
        }
    }
}
