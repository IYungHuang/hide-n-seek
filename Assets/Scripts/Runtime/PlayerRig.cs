using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>One player's body, state and camera. Out and escaped players stop affecting the world.</summary>
    public class PlayerRig : MonoBehaviour
    {
        public int Id;
        public PlayerController Controller;
        public PlayerHealth Health;
        public PlayerPressure Pressure;
        public PlayerStamina Stamina;
        public PlayerPeek Peek;
        public Camera Camera;
        public RoomMap Map;
        public Vector3 Spawn;

        /// <summary>Third-person marker other players see; hidden once this player is out or escaped.</summary>
        public GameObject Body;

        public PlayerStatus Status { get; private set; }
        public bool IsActive => Status == PlayerStatus.Alive;

        private CharacterController character;

        private CharacterController Character => character != null ? character : (character = GetComponent<CharacterController>());

        public void SetOut() => Retire(PlayerStatus.Out);

        public void SetEscaped() => Retire(PlayerStatus.Escaped);

        private void Retire(PlayerStatus status)
        {
            if (!IsActive)
            {
                return;
            }

            Status = status;
            if (Peek != null)
            {
                Peek.Tick(false);
            }

            Pressure.ResetAll();
            Pressure.enabled = false;
            Controller.Frozen = true;
            Character.enabled = false;
            if (Body != null)
            {
                Body.SetActive(false);
            }

            if (Map != null)
            {
                Map.RemoveDoorBody(Controller);
            }
        }

        public void ResetForRound()
        {
            Status = PlayerStatus.Alive;
            Controller.Frozen = false;
            Character.enabled = true;
            Pressure.enabled = true;
            Pressure.ResetAll();
            Health.ResetHealth();
            Stamina.ResetStamina();
            if (Body != null)
            {
                Body.SetActive(true);
            }

            if (Map != null)
            {
                Map.AddDoorBody(Controller);
            }

            Controller.Teleport(Spawn);
            transform.rotation = Quaternion.identity;
        }
    }
}
