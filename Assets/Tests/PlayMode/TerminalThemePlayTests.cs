using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace HideNSeek.Tests
{
    public class TerminalThemePlayTests
    {
        /// <summary>
        /// Every string literal in the runtime sources is scanned against the font file, so a stray emoji or symbol
        /// (shown as a box in-game) fails here rather than in front of the player.
        /// </summary>
        [Test]
        public void NoUiStringContainsGlyphTheFontLacks()
        {
            string dir = Path.Combine(Application.dataPath, "Scripts/Runtime");
            var literal = new Regex("\"((?:[^\"\\\\\\n]|\\\\.)*)\"");
            var problems = new System.Text.StringBuilder();
            foreach (string file in Directory.GetFiles(dir, "*.cs"))
            {
                string[] lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++)
                {
                    foreach (Match m in literal.Matches(lines[i]))
                    {
                        string missing = TtfGlyphs.Missing(m.Groups[1].Value);
                        if (missing.Length > 0)
                        {
                            problems.AppendLine(Path.GetFileName(file) + ":" + (i + 1) + " lacks [" + missing + "]");
                        }
                    }
                }
            }
            Assert.AreEqual("", problems.ToString());
        }

        [Test]
        public void ItemIconsAreShortCodes()
        {
            foreach (HideNSeek.Core.PickupType type in System.Enum.GetValues(typeof(HideNSeek.Core.PickupType)))
            {
                string code = GrayboxHUD.GetItemIcon(type);
                Assert.IsTrue(code.Length >= 1 && code.Length <= 3, type + " -> " + code);
                Assert.AreEqual(code.ToUpperInvariant(), code, type + " -> " + code);
            }
        }

        [Test]
        public void StylesUseTheBitmapFontInWholeUnits()
        {
            Assert.AreEqual(0, TacticalUI.LegacyFontSize(24) % 11);
            Assert.AreEqual(0, TacticalUI.LegacyFontSize(42) % 11);
            Assert.AreNotEqual(TacticalUI.Danger, TacticalUI.Phosphor);
        }
    }
}
