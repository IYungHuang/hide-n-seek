using System.Collections;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>The story of box 1 through the real scene: what is handed over, when, and what the archive does to the keys.</summary>
    public class StoryFlowPlayTests
    {
        [SetUp]
        public void FreshStory()
        {
            // Before the scene loads: starting one player inside Build() already hands the box over.
            string path = StoryStore.FilePath;
            if (File.Exists(path)) File.Delete(path);
            if (File.Exists(path + ".tmp")) File.Delete(path + ".tmp");
            StoryStore.ReadOnly = false;
            StoryStore.Reload();
        }

        [TearDown]
        public void TearDown()
        {
            GrayboxBootstrap.SkipMenu = true;
            GrayboxBootstrap.PlayerCount = 1;
            GrayboxBootstrap.StartFloor = 1;
            Time.captureFramerate = 0;
            Time.timeScale = 1f;
            CrtScreen.Enabled = false;
        }

        static IEnumerator Load(int players)
        {
            GrayboxBootstrap.PlayerCount = players;
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;
        }

        static IEnumerator LoadMenu()
        {
            GrayboxBootstrap.SkipMenu = false;
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;
        }

        static void DisableOnis()
        {
            foreach (OniController oni in Object.FindObjectsOfType<OniController>())
            {
                oni.enabled = false;
            }
        }

        [UnityTest]
        public IEnumerator StartingOnePlayerHandsOverTheBoxAndTheNote()
        {
            yield return Load(1);
            StoryProgress p = StoryStore.Progress;
            CollectionAssert.AreEqual(new[] { "box1", "fixed1" }, p.Fragments);
            Assert.AreEqual(StoryRules.FormatDate(System.DateTime.Now), p.Box1Date);
            Assert.AreEqual("包裹已收到 · 首頁 [檔案庫]", StoryBox.Flash.Text);
            Assert.AreEqual(StoryScreen.Preview, StoryBox.Flash.Screen);
            Assert.IsTrue(File.Exists(StoryStore.FilePath), "saved");
        }

        [UnityTest]
        public IEnumerator TheThirdFloorOpensTheEnvelopeWithTheTimeOfTheFirstMove()
        {
            GrayboxBootstrap.StartFloor = 3;
            yield return Load(1);
            DisableOnis();
            GrayboxGame game = GrayboxGame.Instance;
            Assert.AreEqual(3, game.Run.CurrentFloor);
            Time.captureFramerate = 60;
            Time.timeScale = 4f;
            game.Reconfig.TriggerNow();
            float start = Time.realtimeSinceStartup;
            while (float.IsNaN(game.Stats.FirstMoveAt) && Time.realtimeSinceStartup - start < 40f)
            {
                yield return null;
            }

            Time.timeScale = 1f;
            Assert.IsFalse(float.IsNaN(game.Stats.FirstMoveAt), "the rooms moved");
            Assert.IsFalse(float.IsNaN(game.Stats.FirstWarningAt));
            Assert.LessOrEqual(game.Stats.FirstWarningAt, game.Stats.FirstMoveAt);

            game.Win();
            Assert.AreEqual(MatchPhase.Intermission, game.Flow.Phase);
            StoryProgress p = StoryStore.Progress;
            foreach (string id in new[] { "env1.label", "env1.reportA", "env1.reportB", "env1.clipping" })
            {
                Assert.IsTrue(p.Has(id), id);
            }

            Assert.AreEqual(ReelClock.ClippingTime(game.Stats.FirstMoveAt), p.ClippingTime);
            Assert.AreEqual("第 1 盒 · 紙袋已拆 · [A] 檔案庫", StoryBox.Flash.Text);
            Assert.AreEqual(StoryScreen.Intermission, StoryBox.Flash.Screen);
            Assert.IsTrue(p.Envelopes.Contains("env1"));
        }

        [UnityTest]
        public IEnumerator ADeathHandsOverTheNextRecordAndTheResultScreenStillWaits()
        {
            yield return Load(1);
            DisableOnis();
            GrayboxGame game = GrayboxGame.Instance;
            MatchController match = Object.FindObjectOfType<MatchController>();
            PlayerRig rig = game.Players[0];
            Assert.AreEqual(0, StoryStore.Progress.FixedIssued);

            game.OnPlayerDown(rig, "測試");
            Assert.AreEqual(1, StoryStore.Progress.FixedIssued);
            Assert.IsTrue(StoryStore.Progress.Has("fixed2"));
            Assert.AreEqual("新紀錄 · 操作員錄音 · 第 1 卷 · 首頁 [檔案庫]", StoryBox.Flash.Text);
            Assert.AreEqual(StoryScreen.Defeat, StoryBox.Flash.Screen);

            while (game.Flow.Phase != MatchPhase.Over)
            {
                yield return null;
            }

            Assert.IsFalse(game.OverAcceptsInput, "a key held at death still cannot dismiss it");
            match.HandleOverConfirm(true);
            Assert.AreEqual(MatchPhase.Over, game.Flow.Phase);
            yield return new WaitForSecondsRealtime(GrayboxGame.OverInputDelay + 0.1f);
            Assert.IsTrue(game.OverAcceptsInput);
        }

        [UnityTest]
        public IEnumerator FallingRecordsSubsidenceAndRestartingHandsNothingOver()
        {
            yield return Load(1);
            DisableOnis();
            GrayboxGame game = GrayboxGame.Instance;
            PlayerRig rig = game.Players[0];
            int fixedBefore = StoryStore.Progress.FixedIssued;

            game.PlayerFell(rig);
            float start = Time.realtimeSinceStartup;
            while (game.Stats.Falls > 0 && Time.realtimeSinceStartup - start < 15f)
            {
                yield return null;
            }

            Assert.AreEqual(0, game.Stats.Falls, "the floor started over");
            Assert.AreEqual(fixedBefore, StoryStore.Progress.FixedIssued);
            Assert.AreEqual(1, StoryStore.Progress.TotalFalls);
            Assert.IsTrue(StoryStore.Progress.Has("fall.first"));
            Assert.AreEqual(18, StoryStore.Progress.CurrentSensorNumber);

            string[] fragments = StoryStore.Progress.Fragments.ToArray();
            game.ResetRound();
            yield return null;
            Assert.AreEqual(fixedBefore, StoryStore.Progress.FixedIssued, "R hands nothing over either");
            CollectionAssert.AreEqual(fragments, StoryStore.Progress.Fragments.ToArray());
            Assert.AreEqual("", StoryBox.Flash.Text, "and a restart clears the line");
        }

        [UnityTest]
        public IEnumerator TwoPlayersHandNothingOver()
        {
            yield return Load(2);
            Assert.AreEqual(0, StoryStore.Progress.Fragments.Count);
            Assert.IsFalse(File.Exists(StoryStore.FilePath), "no file written");
            GrayboxGame game = GrayboxGame.Instance;
            game.Win();
            Assert.AreEqual(0, StoryStore.Progress.Fragments.Count);
            Assert.IsFalse(File.Exists(StoryStore.FilePath));
        }

        [UnityTest]
        public IEnumerator TheHomePageArchiveKeepsEscFromQuittingAndCountsWhatItShows()
        {
            yield return LoadMenu();
            GrayboxGame game = GrayboxGame.Instance;
            MatchController match = Object.FindObjectOfType<MatchController>();
            Assert.AreEqual(MatchPhase.ModeSelect, game.Flow.Phase);
            Assert.IsTrue(game.ModeSelectQuits(true, false), "with nothing open Esc leaves");

            StoryRules.OnSinglePlayerStart(StoryStore.Progress, System.DateTime.Now);
            StoryStore.Save();
            LogAssert.Expect(LogType.Log, new Regex("STORYREAD box1 "));
            match.ActivateMenu(3);
            Assert.IsTrue(StoryArchive.IsOpen);
            Assert.IsTrue(MatchController.ArchiveOpen);
            Assert.IsFalse(game.ModeSelectQuits(true, true), "the archive has Esc and Q");
            Assert.AreEqual(1, StoryStore.Progress.ReadOf("box1").Count, "the entry it opened on counts");
            Assert.IsNull(StoryStore.Progress.ReadOf("fixed1"));

            yield return null;
            LogAssert.Expect(LogType.Log, new Regex("STORYREAD fixed1 "));
            StoryArchive.Tick(new ArchiveInput { Down = true });
            Assert.AreEqual(1, StoryStore.Progress.ReadOf("fixed1").Count);

            StoryArchive.Tick(new ArchiveInput { Escape = true });
            Assert.IsFalse(StoryArchive.IsOpen);
            Assert.IsTrue(MatchController.ArchiveOpen, "still blocking on the frame that closed it");
            Assert.IsFalse(game.ModeSelectQuits(true, false), "that same Esc does not quit");
            yield return null;
            Assert.IsFalse(MatchController.ArchiveOpen);
            Assert.IsTrue(game.ModeSelectQuits(true, false), "a frame later it would");
            Assert.AreEqual(MatchPhase.ModeSelect, game.Flow.Phase);
        }

        [UnityTest]
        public IEnumerator TheIntermissionArchiveOpensWithAAndSwallowsTheAdvanceKey()
        {
            yield return Load(1);
            DisableOnis();
            GrayboxGame game = GrayboxGame.Instance;
            game.Win();
            Assert.AreEqual(MatchPhase.Intermission, game.Flow.Phase);

            LogAssert.Expect(LogType.Log, new Regex("STORYREAD"));
            game.ApplyIntermissionInput(new GrayboxGame.IntermissionInput { Archive = true });
            Assert.IsTrue(StoryArchive.IsOpen);

            game.ApplyIntermissionInput(new GrayboxGame.IntermissionInput { Advance = true, Perk1 = true });
            Assert.AreEqual(MatchPhase.Intermission, game.Flow.Phase, "the archive has the keys");
            Assert.IsFalse(game.Run.HasPendingDraft, "and the perk keys");

            yield return null;
            StoryArchive.Tick(new ArchiveInput { Escape = true });
            Assert.IsFalse(StoryArchive.IsOpen);
            game.ApplyIntermissionInput(new GrayboxGame.IntermissionInput { Advance = true });
            Assert.AreEqual(MatchPhase.Intermission, game.Flow.Phase, "the Enter that closed it does not leave the floor");

            yield return null;
            game.ApplyIntermissionInput(new GrayboxGame.IntermissionInput { Advance = true });
            Assert.AreEqual(MatchPhase.Intermission, game.Flow.Phase, "no perk picked: still here, as before");
            game.ApplyIntermissionInput(new GrayboxGame.IntermissionInput { Perk1 = true });
            game.ApplyIntermissionInput(new GrayboxGame.IntermissionInput { Advance = true });
            yield return null;
            Assert.AreNotEqual(MatchPhase.Intermission, game.Flow.Phase);
        }
    }
}
