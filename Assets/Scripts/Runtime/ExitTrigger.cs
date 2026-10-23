using UnityEngine;

namespace HideNSeek
{
    public class ExitTrigger : MonoBehaviour
    {
        private void OnTriggerEnter(Collider other)
        {
            if (other.GetComponentInParent<PlayerController>() != null && GrayboxGame.Instance != null)
            {
                GrayboxGame.Instance.Win();
            }
        }
    }
}
