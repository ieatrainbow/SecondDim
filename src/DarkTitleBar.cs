using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SecondDim
{
    internal static class DarkTitleBar
    {
        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        public static void Enable(Form form)
        {
            try
            {
                int enabled = 1;
                // 20 — тёмный заголовок в Windows 11, 19 — в Windows 10 1903+.
                if (DwmSetWindowAttribute(form.Handle, 20, ref enabled, sizeof(int)) != 0)
                {
                    DwmSetWindowAttribute(form.Handle, 19, ref enabled, sizeof(int));
                }
            }
            catch (Exception ex)
            {
                Log.Write("dark title bar " + ex.Message);
            }
        }
    }
}
