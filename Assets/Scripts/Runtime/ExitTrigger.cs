using UnityEngine;

namespace HideNSeek
{
    public class ExitTrigger : MonoBehaviour
    {
        private void OnTriggerEnter(Collider other)
        {
            PlayerRig rig = other.GetComponentInParent<PlayerRig>();
            if (rig != null && GrayboxGame.Instance != null)
            {
                GrayboxGame.Instance.PlayerEscaped(rig);
            }
        }
    }
}
