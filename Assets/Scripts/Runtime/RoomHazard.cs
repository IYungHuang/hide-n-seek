using UnityEngine;

namespace HideNSeek
{
    public class RoomHazard : MonoBehaviour
    {
        public float HiddenY = -0.85f;
        public float ActiveY = -0.55f;
        public float RiseSpeed = 5f;
        public float RetractSpeed = 0.8f;

        private Transform[] spikes;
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

            float targetY = active ? ActiveY : HiddenY;
            float step = (active ? RiseSpeed : RetractSpeed) * Time.deltaTime;

            foreach (Transform spike in spikes)
            {
                Vector3 local = spike.localPosition;
                local.y = Mathf.MoveTowards(local.y, targetY, step);
                spike.localPosition = local;
            }
        }
    }
}
