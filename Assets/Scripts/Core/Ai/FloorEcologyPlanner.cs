using System.Collections.Generic;

namespace HideNSeek.Core
{
    /// <summary>Deterministic spawn descriptor emitted by <see cref="FloorEcologyPlanner"/>.</summary>
    public readonly struct PlannedEcologySpawn
    {
        public readonly EcologyCharacterId CharacterId;
        public readonly EntityFaction Faction;
        public readonly RoomId SpawnRoom;
        public RoomId Room => SpawnRoom;
        public readonly EntityEcologyProfile Profile;

        public PlannedEcologySpawn(
            EcologyCharacterId characterId,
            EntityFaction faction,
            RoomId spawnRoom,
            EntityEcologyProfile profile)
        {
            CharacterId = characterId;
            Faction = faction;
            SpawnRoom = spawnRoom;
            Profile = profile;
        }
    }

    /// <summary>
    /// Plans non-Oni ecological spawns (DivineDegraded + DegradedPatient) for a floor
    /// while strictly honoring <see cref="EntityEcologyProfile.MaxActiveEntitiesPerFloor"/> (6)
    /// and avoiding the survivor spawn room.
    /// </summary>
    public static class FloorEcologyPlanner
    {
        public static List<PlannedEcologySpawn> PlanFloor(
            int floor,
            int existingOniCount,
            IReadOnlyList<RoomId> allRooms,
            RoomId spawnRoom,
            RoomId chapelRoom,
            RoomId quarantineRoom,
            IRandom rng)
        {
            var planned = new List<PlannedEcologySpawn>();
            int clampedFloor = floor < EntityEcologyProfile.MinFloor
                ? EntityEcologyProfile.MinFloor
                : (floor > EntityEcologyProfile.MaxFloor ? EntityEcologyProfile.MaxFloor : floor);
            int clampedOni = existingOniCount < 0 ? 0 : existingOniCount;
            int remainingBudget = EntityEcologyProfile.MaxActiveEntitiesPerFloor - clampedOni;

            if (remainingBudget <= 0 || allRooms == null || allRooms.Count == 0)
            {
                return planned;
            }

            // Collect deduplicated candidate rooms, excluding spawnRoom whenever any alternative exists.
            var nonSpawnRooms = new List<RoomId>(allRooms.Count);
            bool chapelValid = false;
            bool quarantineValid = false;

            for (int i = 0; i < allRooms.Count; i++)
            {
                RoomId room = allRooms[i];
                if (room == chapelRoom && room != spawnRoom)
                {
                    chapelValid = true;
                }

                if (room == quarantineRoom && room != spawnRoom)
                {
                    quarantineValid = true;
                }

                if (room != spawnRoom && !ContainsRoom(nonSpawnRooms, room))
                {
                    nonSpawnRooms.Add(room);
                }
            }

            // Fallback: only allow spawnRoom when no other room exists on the floor.
            if (nonSpawnRooms.Count == 0)
            {
                nonSpawnRooms.Add(allRooms[0]);
            }

            // Floor roster targets:
            // F1-3: up to 1 Church + up to 2 Patients
            // F4-5: up to 1 Church + up to 2 Patients
            // F6-8: up to 2 Church + up to 2 Patients
            // F9-12: up to 2 Church (TallNun + DarkPriest for 3-way infighting) + up to 1 Patient
            int targetChurch;
            int targetPatients;
            if (clampedFloor <= 3)
            {
                targetChurch = 1;
                targetPatients = 2;
            }
            else if (clampedFloor <= 5)
            {
                targetChurch = 1;
                targetPatients = 2;
            }
            else if (clampedFloor <= 8)
            {
                targetChurch = 2;
                targetPatients = 2;
            }
            else
            {
                targetChurch = 2;
                targetPatients = 1;
            }

            // Allocate slots within remainingBudget:
            // Ensure primary Church and primary Patient are represented first, then fill secondary slots.
            int churchCount = 0;
            int patientCount = 0;

            if (targetChurch > 0 && remainingBudget > 0)
            {
                churchCount++;
                remainingBudget--;
            }

            if (targetPatients > 0 && remainingBudget > 0)
            {
                patientCount++;
                remainingBudget--;
            }

            while (churchCount < targetChurch && remainingBudget > 0)
            {
                churchCount++;
                remainingBudget--;
            }

            while (patientCount < targetPatients && remainingBudget > 0)
            {
                patientCount++;
                remainingBudget--;
            }

            var usedRooms = new List<RoomId>(churchCount + patientCount);

            // Spawn Church (DivineDegraded) entities.
            if (churchCount > 0)
            {
                EntityEcologyProfile churchProfile = EntityEcologyProfile.For(EntityFaction.DivineDegraded, clampedFloor);
                EcologyCharacterId firstChurchId = PickChurchPrimary(rng);
                EcologyCharacterId secondChurchId = firstChurchId == EcologyCharacterId.TallNun_v1
                    ? EcologyCharacterId.DarkPriest_v1
                    : EcologyCharacterId.TallNun_v1;

                RoomId firstChurchRoom = chapelValid
                    ? chapelRoom
                    : PickRoom(nonSpawnRooms, usedRooms, excludedPreferred: default, hasExcludedPreferred: false, rng);
                usedRooms.Add(firstChurchRoom);
                planned.Add(new PlannedEcologySpawn(firstChurchId, EntityFaction.DivineDegraded, firstChurchRoom, churchProfile));

                if (churchCount >= 2)
                {
                    RoomId secondChurchRoom = PickRoom(nonSpawnRooms, usedRooms, excludedPreferred: default, hasExcludedPreferred: false, rng);
                    usedRooms.Add(secondChurchRoom);
                    planned.Add(new PlannedEcologySpawn(secondChurchId, EntityFaction.DivineDegraded, secondChurchRoom, churchProfile));
                }
            }

            // Spawn Patient (DegradedPatient) entities.
            if (patientCount > 0)
            {
                EntityEcologyProfile patientProfile = EntityEcologyProfile.For(EntityFaction.DegradedPatient, clampedFloor);
                EcologyCharacterId firstPatientId = PickPatientPrimary(rng);
                EcologyCharacterId secondPatientId = firstPatientId == EcologyCharacterId.HeavyMalePatient_v1
                    ? EcologyCharacterId.HeavyFemalePatient_v1
                    : EcologyCharacterId.HeavyMalePatient_v1;

                RoomId firstPatientRoom = quarantineValid && !ContainsRoom(usedRooms, quarantineRoom)
                    ? quarantineRoom
                    : PickRoom(nonSpawnRooms, usedRooms, chapelRoom, chapelValid, rng);
                usedRooms.Add(firstPatientRoom);
                planned.Add(new PlannedEcologySpawn(firstPatientId, EntityFaction.DegradedPatient, firstPatientRoom, patientProfile));

                if (patientCount >= 2)
                {
                    RoomId secondPatientRoom = PickRoom(nonSpawnRooms, usedRooms, chapelRoom, chapelValid, rng);
                    usedRooms.Add(secondPatientRoom);
                    planned.Add(new PlannedEcologySpawn(secondPatientId, EntityFaction.DegradedPatient, secondPatientRoom, patientProfile));
                }
            }

            return planned;
        }

