using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Physical metallic decoy canister thrown by the player.
    /// Bounces across rooms and generates a NoiseLog sound event upon impact, luring nearby Onis.
    /// </summary>
    [RequireComponent(typeof(Rigidbody), typeof(SphereCollider))]
    public class ThrowableCanister : MonoBehaviour
    {
        private Rigidbody rb;
        private bool hasClattered;
        private RoomMap map;

        public static ThrowableCanister Launch(Vector3 origin, Vector3 velocity, RoomMap roomMap)
        {
            GameObject obj = new GameObject("DecoyCanister");
            obj.transform.position = origin;

            ThrowableCanister can = obj.AddComponent<ThrowableCanister>();
            can.map = roomMap;
            can.BuildVisuals();
            can.rb.linearVelocity = velocity;
            can.rb.angularVelocity = Random.insideUnitSphere * 15f;
            return can;
        }

        private void BuildVisuals()
        {
            rb = GetComponent<Rigidbody>();
            rb.mass = 1.2f;
            rb.collisionDetectionMode = CollisionDetectionMode.Continuous;

            SphereCollider col = GetComponent<SphereCollider>();
            col.radius = 0.16f;

            GameObject cyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cyl.transform.SetParent(transform, false);
            cyl.transform.localScale = new Vector3(0.14f, 0.22f, 0.14f);

            Material mat = new Material(Shader.Find("Standard"))
            {
                name = "CanisterMat",
                color = new Color(0.8f, 0.82f, 0.85f)
            };
            mat.SetFloat("_Metallic", 0.9f);
            mat.SetFloat("_Glossiness", 0.75f);
            cyl.GetComponent<MeshRenderer>().sharedMaterial = mat;
            Destroy(cyl.GetComponent<Collider>());

            // Yellow warning band
            GameObject band = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            band.transform.SetParent(transform, false);
            band.transform.localScale = new Vector3(0.145f, 0.06f, 0.145f);
            Material bandMat = new Material(Shader.Find("Standard"))
            {
                name = "BandMat",
                color = new Color(1f, 0.75f, 0.1f)
            };
            band.GetComponent<MeshRenderer>().sharedMaterial = bandMat;
            Destroy(band.GetComponent<Collider>());

            Destroy(gameObject, 6f);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (hasClattered) return;
            hasClattered = true;

            if (GrayboxAudio.Instance != null)
            {
                GrayboxAudio.Instance.PlayCanClatter();
            }

            if (map != null && map.NoiseLog != null)
            {
                Room room = map.Nearest(transform.position);
                if (room != null)
                {
                    RoomId roomId = RoomMap.ToId(room);
                    map.NoiseLog.Add(roomId, roomId, 42f, transform.position, null);
                }
            }
        }
    }
}
