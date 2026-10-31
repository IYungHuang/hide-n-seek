using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// One player's held-Tab status readout: how far it is open (0-1) and the key sounds. It only opens while the
    /// player is alive, the maze is running and nobody has a hand on them, so menus, pause and a struggle never show it.
    /// </summary>
    public sealed class StatusDisplay : MonoBehaviour
    {
        /// <summary>Seconds from a line to the full panel.</summary>
        public const float OpenSeconds = 0.1f;

        private PlayerRig rig;

        /// <summary>0 = closed, 1 = fully open.</summary>
        public float Open { get; private set; }

        /// <summary>The player wants it open and may have it.</summary>
        public bool Wanted { get; private set; }

        private PlayerRig Rig => rig != null ? rig : (rig = GetComponent<PlayerRig>());

        private bool MayShow()
        {
            PlayerRig r = Rig;
            GrayboxGame game = GrayboxGame.Instance;
            if (r == null || game == null || !r.IsActive || !game.IsSimulationRunning)
            {
                return false;
            }

            return r.Grab == null || !r.Grab.IsBusy;
        }

        private void Update()
        {
            PlayerRig r = Rig;
            Tick(r != null && r.Controller != null && r.Controller.StatusHeld, Time.unscaledDeltaTime);
        }

        public void Tick(bool held, float dt)
        {
            if (!MayShow())
            {
                Wanted = false;
                Open = 0f;
                return;
            }

            Wanted = held;
            float before = Open;
            if (PlayerCameraBob.ReduceMotion || Core.CrtScreen.SimplifiedFx)
            {
                Open = held ? 1f : 0f;
            }
            else
            {
                Open = Mathf.Clamp01(Open + (held ? dt : -dt) / OpenSeconds);
            }

            GrayboxAudio audio = GrayboxAudio.Instance;
            if (audio != null)
            {
                if (before <= 0f && Open > 0f) audio.PlayDispOn();
                else if (before > 0f && Open <= 0f) audio.PlayDispOff();
            }
        }
    }
}