        private static EcologyCharacterId PickChurchPrimary(IRandom rng)
        {
            if (rng != null && rng.NextInt(2) == 1)
            {
                return EcologyCharacterId.DarkPriest_v1;
            }

            return EcologyCharacterId.TallNun_v1;
        }

        private static EcologyCharacterId PickPatientPrimary(IRandom rng)
        {
            if (rng != null && rng.NextInt(2) == 1)
            {
                return EcologyCharacterId.HeavyFemalePatient_v1;
            }

            return EcologyCharacterId.HeavyMalePatient_v1;
        }

        private static RoomId PickRoom(
            List<RoomId> candidates,
            List<RoomId> usedRooms,
            RoomId excludedPreferred,
            bool hasExcludedPreferred,
            IRandom rng)
        {
            // Tier 1: unused room that is not the excludedPreferred room (e.g. chapel for patients).
            var pool = new List<RoomId>(candidates.Count);
            for (int i = 0; i < candidates.Count; i++)
            {
                RoomId r = candidates[i];
                if (!ContainsRoom(usedRooms, r) && (!hasExcludedPreferred || r != excludedPreferred))
                {
                    pool.Add(r);
                }
            }

            // Tier 2: any unused non-spawn room.
            if (pool.Count == 0)
            {
                for (int i = 0; i < candidates.Count; i++)
                {
                    RoomId r = candidates[i];
                    if (!ContainsRoom(usedRooms, r))
                    {
                        pool.Add(r);
                    }
                }
            }

            // Tier 3: any non-spawn room (reuse allowed when floor has very few rooms).
            if (pool.Count == 0)
            {
                pool.AddRange(candidates);
            }

            int idx = rng != null ? rng.NextInt(pool.Count) : 0;
            return pool[idx];
        }

        private static bool ContainsRoom(List<RoomId> rooms, RoomId target)
        {
            for (int i = 0; i < rooms.Count; i++)
            {
                if (rooms[i] == target)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
