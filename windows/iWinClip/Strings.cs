using System.Globalization;

namespace IWinClip
{
    /// <summary>UI text: Ukrainian if Windows is in Ukrainian, English otherwise.</summary>
    static class S
    {
        public static readonly bool Uk = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "uk";
        static string T(string en, string uk) => Uk ? uk : en;
        public static CultureInfo Culture => CultureInfo.CurrentUICulture;

        public static string GuideUrl => "https://github.com/mrgrdsky/iWinClip/blob/main/docs/" + (Uk ? "shortcut.uk.md" : "shortcut.md");

        // Status
        public static string Ready(string host) => T($"Ready on {host}", $"Готово · {host}");
        public static string ReadyShort => T("Ready", "Готово");
        public static string PortBusy(int port) => T(
            $"Port {port} is busy. Is iWinClip already running?",
            $"Порт {port} зайнятий. Можливо, iWinClip вже запущено?");

        // Pairing window
        public static string WindowTitle => "iWinClip";
        public static string Heading => T("Connect your iPhone", "Під'єднай iPhone");
        public static string Subheading => T("Point your iPhone camera at this code", "Наведи камеру iPhone на цей код");
        public static string SubheadingAdd => T("Scan to add the iWinClip shortcut", "Відскануй, щоб додати команду iWinClip");
        public static string AddShortcut => T("Shortcut", "Команда");
        public static string FromPc => T("From PC", "З ПК");
        public static string SubheadingGet => T("Optional: scan to add iWinClipGet (PC → iPhone)", "За бажанням: додай iWinClipGet (ПК → iPhone)");
        public static string Connect => T("Connect", "Під'єднати");
        public static string Step1 => T("Set up the iWinClip shortcut", "Налаштуй команду iWinClip");
        public static string Step1Add => T("Add the iWinClip shortcut", "Додай команду iWinClip");
        public static string Step2 => T("Scan this code with the camera", "Відскануй цей код камерою");
        public static string Step3 => T("Back Tap: Double → iWinClip, Triple → iWinClipGet", "Торкання ззаду: Подвійне → iWinClip, Потрійне → iWinClipGet");
        public static string StartWithWindows => T("Start with Windows", "Запускати з Windows");
        public static string ReceivedFiles => T("Received files", "Отримані файли");
        public static string Manual => T("Manual setup", "Ручне налаштування");
        public static string Address => T("Address", "Адреса");
        public static string AddressIp => T("Address by IP", "Адреса за IP");
        public static string Token => T("Token · X-Token header", "Токен · заголовок X-Token");
        public static string NewToken => T("Create a token", "Створити токен");
        public static string ManualDevice => T("Manual setup", "Ручне налаштування");
        public static string Done => T("Done", "Готово");

        // Phones
        public static string Phones => T("iPhones", "iPhone");
        public static string EarlierPhones => T("Connected earlier", "Під'єднані раніше");
        public static string Disconnect => T("Disconnect", "Відключити");
        public static string DisconnectHint => T("Disconnect this iPhone", "Відключити цей iPhone");
        public static string LastUsed(System.DateTime? when)
        {
            if (when == null) return T("Not used yet", "Ще не використовувався");
            var ago = System.DateTime.Now - when.Value;
            if (ago.TotalMinutes < 1) return T("Used just now", "Щойно");
            if (ago.TotalMinutes < 60) return T($"{(int)ago.TotalMinutes} min ago", $"{(int)ago.TotalMinutes} хв тому");
            if (when.Value.Date == System.DateTime.Today) return T($"Today at {when:HH:mm}", $"Сьогодні о {when:HH:mm}");
            return when.Value.ToString("d MMMM", Culture);
        }
        public static string Copied => T("Copied", "Скопійовано");

        // Tray menu
        public static string ConnectIphone => T("Connect iPhone…", "Під'єднати iPhone…");
        public static string OpenLog => T("Open log", "Відкрити лог");
        public static string Quit => T("Quit iWinClip", "Вийти з iWinClip");

        // Toast
        public static string ReceivedTitle(string kind) => kind switch
        {
            "image" => T("Image received", "Отримано картинку"),
            "file" => T("File received", "Отримано файл"),
            _ => T("Text received", "Отримано текст"),
        };
        public static string PhoneConnected => T("iPhone connected", "iPhone під'єднано");
        public static string PressCtrlV => T("Press Ctrl+V to paste", "Натисни Ctrl+V, щоб вставити");
    }
}
