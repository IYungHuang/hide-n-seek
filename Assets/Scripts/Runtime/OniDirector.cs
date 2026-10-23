using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Owns what every oni shares during a run (<see cref="OniIntel"/>) and moves it forward once per frame, before any
    /// oni thinks. Clearing it at round reset keeps belief and habits single-run data.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class OniDirector : MonoBehaviour
    {
        public OniIntel Intel { get; private set; }

        public void Setup(IMapLayout layout, BeliefTuning tuning, IRandom random)
        {
            Intel = new OniIntel(layout, tuning, random);
        }

        public void ResetRun()
        {
            Intel?.Reset();
        }

        private void Update()
        {
            if (Intel == null)
            {
                return;
            }

            if (GrayboxGame.Instance != null && (GrayboxGame.Instance.RoundOver || GrayboxGame.Instance.IsPaused))
            {
                return;
            }

            Intel.Advance(Time.deltaTime);
        }
    }
}
