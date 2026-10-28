using UnityEngine;

namespace HideNSeek
{
    public class ExitTrigger : MonoBehaviour
    {
        private void OnTriggerEnter(Collider other)
        {
            TryEscape(other);
        }

        private void OnTriggerStay(Collider other)
        {
            TryEscape(other);
        }

        private void TryEscape(Collider other)
        {
            if (ExitGate.Instance != null && !ExitGate.Instance.State.IsGateFullyOpen)
            {
                return;
            }

            PlayerRig rig = other.GetComponentInParent<PlayerRig>();
            if (rig != null && GrayboxGame.Instance != null && rig.Controller.enabled)
            {
                GrayboxGame.Instance.PlayerEscaped(rig);
            }
        }
    }
}
