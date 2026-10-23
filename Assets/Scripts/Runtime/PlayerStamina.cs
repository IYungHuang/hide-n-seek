using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>Engine holder for the player's stamina pool and per-run stat modifiers. Reset every round (D-016).</summary>
    public class PlayerStamina : MonoBehaviour
    {
        public StaminaTuning Tuning = new StaminaTuning();

        public Stamina Pool { get; private set; }
        public StatModifiers Modifiers { get; } = new StatModifiers();

        public int InjuryCount => Injuries.Count(Modifiers);

        private void Awake()
        {
            EnsurePool();
        }

        public Stamina EnsurePool()
        {
            return Pool ?? (Pool = new Stamina(Tuning));
        }

        public void ApplyInjury(string source)
        {
            Injuries.Apply(Modifiers, source);
        }

        public void ResetStamina()
        {
            EnsurePool().Reset();
            Modifiers.Clear();
        }
    }
}
