using System;
using System.Drawing;
using System.Windows.Forms;

namespace SecondDim
{
    internal static class AppIcon
    {
        static Icon icon;

        public static Icon Get()
        {
            if (icon == null)
            {
                try
                {
                    icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                }
                catch
                {
                    icon = null;
                }
                if (icon == null) icon = SystemIcons.Application;
            }
            return icon;
        }
    }
}
