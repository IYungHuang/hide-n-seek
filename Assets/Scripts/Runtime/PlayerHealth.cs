using UnityEngine;

namespace HideNSeek
{
    public class PlayerHealth : MonoBehaviour
    {
        public int MaxHealth = 3;
        public float InvulnerabilitySeconds = 1.2f;

        public int CurrentHealth { get; private set; }
        public float LastDamageTime { get; private set; } = -10f;
        public bool IsInvulnerable => Time.time < invulnerableUntil;

        private float invulnerableUntil;
        private PlayerRig rig;

        private void Awake()
        {
            CurrentHealth = MaxHealth;
            rig = GetComponent<PlayerRig>();
        }

        public bool TakeDamage(int amount, string source)
        {
            if (amount <= 0 || CurrentHealth <= 0 || IsInvulnerable || (rig != null && !rig.IsActive))
            {
                return false;
            }

            CurrentHealth = Mathf.Max(0, CurrentHealth - amount);
            LastDamageTime = Time.time;
            invulnerableUntil = Time.time + InvulnerabilitySeconds;

            if (GrayboxAudio.Instance != null)
            {
                GrayboxAudio.Instance.PlayDamage();
            }

            if (CurrentHealth <= 0 && GrayboxGame.Instance != null)
            {
                if (rig != null)
                {
                    GrayboxGame.Instance.OnPlayerDown(rig, source);
                }
                else
                {
                    GrayboxGame.Instance.OnPlayerDown(source);
                }
            }

            return true;
        }

        public void Heal(int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            CurrentHealth = Mathf.Min(MaxHealth, CurrentHealth + amount);
        }

        public void ResetHealth()
        {
            CurrentHealth = MaxHealth;
            invulnerableUntil = 0f;
            LastDamageTime = -10f;
        }
    }
}
