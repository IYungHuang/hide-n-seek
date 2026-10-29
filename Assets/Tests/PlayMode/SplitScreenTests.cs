using System.Collections;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class SplitScreenTests
    {
        [TearDown]
        public void TearDown()
        {
            GrayboxBootstrap.PlayerCount = 1;
        }

        private static IEnumerator Load(int players)
        {
            GrayboxBootstrap.PlayerCount = players;
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;
        }

        [Test]
        public void ViewportsFillTheScreenAlone()
        {
            Assert.AreEqual(new Rect(0f, 0f, 1f, 1f), SplitScreen.ViewportFor(0, 1));
        }

        [Test]
        public void ViewportsSplitLeftAndRightForTwo()
        {
            Assert.AreEqual(new Rect(0f, 0f, 0.5f, 1f), SplitScreen.ViewportFor(0, 2));
            Assert.AreEqual(new Rect(0.5f, 0f, 0.5f, 1f), SplitScreen.ViewportFor(1, 2));
        }

        [Test]
        public void PixelRectsFollowTheViewport()
        {
            Rect right = SplitScreen.PixelRect(1, 2, 1920, 1080);
            Assert.AreEqual(960f, right.x, 0.01f);
            Assert.AreEqual(960f, right.width, 0.01f);
            Assert.AreEqual(1080f, right.height, 0.01f);
        }

        [Test]
        public void TheHudPanelFitsInsideEachHalfEvenOnSmallWindows()
        {
            foreach (Vector2 size in new[] { new Vector2(1920f, 1080f), new Vector2(1280f, 720f), new Vector2(1024f, 600f) })
            {
                for (int i = 0; i < 2; i++)
                {
                    Rect half = SplitScreen.PixelRect(i, 2, size.x, size.y);
                    Rect panel = GrayboxHUD.PanelRect(half);
                    Assert.GreaterOrEqual(panel.x, half.x);
                    Assert.LessOrEqual(panel.xMax, half.xMax, "panel stays in its own half at " + size);
                    Assert.LessOrEqual(panel.yMax, half.yMax);
                }
            }
        }

        [UnityTest]
        public IEnumerator SinglePlayerFillsTheScreen()
        {
            yield return Load(1);
            GrayboxGame game = GrayboxGame.Instance;
            Assert.AreEqual(new Rect(0f, 0f, 1f, 1f), game.Players[0].Camera.rect);
        }

        [UnityTest]
        public IEnumerator TwoPlayersSplitLeftAndRight()
        {
            yield return Load(2);
            GrayboxGame game = GrayboxGame.Instance;
            Rect left = game.Players[0].Camera.rect;
            Rect right = game.Players[1].Camera.rect;
            Assert.AreEqual(new Rect(0f, 0f, 0.5f, 1f), left);
            Assert.AreEqual(new Rect(0.5f, 0f, 0.5f, 1f), right);
            Assert.LessOrEqual(left.xMax, right.xMin, "no overlap");
        }

        [UnityTest]
        public IEnumerator OnlyOneAudioListenerExists()
        {
            yield return Load(2);
            AudioListener[] listeners = Object.FindObjectsOfType<AudioListener>();
            Assert.AreEqual(1, listeners.Length);
            Assert.AreSame(GrayboxGame.Instance.Players[0].Camera.transform, listeners[0].transform, "on player 1's camera (under the head-bob pivot)");
        }

        [UnityTest]
        public IEnumerator OnlyPlayerOneReadsTheMouseAndPlayerTwoIsIdleWithoutAPad()
        {
            yield return Load(2);
            GrayboxGame game = GrayboxGame.Instance;
            Assert.IsInstanceOf<KeyboardMouseInput>(game.Players[0].Controller.InputSource);
            Assert.IsInstanceOf<PadSlotInput>(game.Players[1].Controller.InputSource);

            Vector3 before = game.Players[1].transform.position;
            for (int i = 0; i < 30; i++)
            {
                yield return null;
            }

            Assert.AreEqual(before.x, game.Players[1].transform.position.x, 0.01f, "no pad: player 2 stands still and nothing throws");
        }

        [UnityTest]
        public IEnumerator EachHalfHasTheRightAspect()
        {
            yield return Load(2);
            foreach (PlayerRig rig in GrayboxGame.Instance.Players)
            {
                Camera cam = rig.Camera;
                Assert.AreEqual(Screen.width * 0.5f, cam.pixelWidth, 1f, "half the width");
                Assert.AreEqual(Screen.height, cam.pixelHeight, 1f);
                Assert.AreEqual((float)cam.pixelWidth / cam.pixelHeight, cam.aspect, 0.01f);
            }
        }

        [UnityTest]
        public IEnumerator OnePlayersHealthDoesNotChangeTheOthersHudNumbers()
        {
            yield return Load(2);
            GrayboxGame game = GrayboxGame.Instance;
            game.Players[1].Health.TakeDamage(1, "test");
            Assert.AreEqual(game.Players[0].Health.MaxHealth, game.Players[0].Health.CurrentHealth);
            Assert.AreEqual(game.Players[1].Health.MaxHealth - 1, game.Players[1].Health.CurrentHealth);
        }
    }
}
