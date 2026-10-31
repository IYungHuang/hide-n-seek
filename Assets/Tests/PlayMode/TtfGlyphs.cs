using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace HideNSeek.Tests
{
    /// <summary>
    /// Reads the character map straight out of the TTF file. <c>Font.HasCharacter</c> is not usable for this: a dynamic
    /// font answers true for glyphs the operating system supplies as a fallback, which hides the missing-box problem.
    /// </summary>
    internal static class TtfGlyphs
    {
        private static HashSet<int> codes;

        public static bool Has(int codepoint)
        {
            if (codes == null) codes = Load();
            return codes.Contains(codepoint);
        }

        /// <summary>The characters of <paramref name="text"/> the font file lacks (ASCII whitespace ignored).</summary>
        public static string Missing(string text)
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < text.Length; i++)
            {
                int cp = char.ConvertToUtf32(text, i);
                if (char.IsHighSurrogate(text[i])) i++;
                if (cp == ' ' || cp == '\n' || cp == '\r' || cp == '\t') continue;
                if (!Has(cp)) sb.Append(char.ConvertFromUtf32(cp));
            }
            return sb.ToString();
        }

        private static ushort U16(byte[] b, int o) { return (ushort)((b[o] << 8) | b[o + 1]); }
        private static uint U32(byte[] b, int o) { return (uint)((b[o] << 24) | (b[o + 1] << 16) | (b[o + 2] << 8) | b[o + 3]); }

        private static HashSet<int> Load()
        {
            byte[] b = File.ReadAllBytes(Path.Combine(Application.dataPath, "Resources/Fonts/Cubic11.ttf"));
            var set = new HashSet<int>();
            int tables = U16(b, 4);
            int cmap = -1;
            for (int i = 0; i < tables; i++)
            {
                int rec = 12 + i * 16;
                if (b[rec] == 'c' && b[rec + 1] == 'm' && b[rec + 2] == 'a' && b[rec + 3] == 'p')
                {
                    cmap = (int)U32(b, rec + 8);
                }
            }
            if (cmap < 0) throw new InvalidDataException("no cmap table");

            int count = U16(b, cmap + 2);
            for (int i = 0; i < count; i++)
            {
                int sub = cmap + (int)U32(b, cmap + 4 + i * 8 + 4);
                int format = U16(b, sub);
                if (format == 4)
                {
                    int segX2 = U16(b, sub + 6);
                    int ends = sub + 14;
                    int starts = ends + segX2 + 2;
                    for (int s = 0; s < segX2 / 2; s++)
                    {
                        int end = U16(b, ends + s * 2);
                        int start = U16(b, starts + s * 2);
                        if (start == 0xFFFF) continue;
                        for (int c = start; c <= end; c++) set.Add(c);
                    }
                }
                else if (format == 12)
                {
                    uint groups = U32(b, sub + 12);
                    for (uint g = 0; g < groups; g++)
                    {
                        int rec = sub + 16 + (int)g * 12;
                        uint start = U32(b, rec);
                        uint end = U32(b, rec + 4);
                        for (uint c = start; c <= end; c++) set.Add((int)c);
                    }
                }
            }
            return set;
        }
    }
}
