using UnityEngine;

namespace HideNSeek
{
    [RequireComponent(typeof(MeshCollider))]
    public class RoomTrigger : MonoBehaviour
    {
        public Room Room;

        private void Reset()
        {
            MeshCollider mesh = GetComponent<MeshCollider>();
            mesh.isTrigger = true;
        }

        private void OnTriggerEnter(Collider other)
        {
            PlayerPressure pressure = other.GetComponentInParent<PlayerPressure>();
            if (pressure != null)
            {
                pressure.EnterRoom(Room);
            }
        }

        private void OnTriggerExit(Collider other)
        {
            PlayerPressure pressure = other.GetComponentInParent<PlayerPressure>();
            if (pressure != null)
            {
                pressure.ExitRoom(Room);
            }
        }
    }
}
