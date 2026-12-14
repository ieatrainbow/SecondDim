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
            { "monitor.label", "Мониторы" },
            { "monitor.refresh", "Обновить список мониторов и состояние" },
            { "monitor.primary", "основной" },
            { "monitor.none", "Мониторы не выбраны" },
            { "monitor.selected", "Выбрано: {0} из {1}" },
            { "monitor.missing", "не найден" },
            { "base.label", "Исходная яркость" },
            { "dim.label", "Пониженная яркость" },
            { "idle.label", "Задержка" },
            { "idle.unit", "сек" },
            { "autostart.check", "Запускать при входе в Windows" },
            { "startmin.check", "Запускать свёрнутым в трей" },
            { "lang.to.en", "Переключить на английский" },
            { "lang.to.ru", "Переключить на русский" },
            { "info.tooltip", "О программе" },
            { "info.title", "О программе" },
            { "info.version", "Версия {0}" },
            { "info.license", "Лицензия MIT" },
            { "info.text", "SecondDim управляет яркостью отмеченных мониторов через DDC/CI.\n\nКогда на отмеченных мониторах нет активности, после заданной задержки их яркость плавно снижается до уровня затемнения. При активности восстанавливается исходная яркость каждого монитора. Пункт «Только с полноэкранным приложением» ограничивает затемнение случаем, когда на мониторе вне отмеченного списка открыто полноэкранное приложение.\n\nЕсли выключить переключатель «Вкл/выкл», затемнение приостанавливается и возвращается исходная яркость. «Тест» показывает затемнение и возврат к исходной яркости.\n\nЗакрытие окна настроек скрывает программу в трей. Выход — в меню значка." },
            { "info.ok", "ОК" },
            { "test.button", "Тест" },
            { "automation.label", "Вкл/выкл" },
            { "automation.tooltip", "Автоматически снижать яркость после задержки без активности" },
            { "fullscreen.check", "Только с полноэкранным приложением" },
            { "fullscreen.tooltip", "Затемнять мониторы, только когда на мониторе вне отмеченного списка открыто полноэкранное приложение. Выключите, чтобы затемнение включалось после задержки без активности." },
            { "state.normal", "Без затемнения" },
            { "state.dimmed", "Затемнено" },
            { "state.paused", "Пауза" },
            { "state.nomonitor", "Нет монитора" },
            { "tray.open", "Открыть настройки" },
            { "tray.test", "Тест" },
            { "tray.exit", "Выход" },
            { "tray.tip.normal", "SecondDim: обычная яркость" },
            { "tray.tip.dimmed", "SecondDim: затемнено" },
            { "tray.tip.paused", "SecondDim: пауза" },
            { "tray.tip.off", "SecondDim: выбранные мониторы не найдены" },
            { "tray.close.text", "SecondDim работает в трее. Выход — в меню значка." },
            { "error.ddc", "Один из выбранных мониторов не отвечает на команды яркости (DDC/CI)." },
            { "error.autostart", "Не удалось изменить автозапуск в реестре." },
            { "error.settings", "Не удалось прочитать настройки. Использованы значения по умолчанию. Подробности в журнале." },
            { "error.unexpected", "Произошла непредвиденная ошибка. Приложение будет закрыто. Подробности в журнале." }
        };

        static readonly Dictionary<string, string> En = new Dictionary<string, string>
        {
            { "monitor.label", "Monitors" },
            { "monitor.refresh", "Refresh monitors and state" },
            { "monitor.primary", "primary" },
            { "monitor.none", "No monitors selected" },
            { "monitor.selected", "Selected: {0} of {1}" },
            { "monitor.missing", "not found" },
            { "base.label", "Base brightness" },
            { "dim.label", "Dimmed brightness" },
            { "idle.label", "Delay" },
            { "idle.unit", "sec" },
            { "autostart.check", "Start with Windows" },
            { "startmin.check", "Start minimized to tray" },
            { "lang.to.en", "Switch to English" },
            { "lang.to.ru", "Switch to Russian" },
            { "info.tooltip", "About" },
            { "info.title", "About" },
            { "info.version", "Version {0}" },
            { "info.license", "MIT License" },
            { "info.text", "SecondDim controls the brightness of the selected monitors through DDC/CI.\n\nWhen there is no activity on the selected monitors, their brightness gradually drops to the dimmed level after the delay. Base brightness of each monitor is restored when activity returns. The \"Only with a fullscreen app\" check box limits dimming to the case when a fullscreen app is open on a monitor outside the selected list.\n\nTurning off the \"On/off\" switch pauses dimming and restores base brightness. Test shows the dimming transition and the return to base brightness.\n\nClosing the settings window hides the app to the tray. Exit from the tray menu." },
            { "info.ok", "OK" },
            { "test.button", "Test" },
            { "automation.label", "On/off" },
            { "automation.tooltip", "Dim automatically after the delay without activity" },
            { "fullscreen.check", "Only with a fullscreen app" },
            { "fullscreen.tooltip", "Dim the monitors only while a fullscreen app is open on a monitor outside the selected list. Turn off to dim after the delay without activity." },
            { "state.normal", "Not dimmed" },
            { "state.dimmed", "Dimmed" },
            { "state.paused", "Paused" },
            { "state.nomonitor", "Monitor not found" },
            { "tray.open", "Open settings" },
            { "tray.test", "Test" },
            { "tray.exit", "Exit" },
            { "tray.tip.normal", "SecondDim: normal brightness" },
            { "tray.tip.dimmed", "SecondDim: dimmed" },
            { "tray.tip.paused", "SecondDim: paused" },
            { "tray.tip.off", "SecondDim: selected monitors not found" },
            { "tray.close.text", "SecondDim is running in the tray. Exit from the tray menu." },
            { "error.ddc", "One of the selected monitors is not responding to brightness commands (DDC/CI)." },
            { "error.autostart", "Could not update the autostart registry entry." },
            { "error.settings", "Could not read the settings. Default values are used. See the log for details." },
            { "error.unexpected", "An unexpected error occurred. The app will close. See the log for details." }
        };
    }
}
