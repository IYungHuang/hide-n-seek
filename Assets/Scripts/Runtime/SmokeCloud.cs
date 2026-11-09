using System.Collections.Generic;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// A burning smoke canister (D-083): a source that pours <see cref="Core.SmokeRules.SourceRate"/> into the smoke field of the room it lies
    /// in for <see cref="Core.SmokeRules.SourceSeconds"/>, then goes. It carries no radius and no time of its own: where the smoke goes and
    /// what it hides is the field's (<see cref="SmokeAir"/>). It hangs under its room, so it goes with the room when the room moves or turns.
    /// </summary>
    public class SmokeCloud : MonoBehaviour
    {
        /// <summary>The canisters that are burning.</summary>
        public static readonly List<SmokeCloud> ActiveClouds = new List<SmokeCloud>();

        private SmokeAir air;
        private Room room;
        private int handle;
        private float poured;

        /// <summary>How long it has been pouring (s of play).</summary>
        public float Age => poured;

        /// <summary>The room it lies in (its frame is the one the field's grid is in).</summary>
        public Room Room => room;

        /// <summary>
        /// A canister bursts at <paramref name="position"/>. In a room's air it burns there; over the abyss or in the gap between rooms that
        /// are apart it falls and makes no smoke (null).
        /// </summary>
        public static SmokeCloud Create(Vector3 position)
        {
            SmokeAir air = SmokeAir.Current;
            if (air == null || !air.TryRoomAt(position, out Room room, out Vector3 local))
            {
                return null;
            }

            GameObject obj = new GameObject("TacticalSmokeCloud");
            obj.transform.SetParent(room.transform, false);
            obj.transform.localPosition = local;
            SmokeCloud cloud = obj.AddComponent<SmokeCloud>();
            cloud.air = air;
            cloud.room = room;
            cloud.handle = air.AddSource(room, local);
            return cloud;
        }

        private void OnEnable()
        {
            ActiveClouds.Add(this);
        }

        private void OnDisable()
        {
            ActiveClouds.Remove(this);
            if (air != null)
            {
                air.RemoveSource(handle);
            }
        }

        private void Update()
        {
            GrayboxGame game = GrayboxGame.Instance;
            if (game == null || !game.IsSimulationRunning)
            {
                return;
            }

            // The room may have moved under it: the point is kept in the room's frame, which is the one the field's cell is in.
            air.MoveSource(handle, room, transform.localPosition);
            poured += Time.deltaTime;
            if (poured >= Core.SmokeRules.SourceSeconds)
            {
                Destroy(gameObject);
            }
        }
    }
}
