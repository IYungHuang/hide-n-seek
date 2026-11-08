using UnityEngine;

namespace HideNSeek
{
    public class RoomHazard : MonoBehaviour
    {
        public float HiddenY = -0.92f;
        public float ActiveY = -0.62f;
        public float RiseSpeed = 5f;
        public float RetractSpeed = 0.8f;

        private Transform[] spikes;
        private Room room;
        private bool active;
        private readonly System.Collections.Generic.HashSet<object> requesters = new System.Collections.Generic.HashSet<object>();

        public bool IsActive => active;

        /// <summary>Each player says whether their own cycle wants the spikes up; the room's spikes stay up while any of them does.</summary>
        public void Request(object who, bool raised)
        {
            if (raised)
            {
                requesters.Add(who);
            }
            else
            {
                requesters.Remove(who);
            }

            active = requesters.Count > 0;
        }

        public void Setup(Transform[] spikeTransforms)
        {
            spikes = spikeTransforms;
            active = false;
            requesters.Clear();

            if (spikes == null)
            {
                return;
            }

            foreach (Transform spike in spikes)
            {
                Vector3 local = spike.localPosition;
                local.y = HiddenY;
                spike.localPosition = local;
            }
        }

        public void SetActiveState(bool value)
        {
            active = value;
        }

        private void Update()
        {
            if (spikes == null)
            {
                return;
            }

            float step = (active ? RiseSpeed : RetractSpeed) * Time.deltaTime;
            if (room == null)
            {
                room = GetComponentInParent<Room>();
            }

            foreach (Transform spike in spikes)
            {
                // The spikes in a dead zone (D-082) stay down whatever the room does.
                bool up = active && (room == null || !room.IsDeadZone(spike.position));
                Vector3 local = spike.localPosition;
                local.y = Mathf.MoveTowards(local.y, up ? ActiveY : HiddenY, up ? step : RetractSpeed * Time.deltaTime);
                spike.localPosition = local;
            }
        }
    }
}
