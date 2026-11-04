using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Thin adapter over Core <see cref="Vitality"/>. Every damage source goes through <see cref="Apply"/>;
    /// <see cref="TakeDamage"/> is the fixed-amount shortcut for spikes and tests.
    /// </summary>
    public class PlayerHealth : MonoBehaviour
    {
        public int MaxHealth = Vitality.DefaultMax;
        public float InvulnerabilitySeconds = 0f;

        public int CurrentHealth => vitality.Current;
        public bool IsCritical => vitality.IsCritical;
        public float Ratio => vitality.Ratio;
        public DamageEvent LastDamage { get; private set; }
        public float LastDamageTime { get; private set; } = -10f;
        public bool IsInvulnerable => Time.time < invulnerableUntil;

        private Vitality vitality = new Vitality();
        private float invulnerableUntil;
        private PlayerRig rig;

        private void Awake()
        {
            vitality.Reset(MaxHealth);
            rig = GetComponent<PlayerRig>();
        }

        public bool TakeDamage(int amount, string source)
        {
            return Apply(DamageEvent.Fixed(amount, source));
        }

        /// <summary>The single damage entry. Returns true when HP was removed.</summary>
        public bool Apply(DamageEvent damage)
        {
            if (damage.Amount <= 0 || vitality.IsDown || IsInvulnerable || (rig != null && !rig.IsInPlay))
            {
                return false;
            }

            if (vitality.Damage(damage.Amount) <= 0)
            {
                return false;
            }

            LastDamage = damage;
            LastDamageTime = Time.time;
            invulnerableUntil = Time.time + InvulnerabilitySeconds;

            if (GrayboxAudio.Instance != null)
            {
                GrayboxAudio.Instance.PlayDamage();
            }

            if (vitality.IsDown && GrayboxGame.Instance != null)
            {
                if (rig != null)
                {
                    GrayboxGame.Instance.OnPlayerDown(rig, damage.Source);
                }
                else
                {
                    GrayboxGame.Instance.OnPlayerDown(damage.Source);
                }
            }

            return true;
        }

        /// <summary>Restores HP and returns how much came back. Pure resource change: callers decide who may heal, and a player already at 0 stays down.</summary>
        public int Heal(int amount)
        {
            return vitality.Heal(amount);
        }

        /// <summary>Sets the health to <paramref name="hp"/> (at least 1) without damage effects: the same body on a new floor keeps what it had.</summary>
        public void SetCurrent(int hp)
        {
            vitality.Reset(MaxHealth);
            vitality.Damage(MaxHealth - Mathf.Clamp(hp, 1, MaxHealth));
            invulnerableUntil = 0f;
            LastDamageTime = -10f;
        }

        public void ResetHealth()
        {
            vitality.Reset(MaxHealth);
            invulnerableUntil = 0f;
            LastDamageTime = -10f;
        }
    }
}
