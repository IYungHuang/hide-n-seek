using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// The graybox look: a capsule sized from the <see cref="BodySpec"/>, plus a visor for the oni. No colliders, so
    /// removing or replacing it never changes the rules.
    /// </summary>
    public sealed class GrayboxCharacterView : MonoBehaviour, ICharacterView
    {
        public enum Kind { Oni, PlayerMarker }

        /// <summary>How much the visor shrinks while the oni is out of wind.</summary>
        public float ExhaustedEyeScale = 0.7f;

        public GameObject Shape { get; private set; }
        public Transform Eyes { get; private set; }

        private Vector3 eyeScale;
        private Kind kind;
        private float builtHeight;
        private float radius;

        public void Build(Kind kind, BodySpec body, Material bodyMaterial, Material eyeMaterial, int layer)
        {
            this.kind = kind;
            builtHeight = body.Height;
            radius = body.Radius;
            Shape = Part(PrimitiveType.Capsule, "Shape", bodyMaterial, layer);
            Shape.transform.localScale = new Vector3(body.Radius * 2f, body.Height * 0.5f, body.Radius * 2f);

            if (kind == Kind.PlayerMarker)
            {
                // The player's pivot is at its feet.
                Shape.transform.localPosition = new Vector3(0f, body.Height * 0.5f, 0f);
                return;
            }

            // A bright visor on the front (+Z) so it is obvious which way the oni is facing. The oni's pivot is its centre.
            GameObject eyes = Part(PrimitiveType.Cube, "Eyes", eyeMaterial, layer);
            eyes.transform.localPosition = new Vector3(0f, body.Height * 0.25f, body.Radius);
            eyeScale = new Vector3(body.Radius * 1.6f, body.Height * 0.07f, body.Radius * 0.4f);
            eyes.transform.localScale = eyeScale;
            Eyes = eyes.transform;
        }

        public void Apply(in CharacterPose pose, float deltaTime)
        {
            float height = pose.Height > 0f ? pose.Height : builtHeight;
            Shape.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
            if (kind == Kind.PlayerMarker)
            {
                Shape.transform.localPosition = new Vector3(0f, height * 0.5f, 0f);
            }
            else if (Eyes != null)
            {
                Eyes.localPosition = new Vector3(0f, height * 0.25f, radius);
            }

            if (Eyes != null)
            {
                Eyes.localScale = pose.Mode == PoseMode.Exhausted ? eyeScale * ExhaustedEyeScale : eyeScale;
            }
        }

        private GameObject Part(PrimitiveType type, string partName, Material material, int layer)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.name = partName;
            DestroyImmediate(part.GetComponent<Collider>());
            part.transform.SetParent(transform, false);
            part.layer = layer;
            part.GetComponent<Renderer>().sharedMaterial = material;
            return part;
        }
    }
}
