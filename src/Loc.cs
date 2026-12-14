using System.Collections.Generic;

namespace SecondDim
{
    internal static class Loc
    {
        static string lang = "ru";

        public static string Language
        {
            get { return lang; }
        }

        public static void Set(string value)
        {
            lang = value == "en" ? "en" : "ru";
        }

        public static string T(string key)
        {
            Dictionary<string, string> source = lang == "en" ? En : Ru;
            string value;
            if (source.TryGetValue(key, out value)) return value;
            return key;
        }

        static readonly Dictionary<string, string> Ru = new Dictionary<string, string>
        {
            { "app.title", "Затемнение второго монитора" },
            { "monitor.label", "Монитор" },
            { "monitor.refresh", "Обновить список мониторов" },
            { "monitor.primary", "основной" },
            { "base.label", "Исходная яркость" },
            { "dim.label", "Яркость затемнения" },
            { "idle.label", "Простой, сек" },
            { "autostart.check", "Запускать при входе в Windows" },
            { "startmin.check", "Запускать свёрнутым в трей" },
            { "lang.to.en", "Переключить на английский" },
            { "lang.to.ru", "Переключить на русский" },
            { "test.button", "Проверить затемнение" },
            { "pause.button", "Пауза" },
            { "resume.button", "Продолжить" },
            { "hide.button", "Свернуть в трей" },
            { "state.normal", "Обычная яркость" },
            { "state.dimmed", "Затемнено" },
            { "state.paused", "Пауза" },
            { "state.nomonitor", "Монитор не найден" },
            { "state.brightness", "Текущая яркость: {0}%" },
            { "state.brightness.unknown", "Текущая яркость: нет данных" },
            { "tray.open", "Открыть настройки" },
            { "tray.pause", "Пауза" },
            { "tray.test", "Проверить затемнение" },
            { "tray.exit", "Выход" },
            { "tray.tip.normal", "SecondDim: обычная яркость" },
            { "tray.tip.dimmed", "SecondDim: затемнено" },
            { "tray.tip.paused", "SecondDim: пауза" },
            { "tray.tip.off", "SecondDim: монитор не найден" },
            { "error.ddc", "Монитор не отвечает на команды яркости (DDC/CI)." },
            { "msg.hint", "Закрытие — в трей. Выход — в меню значка." }
        };

        static readonly Dictionary<string, string> En = new Dictionary<string, string>
        {
            { "app.title", "Second-monitor dimmer" },
            { "monitor.label", "Monitor" },
            { "monitor.refresh", "Refresh monitor list" },
            { "monitor.primary", "primary" },
            { "base.label", "Base brightness" },
            { "dim.label", "Dimmed brightness" },
            { "idle.label", "Idle (seconds)" },
            { "autostart.check", "Start with Windows" },
            { "startmin.check", "Start minimized to tray" },
            { "lang.to.en", "Switch to English" },
            { "lang.to.ru", "Switch to Russian" },
            { "test.button", "Test dimming" },
            { "pause.button", "Pause" },
            { "resume.button", "Resume" },
            { "hide.button", "Minimize to tray" },
            { "state.normal", "Normal brightness" },
            { "state.dimmed", "Dimmed" },
            { "state.paused", "Paused" },
            { "state.nomonitor", "Monitor not found" },
            { "state.brightness", "Current brightness: {0}%" },
            { "state.brightness.unknown", "Current brightness: unknown" },
            { "tray.open", "Open settings" },
            { "tray.pause", "Pause" },
            { "tray.test", "Test dimming" },
            { "tray.exit", "Exit" },
            { "tray.tip.normal", "SecondDim: normal brightness" },
            { "tray.tip.dimmed", "SecondDim: dimmed" },
            { "tray.tip.paused", "SecondDim: paused" },
            { "tray.tip.off", "SecondDim: monitor not found" },
            { "error.ddc", "The monitor is not responding to brightness commands (DDC/CI)." },
            { "msg.hint", "Close to tray. Exit from the tray menu." }
        };
    }
}
