using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace IWinClip
{
    /// <summary>Colors in the spirit of Apple's system palette, light and dark, following the Windows app theme.</summary>
    static class Theme
    {
        /// <summary>"dark", "light" or null (follow Windows). From config "theme" or env IWINCLIP_THEME.</summary>
        public static string Override;
        public static event Action Changed;

        static Theme()
        {
            SystemEvents.UserPreferenceChanged += (s, e) =>
            {
                if (e.Category == UserPreferenceCategory.General) Changed?.Invoke();
            };
        }

        public static bool Dark
        {
            get
            {
                string o = Environment.GetEnvironmentVariable("IWINCLIP_THEME") ?? Override;
                if (o == "dark") return true;
                if (o == "light") return false;
                try
                {
                    using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
                    return k?.GetValue("AppsUseLightTheme") is int v && v == 0;
                }
                catch { return false; }
            }
        }

        static Color C(uint argb) => Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb);

        /// <summary>glass: the window has a Mica backdrop, so surfaces are slightly see-through.</summary>
        public static void Apply(ResourceDictionary res, bool glass)
        {
            bool d = Dark;
            var colors = new Dictionary<string, Color>
            {
                ["WindowBg"] = glass ? (d ? C(0x661C1C1E) : C(0x80F2F2F7)) : (d ? C(0xFF1C1C1E) : C(0xFFF2F2F7)),
                ["CardBg"] = d ? C(glass ? 0xD92C2C2Eu : 0xFF2C2C2Eu) : C(glass ? 0xE6FFFFFFu : 0xFFFFFFFFu),
                ["MenuBg"] = d ? C(0xFF2C2C2E) : C(0xFFF6F6F6),
                ["MenuBorder"] = d ? C(0xFF3A3A3C) : C(0xFFD1D1D6),
                ["Separator"] = d ? C(0xFF3A3A3C) : C(0xFFD8D8DC),
                ["Label"] = d ? C(0xFFF5F5F7) : C(0xFF1D1D1F),
                ["Secondary"] = d ? C(0xFF98989D) : C(0xFF6E6E73),
                ["Tertiary"] = d ? C(0xFF636366) : C(0xFFAEAEB2),
                ["Accent"] = d ? C(0xFF0A84FF) : C(0xFF007AFF),
                ["AccentPressed"] = d ? C(0xFF0071E3) : C(0xFF0062CC),
                ["OnAccent"] = C(0xFFFFFFFF),
                ["Green"] = d ? C(0xFF30D158) : C(0xFF34C759),
                ["Red"] = d ? C(0xFFFF453A) : C(0xFFFF3B30),
                ["Fill"] = d ? C(0xFF3A3A3C) : C(0xFFE5E5EA),
                ["FillHover"] = d ? C(0xFF48484A) : C(0xFFD1D1D6),
                ["RowHover"] = d ? C(0x14FFFFFF) : C(0x0A000000),
                ["ToggleOff"] = d ? C(0xFF39393D) : C(0xFFE9E9EA),
                ["Knob"] = C(0xFFFFFFFF),
                ["SegmentOn"] = d ? C(0xFF636366) : C(0xFFFFFFFF),
                ["QrBg"] = C(0xFFFFFFFF),
            };
            foreach (var kv in colors)
            {
                res[kv.Key + "Color"] = kv.Value;
                var b = new SolidColorBrush(kv.Value);
                b.Freeze();
                res[kv.Key] = b;
            }
        }
    }
}
