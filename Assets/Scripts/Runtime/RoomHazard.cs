using UnityEngine;

namespace HideNSeek
{
    public class RoomHazard : MonoBehaviour
    {
        public float HiddenY = -0.45f;
        public float ActiveY = 0.35f;
        public float RiseSpeed = 5f;
        public float RetractSpeed = 0.8f;

        private Transform[] spikes;
        private bool active;

        public bool IsActive => active;

        public void Setup(Transform[] spikeTransforms)
        {
            spikes = spikeTransforms;
            active = false;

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
