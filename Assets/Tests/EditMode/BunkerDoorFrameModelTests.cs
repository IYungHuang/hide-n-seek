using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HideNSeek.Tests.EditMode
{
    /// <summary>The look of the doorway must agree with the posts that stop bodies: the model's clear opening is the designed 1.8 m (D-061 draft).</summary>
    [TestFixture]
    public class BunkerDoorFrameModelTests
    {
        private const string Path = "Assets/Art/Props/BunkerDoorFrame.fbx";
        private const float DoorWidth = 1.8f;

        [Test]
        public void TheFrameModelsJambsStandAtTheEdgesOfTheClearOpening()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Path);
            Assert.IsNotNull(model);
            // The nearest vertex to the doorway's axis beyond 0.7 m on each side, between knee and head height (below that is the
            // sill, above it the header): the face a body would meet.
            float left = float.MaxValue;
            float right = float.MaxValue;
            foreach (MeshFilter mf in model.GetComponentsInChildren<MeshFilter>(true))
            {
                foreach (Vector3 v in mf.sharedMesh.vertices)
                {
                    Vector3 p = mf.transform.localToWorldMatrix.MultiplyPoint3x4(v);
                    if (p.y < 0.3f || p.y > 2.5f || Mathf.Abs(p.x) < 0.7f)
                    {
                        continue;
                    }

                    if (p.x < 0f) left = Mathf.Min(left, -p.x); else right = Mathf.Min(right, p.x);
                }
            }

            Assert.AreEqual(DoorWidth, left + right, 0.02f, "opening between the jambs (left " + left + ", right " + right + ")");
        }
    }
}
