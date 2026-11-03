using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class GrayboxViewTests
    {
        [TearDown]
        public void TearDown()
        {
            GrayboxBootstrap.PlayerCount = 1;
            GrayboxBootstrap.BodiesEnabled = true;
            Time.captureFramerate = 0;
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

        private static bool Sees(Camera camera, int layer) => (camera.cullingMask & (1 << layer)) != 0;

        [UnityTest]
        public IEnumerator TheOniIsAnEmptyRootWithAGrayboxViewChild()
        {
            yield return Load(1);
            foreach (OniController oni in Object.FindObjectsOfType<OniController>())
            {
                Assert.AreEqual(Vector3.one, oni.transform.localScale, "the root is not scaled");
                Assert.IsNull(oni.GetComponent<MeshRenderer>(), "the root has no look of its own");
                GrayboxCharacterView view = oni.GetComponent<GrayboxCharacterView>();
                Assert.NotNull(view);

                Transform eyes = oni.transform.Find("Eyes");
                Assert.NotNull(eyes, "Eyes is a direct child");
                Assert.IsNull(eyes.GetComponent<Collider>());
                Assert.AreEqual(new Vector3(0f, 0.55f, 0.45f), eyes.localPosition);
                Assert.That(Vector3.Distance(new Vector3(0.72f, 0.154f, 0.18f), eyes.localScale), Is.LessThan(0.001f));

                Assert.NotNull(view.Shape);
                Assert.That(
                    Vector3.Distance(new Vector3(oni.Body.Radius * 2f, oni.Body.Height * 0.5f, oni.Body.Radius * 2f), view.Shape.transform.localScale),
                    Is.LessThan(0.001f));
                Assert.IsNull(view.Shape.GetComponent<Collider>());

                foreach (Transform part in oni.GetComponentsInChildren<Transform>(true))
                {
                    Assert.AreEqual(GrayboxLayers.Oni, part.gameObject.layer, part.name);
                    // The root is the one rigid body (D-061); no look has a body of its own.
                    if (part != oni.transform)
                    {
                        Assert.IsNull(part.GetComponent<Rigidbody>(), part.name);
                    }
                }
            }
        }

        [UnityTest]
        public IEnumerator TheOnisPhysicalSizeIsUnchanged()
        {
            yield return Load(1);
            OniController oni = Object.FindObjectOfType<OniController>();
            CapsuleCollider shape = oni.GetComponent<CapsuleCollider>();
            Assert.NotNull(shape);
            Assert.IsFalse(shape.isTrigger, "the capsule is the oni's solid body (D-061)");
            Assert.AreEqual(0.45f, shape.radius * oni.transform.lossyScale.x, 0.001f);
            Assert.AreEqual(2.2f, shape.height * oni.transform.lossyScale.y, 0.001f);
            Assert.AreEqual(5, oni.GetComponentsInChildren<Collider>(true).Length, "the capsule, the chest armour, the shoulder plates, the lower-body box and the arms box that comes out toward a door only (D-064)");
        }

        [UnityTest]
        public IEnumerator TheEyesDropWhenTheOniIsOutOfWind()
        {
            yield return Load(1);
            OniController oni = Object.FindObjectOfType<OniController>();
            GrayboxCharacterView view = oni.GetComponent<GrayboxCharacterView>();
            Vector3 fresh = view.Eyes.localScale;
            view.Apply(new CharacterPose { Mode = PoseMode.Exhausted }, 0f);
            Assert.Less(view.Eyes.localScale.x, fresh.x);
            view.Apply(new CharacterPose { Mode = PoseMode.Patrol }, 0f);
            Assert.AreEqual(fresh, view.Eyes.localScale);
        }

        [UnityTest]
        public IEnumerator TheOniStillChasesAndCatchesWithoutItsLook()
        {
            yield return Load(1);
            OniController[] onis = Object.FindObjectsOfType<OniController>();
            OniController oni = onis[0];
            for (int i = 1; i < onis.Length; i++)
            {
                onis[i].gameObject.SetActive(false);
            }

            GrayboxGame game = GrayboxGame.Instance;
            game.Health.MaxHealth = 999;
            game.Health.ResetHealth();
            game.Player.InputSource = new ScriptedPlayerInput();
            Time.captureFramerate = 60;

            GrayboxCharacterView view = oni.GetComponent<GrayboxCharacterView>();
            Object.DestroyImmediate(view.Shape);
            Object.DestroyImmediate(view.Eyes.gameObject);
            Object.DestroyImmediate(view);
            oni.RefreshViews();

            Vector3 c = game.Map.Get(new RoomId(1, 1)).Center;
            oni.enabled = false;
            game.Player.Teleport(c + Vector3.right * 4f + Vector3.up * 0.1f);
            game.Player.transform.rotation = Quaternion.LookRotation(Vector3.left, Vector3.up);
            for (int i = 0; i < 90; i++)
            {
                yield return null;
            }

            oni.ResetOni();
            oni.transform.position = c - Vector3.right * 4f + Vector3.up;
            oni.transform.rotation = Quaternion.LookRotation(Vector3.right, Vector3.up);
            Physics.SyncTransforms();
            int before = game.Health.CurrentHealth;
            oni.enabled = true;
            for (int i = 0; i < 180 && game.Health.CurrentHealth == before; i++)
            {
                yield return null;
            }

            Assert.Less(game.Health.CurrentHealth, before, "seen, chased and caught with no look at all");
        }

        [UnityTest]
        public IEnumerator PlayerMarkersComeFromTheViewAndStayHiddenFromTheirOwnCamera()
        {
            // The capsule marker is what players look like when the survivor model is off.
            GrayboxBootstrap.BodiesEnabled = false;
            yield return Load(2);
            GrayboxGame game = GrayboxGame.Instance;
            for (int i = 0; i < 2; i++)
            {
                PlayerRig rig = game.Players[i];
                PlayerRig other = game.Players[1 - i];
                GrayboxCharacterView view = rig.GetComponent<GrayboxCharacterView>();
                Assert.NotNull(view);
                Assert.AreSame(view.Shape, rig.Body);
                Assert.IsNull(rig.Body.GetComponent<Collider>());
                Assert.AreEqual(GrayboxLayers.FirstBody + i, rig.Body.layer);
                Assert.AreEqual(new Vector3(0f, 0.9f, 0f), rig.Body.transform.localPosition);
                float width = 2f * rig.Controller.Body.Radius;
                Assert.That(Vector3.Distance(new Vector3(width, 0.9f, width), rig.Body.transform.localScale), Is.LessThan(0.001f));
                Assert.IsFalse(Sees(rig.Camera, rig.Body.layer), "you do not see your own body");
                Assert.IsTrue(Sees(other.Camera, rig.Body.layer), "your teammate does");
            }
        }

        [UnityTest]
        public IEnumerator ASinglePlayerHasNoMarker()
        {
            yield return Load(1);
            PlayerRig rig = GrayboxGame.Instance.Players[0];
            Assert.IsNull(rig.Body);
            Assert.IsNull(rig.GetComponent<GrayboxCharacterView>());
        }
    }
}
