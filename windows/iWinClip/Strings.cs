using System.Globalization;

namespace IWinClip
{
    /// <summary>UI text: Ukrainian if Windows is in Ukrainian, English otherwise.</summary>
    static class S
    {
        public static readonly bool Uk = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "uk";
        static string T(string en, string uk) => Uk ? uk : en;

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
        public static string Subheading => T("Scan this code with the iWinClip shortcut", "Відскануй цей код командою iWinClip");
        public static string Step1 => T("Set up the iWinClip shortcut", "Налаштуй команду iWinClip");
        public static string Step2 => T("Run it and scan this code", "Запусти її й відскануй код");
        public static string Step3 => T("Back Tap → Double Tap → iWinClip", "Торкання ззаду → Подвійне → iWinClip");
        public static string StartWithWindows => T("Start with Windows", "Запускати з Windows");
        public static string ReceivedFiles => T("Received files", "Отримані файли");
        public static string Manual => T("Manual setup", "Ручне налаштування");
        public static string Address => T("Address", "Адреса");
        public static string AddressIp => T("Address by IP", "Адреса за IP");
        public static string Token => T("Token · X-Token header", "Токен · заголовок X-Token");
        public static string Done => T("Done", "Готово");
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
        public static string PressCtrlV => T("Press Ctrl+V to paste", "Натисни Ctrl+V, щоб вставити");
    }
}
