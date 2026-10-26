using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>Every oni keeps its own belief and habits: one oni's sighting never moves another's map.</summary>
    public class OwnMindTests
    {
        private OniController[] onis;
        private GrayboxGame game;
        private RoomMap map;

        private IEnumerator Setup()
        {
            GrayboxBootstrap.SkipMenu = true;
            GrayboxBootstrap.PropsEnabled = false;
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;

            onis = Object.FindObjectsOfType<OniController>();
            game = Object.FindObjectOfType<GrayboxGame>();
            map = game.Map;
            Object.FindObjectOfType<PlayerPressure>().SafeSeconds = 1000000f;
            Object.FindObjectOfType<PlayerController>().Teleport(new Vector3(1000f, 0.1f, 1000f));
            Time.captureFramerate = 60;
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureFramerate = 0;
        }

        [UnityTest]
        public IEnumerator EachOniHasItsOwnIntel()
        {
            yield return Setup();
            Assert.GreaterOrEqual(onis.Length, 2);
            Assert.NotNull(onis[0].Intel, "the first oni has a memory");
            Assert.NotNull(onis[1].Intel, "the second oni has a memory");
            Assert.AreNotSame(onis[0].Intel, onis[1].Intel, "no shared intel");
        }

        [UnityTest]
        public IEnumerator OneOnisSightingLeavesTheOtherUnmoved()
        {
            yield return Setup();
            onis[0].Intel.ReportSeen(new RoomId(2, 2));

            Assert.Greater(onis[0].Intel.Belief[new RoomId(2, 2)], 0.5f, "the seer believes it");
            Assert.Less(onis[1].Intel.Belief[new RoomId(2, 2)], 0.2f, "the other oni knows nothing");
        }

        [UnityTest]
        public IEnumerator ResetRoundClearsEveryOnisMemory()
        {
            yield return Setup();
            foreach (OniController oni in onis)
            {
                oni.Intel.ReportSeen(new RoomId(2, 2));
                Assert.Greater(oni.Intel.Belief[new RoomId(2, 2)], 0.5f);
            }

            game.ResetRound();

            foreach (OniController oni in onis)
            {
                foreach (RoomId room in map.Layout.Rooms)
                {
                    Assert.AreEqual(1f / 16f, oni.Intel.Belief[room], 0.01f, "belief is uniform again at " + room);
                }
            }
        }
    }
}
