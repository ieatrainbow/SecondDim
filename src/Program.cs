using System;
using System.Threading;
using System.Windows.Forms;

namespace SecondDim
{
    internal static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            bool startHidden = false;
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "--tray", StringComparison.OrdinalIgnoreCase)) startHidden = true;
            }

            // Один экземпляр на сеанс. Второй процесс только показывает окно первого.
            bool createdNew;
            using (Mutex mutex = new Mutex(true, "Local\\SecondDim", out createdNew))
            {
                if (!createdNew)
                {
                    try
                    {
                        EventWaitHandle ev = EventWaitHandle.OpenExisting("Local\\SecondDim.Show");
                        ev.Set();
                        ev.Close();
                    }
                    catch (Exception ex)
                    {
                        Log.Write("show event " + ex.Message);
                    }
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs e)
                {
                    HandleUnexpected(e.Exception);
                };
                AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e)
                {
                    HandleBackgroundException(e.ExceptionObject);
                };

                Settings.Migrate();
                Settings settings = Settings.Load();
                Loc.Set(settings.Language);

                if (settings.LoadFailed)
                {
                    MessageBox.Show(Loc.T("error.settings"), "SecondDim",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }

                bool hadLegacy = Autostart.RemoveLegacy();
                if (hadLegacy && !settings.Autostart)
                {
                    settings.Autostart = true;
                    settings.Save();
                }

                // Сверяем автозапуск с текущим путём к exe: файл мог переехать.
                if (!Autostart.Apply(settings.Autostart, settings.StartMinimized))
                {
                    Log.Write("autostart apply failed");
                    if (settings.Autostart)
                    {
                        settings.Autostart = false;
                        settings.Save();
                    }
                }

                try
                {
                    using (TrayContext context = new TrayContext(settings, startHidden))
                    {
                        Application.Run(context);
                    }
                }
                catch (Exception ex)
                {
                    Log.Write(ex);
                    MessageBox.Show(ex.Message, "SecondDim", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        static void HandleUnexpected(Exception ex)
        {
            if (ex != null) Log.Write(ex);
            try
            {
                MessageBox.Show(Loc.T("error.unexpected"), "SecondDim",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch (Exception messageEx)
            {
                Log.Write(messageEx);
            }
            try
            {
                Application.Exit();
            }
            catch (Exception exitEx)
            {
                Log.Write(exitEx);
            }
        }

        static void HandleBackgroundException(object error)
        {
            Exception ex = error as Exception;
            if (ex != null)
            {
                Log.Write(ex);
                return;
            }
            Log.Write("unhandled " + error);
        }
    }
}
