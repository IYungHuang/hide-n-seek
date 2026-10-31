using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class TerminalHudLayoutPlayTests
    {
        private static readonly Rect[] Halves =
        {
            new Rect(0f, 0f, 640f, 720f),
            new Rect(0f, 0f, 1920f, 1080f),
            new Rect(0f, 0f, 400f, 600f),
            new Rect(640f, 0f, 640f, 720f),
        };

        private static void AssertInside(Rect inner, Rect outer, string what)
        {
            Assert.GreaterOrEqual(inner.x, outer.x - 0.01f, what + " left");
            Assert.GreaterOrEqual(inner.y, outer.y - 0.01f, what + " top");
            Assert.LessOrEqual(inner.xMax, outer.xMax + 0.01f, what + " right");
            Assert.LessOrEqual(inner.yMax, outer.yMax + 0.01f, what + " bottom");
        }

        [Test]
        public void CornersNeverOverlapAtSmallestHalf()
        {
            foreach (Rect half in Halves)
            {
                GrayboxHUD.HudCorners c = GrayboxHUD.CornerRects(half);
                Rect[] corners = { c.TopLeft, c.TopRight, c.BottomLeft, c.BottomRight };
                for (int i = 0; i < corners.Length; i++)
                {
                    AssertInside(corners[i], half, "corner " + i + " in " + half);
                    for (int j = i + 1; j < corners.Length; j++)
                    {
                        Assert.IsFalse(corners[i].Overlaps(corners[j]), "corners " + i + "/" + j + " overlap in " + half);
                    }
                }
            }
        }

        [Test]
        public void DispPanelIsAtMostHalfTheWidthOnTheLeftBetweenTheLeftCorners()
        {
            foreach (Rect half in Halves)
            {
                GrayboxHUD.HudCorners c = GrayboxHUD.CornerRects(half);
                Assert.LessOrEqual(c.DispPanel.width, half.width * 0.5f + 0.01f, "width in " + half);
                Assert.LessOrEqual(c.DispPanel.x, half.x + 20f * TacticalUI.ScaleFor(half.height), "hugs the left side in " + half);
                AssertInside(c.DispPanel, half, "panel in " + half);
                Assert.IsFalse(c.DispPanel.Overlaps(c.TopLeft), "panel clear of top left in " + half);
                Assert.IsFalse(c.DispPanel.Overlaps(c.BottomLeft), "panel clear of bottom left in " + half);
            }
        }

        [Test]
        public void MiddleStaysClearOfTheCornersAtNormalSizes()
        {
            foreach (Rect half in new[] { Halves[0], Halves[1] })
            {
                GrayboxHUD.HudCorners c = GrayboxHUD.CornerRects(half);
                foreach (Rect corner in new[] { c.TopLeft, c.TopRight, c.BottomLeft, c.BottomRight })
                {
                    Assert.IsFalse(c.Center.Overlaps(corner), "centre clear of a corner in " + half);
                }
            }
        }

        private static IEnumerator Load()
        {
            GrayboxBootstrap.PlayerCount = 1;
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;
            foreach (OniController oni in Object.FindObjectsOfType<OniController>())
            {
                oni.enabled = false;
            }
        }

        [UnityTest]
        public IEnumerator ManyModulesAreCappedWithAPlusCount()
        {
            yield return Load();
            GrayboxGame game = GrayboxGame.Instance;
            GrayboxHUD hud = Object.FindObjectOfType<GrayboxHUD>();
            Assert.IsNotNull(hud);
            for (int i = 0; i < 10; i++)
            {
                game.Run.ActiveCards.Add(new CardDefinition("c" + i, "卡片" + i, "d", CardEffectKind.QuietDoor));
            }

            var lines = hud.BuildDispLines(game.Players[0]);
            int cardLines = 0;
            bool plus = false;
            foreach (var line in lines)
            {
                if (line.Text.StartsWith("◆")) cardLines++;
                if (line.Text == "+4") plus = true;
            }
            Assert.AreEqual(GrayboxHUD.DispCardLimit, cardLines);
            Assert.IsTrue(plus, "the overflow count");
            Assert.LessOrEqual(lines.Count, 32);
            game.Run.ActiveCards.Clear();
        }

        [UnityTest]
        public IEnumerator NoInjuriesAndNoLightStillReadClean()
        {
            yield return Load();
            GrayboxHUD hud = Object.FindObjectOfType<GrayboxHUD>();
            var lines = hud.BuildDispLines(GrayboxGame.Instance.Players[0]);
            string all = "";
            foreach (var l in lines) all += l.Text + "\n";
            StringAssert.Contains("傷勢  無", all);
            StringAssert.DoesNotContain("LIGHT", all);
            StringAssert.DoesNotContain("BATT", all);
            StringAssert.Contains("HR  平穩", all);
        }
    }
}
