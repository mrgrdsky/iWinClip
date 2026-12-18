using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace IWinClip
{
    /// <summary>RTF -> plain text. iOS Shortcuts sends RTF when the copied text had formatting.</summary>
    static class Rtf
    {
        static readonly HashSet<string> SkipDestinations = new HashSet<string>
        {
            "fonttbl", "colortbl", "expandedcolortbl", "stylesheet", "info", "pict",
            "header", "footer", "footnote", "object", "listtable", "listoverridetable",
            "generator", "themedata", "datastore", "latentstyles",
        };

        public static bool IsRtf(string s) => s.TrimStart().StartsWith(@"{\rtf");

        public static string ToText(string rtf)
        {
            var output = new StringBuilder();
            var stack = new Stack<(bool skip, int uc)>();
            bool skip = false;
            int uc = 1, pendingDrop = 0, n = rtf.Length, i = 0;
            Encoding codepage = Encoding.GetEncoding(1252);

            void Emit(string s)
            {
                if (pendingDrop > 0) { pendingDrop--; return; }
                if (!skip) output.Append(s);
            }

            while (i < n)
            {
                char c = rtf[i];
                if (c == '{') { stack.Push((skip, uc)); i++; }
                else if (c == '}') { if (stack.Count > 0) (skip, uc) = stack.Pop(); i++; }
                else if (c == '\\')
                {
                    i++;
                    if (i >= n) break;
                    c = rtf[i];
                    if (char.IsLetter(c))
                    {
                        int j = i;
                        while (j < n && char.IsLetter(rtf[j])) j++;
                        string word = rtf.Substring(i, j - i);
                        int k = j;
                        if (k < n && (rtf[k] == '-' || char.IsDigit(rtf[k])))
                        {
                            k++;
                            while (k < n && char.IsDigit(rtf[k])) k++;
                        }
                        int? param = k > j ? int.Parse(rtf.Substring(j, k - j), CultureInfo.InvariantCulture) : (int?)null;
                        if (k < n && rtf[k] == ' ') k++;
                        i = k;

                        if (SkipDestinations.Contains(word)) skip = true;
                        else if (word == "par" || word == "line") Emit("\n");
                        else if (word == "tab") Emit("\t");
                        else if (word == "uc" && param.HasValue) uc = param.Value;
                        else if (word == "ansicpg" && param.HasValue)
                        {
                            try { codepage = Encoding.GetEncoding(param.Value); } catch { }
                        }
                        else if (word == "u" && param.HasValue)
                        {
                            int code = param.Value < 0 ? param.Value + 65536 : param.Value;
                            if (!skip) output.Append((char)code); // surrogate halves join up naturally in .NET strings
                            pendingDrop = uc;
                        }
                    }
                    else if (c == '\'')
                    {
                        if (i + 2 < n && int.TryParse(rtf.Substring(i + 1, 2), NumberStyles.HexNumber, null, out int b))
                            Emit(codepage.GetString(new[] { (byte)b }));
                        i += 3;
                    }
                    else if (c == '*') { skip = true; i++; }
                    else if (c == '\r' || c == '\n') { Emit("\n"); i++; }
                    else if (c == '~') { Emit(" "); i++; }
                    else if (c == '_') { Emit("-"); i++; }
                    else if (c == '-') { i++; }
                    else { Emit(c.ToString()); i++; } // \\ \{ \} and other escaped symbols
                }
                else if (c == '\r' || c == '\n') i++;
                else { Emit(c.ToString()); i++; }
            }
            return output.ToString().Trim('\n');
        }
    }
}
