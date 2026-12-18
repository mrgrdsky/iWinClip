using System.Globalization;

namespace IWinClip
{
    /// <summary>UI text: Ukrainian if Windows is in Ukrainian, English otherwise.</summary>
    static class S
    {
        static readonly bool Uk = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "uk";
        static string T(string en, string uk) => Uk ? uk : en;

        public static string Running(string url) => T($"Running · {url}", $"Працює · {url}");
        public static string PortBusy(int port) => T(
            $"Port {port} is busy. Is iWinClip already running?",
            $"Порт {port} зайнятий. Можливо, iWinClip вже запущено?");
        public static string ConnectIphone => T("Connect iPhone (QR code)", "Під'єднати iPhone (QR-код)");
        public static string OpenFiles => T("Open received files", "Відкрити отримані файли");
        public static string StartWithWindows => T("Start with Windows", "Запускати з Windows");
        public static string OpenLog => T("Open log", "Відкрити лог");
        public static string Quit => T("Quit", "Вийти");

        public static string SetupTitle => T("iWinClip: connect your iPhone", "iWinClip: під'єднання iPhone");
        public static string SetupHeading => T("Copy on iPhone, paste on this PC", "Копіюєш на iPhone, вставляєш на ПК");
        public static string SetupSteps => T(
            "1.  Set up the iWinClip shortcut on your iPhone (see the iWinClip README).\n\n" +
            "2.  Run it once and scan this QR code with the camera that opens.\n\n" +
            "3.  Settings → Accessibility → Touch → Back Tap → Double Tap → iWinClip.\n\n" +
            "Now copy something on the iPhone, tap the back twice and press Ctrl+V here.\n" +
            "iPhone and PC must be on the same Wi-Fi.",
            "1.  Налаштуй команду iWinClip на iPhone (див. README iWinClip).\n\n" +
            "2.  Запусти її раз і відскануй цей QR-код камерою, що відкриється.\n\n" +
            "3.  Параметри → Доступність → Дотик → Торкання ззаду → Подвійне торкання → iWinClip.\n\n" +
            "Тепер скопіюй щось на iPhone, двічі стукни по кришці й натисни тут Ctrl+V.\n" +
            "iPhone і ПК мають бути в одній Wi-Fi мережі.");
        public static string Manual => T("Manual setup", "Ручне налаштування");
        public static string Address => T("Address", "Адреса");
        public static string AddressIp => T("If the name doesn't work", "Якщо ім'я не працює");
        public static string Token => T("Token (X-Token header)", "Токен (заголовок X-Token)");
        public static string Copy => T("Copy", "Копіювати");
        public static string Copied => T("Copied", "Скопійовано");
        public static string Close => T("Close", "Закрити");

        public static string Received(string kind) => kind switch
        {
            "image" => T("Image received: press Ctrl+V", "Отримано картинку: тисни Ctrl+V"),
            "file" => T("File received: press Ctrl+V", "Отримано файл: тисни Ctrl+V"),
            _ => T("Text received: press Ctrl+V", "Отримано текст: тисни Ctrl+V"),
        };
    }
}
