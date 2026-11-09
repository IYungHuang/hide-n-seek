using System;
using System.Collections.Generic;
using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    /// <summary>The smoke field: spreads by concentration, crosses openings, is drawn out by the abyss, rises, and stops sight (D-083).</summary>
    public class SmokeFieldTests
    {
        private const float Apothem = 6.25f;
        private static readonly RoomId A = new RoomId(0, 0);
        private static readonly RoomId B = new RoomId(1, 0);

        /// <summary>Six edges at 0, 60, ... degrees: edge 0 faces +x and edge 3 faces -x, so edge 0 of a room meets edge 3 of its neighbour.</summary>
        private static SmokeGrid Room()
        {
            List<(float X, float Z)> normals = new List<(float, float)>();
            for (int e = 0; e < 6; e++)
            {
                double angle = e * Math.PI / 3.0;
                normals.Add(((float)Math.Cos(angle), (float)Math.Sin(angle)));
            }

            return new SmokeGrid(Apothem, normals);
        }

        private static SmokeField Two(float vent)
        {
            SmokeField field = new SmokeField(vent);
            field.AddRoom(A, Room());
            field.AddRoom(B, Room());
            return field;
        }

        private static void Run(SmokeField field, float seconds, Action each = null)
        {
            int steps = (int)Math.Round(seconds / SmokeRules.StepSeconds);
            for (int i = 0; i < steps; i++)
            {
                each?.Invoke();
                field.Step(SmokeRules.StepSeconds);
            }
        }

        /// <summary>Room A filled: the canister pours for 20 s, then stops and the smoke is left <paramref name="settle"/> s to even out through the room.</summary>
        private static SmokeField FilledA(float vent = 0f, float settle = 60f)
        {
            SmokeField field = Two(vent);
            field.AddSource(1, A, 0f, 0f, SmokeRules.SourceRate);
            Run(field, 20f);
            field.RemoveSource(1);
            Run(field, settle);
            return field;
        }

        private static void OpenAB(SmokeField field, float width, float share = 1f)
        {
            field.ClearOpenings();
            field.Open(A, 0, B, 3, width, share);
        }

        private static float Flowed(float width, float share, float from, float to)
        {
            SmokeField field = FilledA();
            float before = 0f, after = 0f;
            float t = 0f;
            while (t < to - 1e-4f)
            {
                if (Math.Abs(t - from) < 1e-4f)
                {
                    before = field.TotalIn(B);
                }

                OpenAB(field, width, share);
                field.Step(SmokeRules.StepSeconds);
                t += SmokeRules.StepSeconds;
            }

            after = field.TotalIn(B);
            return after - before;
        }

        [Test]
        public void SmokeSpreadsFromThickToThin()
        {
            SmokeField field = Two(SmokeRules.VentRate);
            field.AddSource(1, A, 0f, 0f, SmokeRules.SourceRate);
            Run(field, 2f);
            float one = field.Density(A, 1f, 0f), two = field.Density(A, 2f, 0f), three = field.Density(A, 3f, 0f);
            Assert.Greater(three, 0f, "reaches 3 m");
            Assert.Greater(one, two);
            Assert.Greater(two, three);
        }

        [Test]
        public void AWallStopsSmoke()
        {
            SmokeField field = Two(SmokeRules.VentRate);
            field.AddSource(1, A, 5.5f, 0f, SmokeRules.SourceRate);
            Run(field, 10f);
            Assert.Greater(field.TotalIn(A), 1f);
            Assert.AreEqual(0f, field.TotalIn(B), "nothing crosses a wall, even right beside it");
        }

        [Test]
        public void AnOpeningRushesFirstThenSlows()
        {
            float first = Flowed(1.8f, 1f, 0f, 1f);
            SmokeField field = FilledA();
            float at4 = 0f, at5 = 0f;
            for (int i = 0; i < 50; i++)
            {
                OpenAB(field, 1.8f);
                field.Step(SmokeRules.StepSeconds);
                if (i == 39)
                {
                    at4 = field.TotalIn(B);
                }
            }

            at5 = field.TotalIn(B);
            float fifthSecond = at5 - at4;
            Assert.Greater(first, 0f);
            Assert.Greater(first, fifthSecond * 2f, "first second " + first.ToString("0.000") + ", fifth " + fifthSecond.ToString("0.000"));
        }

        [Test]
        public void AWiderOpeningPassesMore()
        {
            float narrow = Flowed(1.8f, 1f, 0f, 2f), wide = Flowed(2.3f, 1f, 0f, 2f);
            Assert.Greater(wide, narrow, "2.3 m " + wide.ToString("0.000") + " against 1.8 m " + narrow.ToString("0.000"));
        }

        [Test]
        public void AGratingPassesLessThanAnOpenDoor()
        {
            float grating = Flowed(1.8f, SmokeRules.GratingShare, 0f, 2f), open = Flowed(1.8f, 1f, 0f, 2f);
            Assert.Greater(grating, 0f);
            Assert.Less(grating, open);
        }

        [Test]
        public void TheAbyssDrawsSmokeOut()
        {
            SmokeField plain = FilledA(SmokeRules.VentRate, 5f), drawn = FilledA(SmokeRules.VentRate, 5f);
            int cell = drawn.GridOf(A).CellAt(Apothem - 0.25f, 0f);
            Assert.GreaterOrEqual(cell, 0);
            plain.ClearOpenings();
            plain.Step(SmokeRules.StepSeconds);
            drawn.ClearOpenings();
            drawn.OpenToAbyss(A, 0, 1.8f, 1f);
            drawn.Step(SmokeRules.StepSeconds);
            Assert.Less(drawn.GridOf(A)[cell], plain.GridOf(A)[cell], "the cell in the opening gives up smoke at once");
            // A canister burning 1.5 m from the opening, in the pull's reach: for 4 s, against the same without the abyss.
            SmokeField near = Two(SmokeRules.VentRate), kept = Two(SmokeRules.VentRate);
            near.AddSource(1, A, Apothem - 1.5f, 0f, SmokeRules.SourceRate);
            kept.AddSource(1, A, Apothem - 1.5f, 0f, SmokeRules.SourceRate);
            for (int i = 0; i < 40; i++)
            {
                kept.Step(SmokeRules.StepSeconds);
                near.ClearOpenings();
                near.OpenToAbyss(A, 0, 1.8f, 1f);
                near.Step(SmokeRules.StepSeconds);
            }

            Assert.Less(near.TotalIn(A), kept.TotalIn(A) * 0.8f, "drawn " + near.TotalIn(A).ToString("0.0") + ", only rising " + kept.TotalIn(A).ToString("0.0"));
        }

        [Test]
        public void NothingIsMadeOrLostInTheRoom()
        {
            SmokeField field = Two(0f);
            field.AddSource(1, A, 2f, 1f, SmokeRules.SourceRate);
            Run(field, 5f, () => OpenAB(field, 1.8f));
            field.RemoveSource(1);
            float start = field.Total;
            Assert.Greater(start, 10f);
            Run(field, 15f, () => OpenAB(field, 1.8f));
            Assert.AreEqual(start, field.Total, start * 1e-4f);
            Assert.Greater(field.TotalIn(B), start * 0.05f, "and some of it did cross");
        }

        [Test]
        public void StaysFiniteAndPositive()
        {
            SmokeField field = Two(SmokeRules.VentRate);
            for (int step = 0; step < 1200; step++)
            {
                if (step == 0)
                {
                    field.AddSource(1, A, 0f, 0f, SmokeRules.SourceRate);
                }

                if (step == 65)
                {
                    field.RemoveSource(1);
                }

                field.ClearOpenings();
                field.Open(A, 0, B, 3, 1.8f, 1f);
                if (step > 100)
                {
                    field.OpenToAbyss(B, 0, 2.3f, 1f);
                }

                field.Step(SmokeRules.StepSeconds);
                foreach (RoomId room in new[] { A, B })
                {
                    SmokeGrid grid = field.GridOf(room);
                    for (int i = 0; i < grid.Count; i++)
                    {
                        Assert.IsFalse(float.IsNaN(grid[i]) || float.IsInfinity(grid[i]), "finite at step " + step);
                        Assert.GreaterOrEqual(grid[i], 0f, "never negative at step " + step);
                    }
                }
            }
        }

        [Test]
        public void AnEmptyFieldIsIdle()
        {
            SmokeField field = Two(SmokeRules.VentRate);
            Assert.IsTrue(field.IsIdle);
            field.AddSource(1, A, 0f, 0f, SmokeRules.SourceRate);
            Assert.IsFalse(field.IsIdle);
            Run(field, 1f);
            field.Clear();
            Assert.IsTrue(field.IsIdle);
            Assert.AreEqual(0f, field.Total);
        }

        [Test]
        public void ThinSmokeIsGoneAndTheFieldIdlesAgain()
        {
            SmokeField field = Two(SmokeRules.VentRate);
            field.AddSource(1, A, 0f, 0f, SmokeRules.SourceRate);
            Run(field, SmokeRules.SourceSeconds);
            field.RemoveSource(1);
            Assert.IsFalse(field.IsIdle);
            Run(field, 150f);
            Assert.IsTrue(field.IsIdle, "left " + field.Total.ToString("0.0000"));
        }

        [Test]
        public void ThereIsNoSmokeOutsideTheWalls()
        {
            SmokeField field = Two(SmokeRules.VentRate);
            field.AddSource(1, A, 0f, 0f, SmokeRules.SourceRate);
            Run(field, 5f);
            Assert.AreEqual(0f, field.Density(A, 7f, 0f), "past the wall");
            Assert.AreEqual(-1, field.GridOf(A).CellAt(9f, 0f));
        }

        [Test]
        public void AClosedRoomBlocksSightAboutThirtyFiveSeconds()
        {
            SmokeField field = new SmokeField();
            field.AddRoom(A, Room());
            field.AddSource(1, A, 0f, 0f, SmokeRules.SourceRate);
            float blocked = 0f, first = -1f, last = -1f, t = 0f;
            for (int step = 0; step < 1200; step++)
            {
                if (t >= SmokeRules.SourceSeconds - 1e-4f)
                {
                    field.RemoveSource(1);
                }

                field.Step(SmokeRules.StepSeconds);
                t += SmokeRules.StepSeconds;
                float depth = 0f;
                for (float x = -3f; x < 3f; x += SmokeRules.SampleStep)
                {
                    depth += field.Density(A, x + SmokeRules.SampleStep * 0.5f, 0f) * SmokeRules.SampleStep;
                }

                if (SmokeRules.Blocks(depth))
                {
                    blocked += SmokeRules.StepSeconds;
                    last = t;
                    if (first < 0f)
                    {
                        first = t;
                    }
                }
            }

            Console.WriteLine("SMOKECAL SourceRate " + SmokeRules.SourceRate + " VentRate " + SmokeRules.VentRate + " blocked " + blocked.ToString("0.00") + " s, from "
                              + first.ToString("0.0") + " to " + last.ToString("0.0") + " s");
            Assert.GreaterOrEqual(blocked, 30f);
            Assert.LessOrEqual(blocked, 40f);
            Assert.LessOrEqual(first, 1.5f, "first blocked at " + first);
        }

        /// <summary>The same mass of smoke laid over a patch of room A next to edge 0, hot or cool (for the current's own rules: mass kept, no heat difference, no current through a shut door).</summary>
        private static SmokeField PatchBesideTheDoor(bool hot)
        {
            SmokeField field = Two(0f);
            for (float x = Apothem - 2.75f; x < Apothem; x += SmokeRules.CellSize)
            {
                for (float z = -1.25f; z <= 1.25f; z += SmokeRules.CellSize)
                {
                    field.Deposit(A, x, z, 1f, hot);
                }
            }

            return field;
        }

        private static SmokeField TwoWith(float vent, float jet, float current)
        {
            SmokeField field = new SmokeField(vent, SmokeRules.PlumeThinning, jet, current);
            field.AddRoom(A, Room());
            field.AddRoom(B, Room());
            return field;
        }

        /// <summary>The case that matters in play: a canister in the middle of room A pours for its time, an open 1.8 m door on A's edge 0 (6.25 m away), room B beyond.</summary>
        private static SmokeField CanisterAcrossTheRoom(float jet, float current, float seconds, out float inB5)
        {
            SmokeField field = TwoWith(SmokeRules.VentRate, jet, current);
            field.AddSource(1, A, 0f, 0f, SmokeRules.SourceRate);
            float t = 0f;
            inB5 = 0f;
            int steps = (int)Math.Round(seconds / SmokeRules.StepSeconds);
            for (int i = 0; i < steps; i++)
            {
                if (t >= SmokeRules.SourceSeconds - 1e-4f)
                {
                    field.RemoveSource(1);
                }

                OpenAB(field, 1.8f);
                field.Step(SmokeRules.StepSeconds);
                t += SmokeRules.StepSeconds;
                if (Math.Abs(t - 5f) < 0.05f)
                {
                    inB5 = field.TotalIn(B);
                }
            }

            return field;
        }

        private static float InB(SmokeField field, float x) => field.Density(B, -Apothem + x, 0f);

        [Test]
        public void AHotCanistersSmokeReachesTheNextRoom()
        {
            SmokeField full = CanisterAcrossTheRoom(SmokeRules.CeilingJetSpeed, SmokeRules.CurrentSpeed, 20f, out float full5);
            SmokeField asCool = CanisterAcrossTheRoom(0f, 0f, 20f, out float cool5);
            Console.WriteLine("SMOKECURRENT mass in B at 5 s: full " + full5.ToString("0.000") + ", hot as cool " + cool5.ToString("0.000")
                              + "; at 20 s: full " + full.TotalIn(B).ToString("0.000") + ", hot as cool " + asCool.TotalIn(B).ToString("0.000"));
            Assert.Greater(asCool.TotalIn(B), 0f);
            // The heat must add clearly to what plain diffusion already brings; how much is enough is judged on screen (the user, 2026-11-09:
            // the earlier 2x target was a number of ours, not of the physics).
            Console.WriteLine("SMOKENEXT mass in B at 20 s: full " + full.TotalIn(B).ToString("0.000") + ", hot as cool " + asCool.TotalIn(B).ToString("0.000"));
            Assert.Greater(full.TotalIn(B), asCool.TotalIn(B) * 1.2f, "full " + full.TotalIn(B).ToString("0.000") + ", hot as cool " + asCool.TotalIn(B).ToString("0.000"));
        }

        [Test]
        public void TheNextRoomSeesATongueOfSmoke()
        {
            SmokeField full = CanisterAcrossTheRoom(SmokeRules.CeilingJetSpeed, SmokeRules.CurrentSpeed, 20f, out _);
            SmokeField asCool = CanisterAcrossTheRoom(0f, 0f, 20f, out _);
            float h = InB(full, 2f), c = InB(asCool, 2f);
            Console.WriteLine("SMOKECURRENT density in B 2 m in on the axis at 20 s: full " + h.ToString("0.0000") + ", hot as cool " + c.ToString("0.0000"));
            Assert.Greater(h, c * 1.2f, "the heat brings a tongue of smoke in, more than diffusion alone");
        }

        [Test]
        public void TheCeilingJetKeepsTheMass()
        {
            SmokeField field = TwoWith(0f, SmokeRules.CeilingJetSpeed, SmokeRules.CurrentSpeed);
            field.AddSource(1, A, 1f, 0.5f, SmokeRules.SourceRate);
            Run(field, 3f);
            field.RemoveSource(1);
            float poured = SmokeRules.SourceRate * 3f;
            Assert.AreEqual(poured, field.Total, poured * 1e-3f);
            Run(field, 3f);
            Assert.AreEqual(poured, field.Total, poured * 1e-3f, "and hot smoke cooling keeps it too");
        }

        [Test]
        public void TheCeilingJetStopsAtWalls()
        {
            // A room with no openings and a canister by a wall: the jet pushes hot smoke into the wall, nothing leaves the grid.
            SmokeField field = new SmokeField(0f, 0f, 1.5f, SmokeRules.CurrentSpeed);
            field.AddRoom(A, Room());
            field.AddSource(1, A, Apothem - 0.75f, 0f, SmokeRules.SourceRate);
            Run(field, 6f);
            field.RemoveSource(1);
            float poured = SmokeRules.SourceRate * 6f;
            SmokeGrid grid = field.GridOf(A);
            Assert.AreEqual(poured, field.Total, poured * 1e-3f);
            Assert.AreEqual(0f, field.Density(A, Apothem + 1f, 0f));
            float sum = 0f;
            for (int i = 0; i < grid.Count; i++)
            {
                Assert.GreaterOrEqual(grid[i], 0f);
                sum += grid[i];
            }

            Assert.AreEqual(poured, sum * SmokeRules.CellSize * SmokeRules.CellSize, poured * 1e-3f, "all of it is in the room's own cells");
        }

        [Test]
        public void TheCurrentKeepsTheMass()
        {
            SmokeField field = PatchBesideTheDoor(true);
            float start = field.Total;
            Run(field, 8f, () => OpenAB(field, 1.8f));
            Assert.Greater(field.TotalIn(B), start * 0.05f, "a current did run");
            Assert.AreEqual(start, field.Total, start * 1e-4f);
        }

        [Test]
        public void NoCurrentWithoutAHeatDifference()
        {
            // Both sides are equally hot beside the door, so there is no current; room A also holds cool smoke, which only diffuses. What
            // reaches B beyond B's own mirrored patch must be what the same cool smoke does alone.
            SmokeField both = Two(0f), alone = Two(0f);
            for (float x = 3.5f; x < Apothem; x += SmokeRules.CellSize)
            {
                for (float z = -1.25f; z <= 1.25f; z += SmokeRules.CellSize)
                {
                    both.Deposit(A, x, z, 1f, true);
                    both.Deposit(B, -x, z, 1f, true);
                    both.Deposit(A, x, z, 0.5f, false);
                    alone.Deposit(A, x, z, 0.5f, false);
                }
            }

            Run(both, 3f, () => OpenAB(both, 1.8f));
            Run(alone, 3f, () => OpenAB(alone, 1.8f));
            float hotPatch = 36f; // B's own patch: 6 columns x 6 rows of mass 1
            float net = both.TotalIn(B);
            Console.WriteLine("SMOKECURRENT no difference: B holds " + net.ToString("0.000") + " (own hot patch " + hotPatch.ToString("0.000") + "), cool alone " + alone.TotalIn(B).ToString("0.000"));
            Assert.AreEqual(alone.TotalIn(B), net - hotPatch, alone.TotalIn(B) * 0.05f);
        }

        [Test]
        public void AShutDoorHasNoCurrent()
        {
            SmokeField field = PatchBesideTheDoor(true);
            Run(field, 3f, () => field.ClearOpenings());
            Assert.AreEqual(0f, field.TotalIn(B));
            SmokeField barred = PatchBesideTheDoor(true);
            Run(barred, 3f, () =>
            {
                barred.ClearOpenings();
                barred.Open(A, 0, B, 3, 1.8f, 0f);
            });
            Assert.AreEqual(0f, barred.TotalIn(B), "no share, no current");
        }

        [Test]
        public void SmokeCoolsOverTime()
        {
            SmokeField field = Two(0f);
            field.Deposit(A, 0f, 0f, 20f, true);
            Assert.AreEqual(1f, field.HotTotalIn(A) / field.TotalIn(A), 1e-4f);
            Run(field, 6f);
            float share = field.HotTotalIn(A) / field.TotalIn(A);
            Console.WriteLine("SMOKEHOT hot share after 6 s " + share.ToString("0.000"));
            Assert.AreEqual((float)Math.Exp(-1.0), share, (float)Math.Exp(-1.0) * 0.1f);
        }

        [Test]
        public void CoolingKeepsTheMass()
        {
            SmokeField field = Two(0f);
            field.Deposit(A, 1f, 1f, 20f, true);
            float start = field.Total;
            Run(field, 20f, () => OpenAB(field, 1.8f));
            Assert.AreEqual(start, field.Total, start * 1e-4f);
            Assert.Less(field.HotTotalIn(A) + field.HotTotalIn(B), start * 0.1f, "and most of it has cooled");
        }

        private static void Pour(SmokeField field, float seconds, float from)
        {
            field.AddSource(1, A, Apothem - from, 0f, SmokeRules.SourceRate);
            Run(field, seconds, () =>
            {
                field.ClearOpenings();
                field.OpenToAbyss(A, 0, 1.8f, 1f);
            });
        }

        [Test]
        public void SmokeLeavingForTheAbyssDriftsOutAndThins()
        {
            SmokeField field = Two(SmokeRules.VentRate);
            Pour(field, 3f, 1.5f);
            float d05 = field.PlumeDensity(A, Apothem + 0.5f, 0f), d2 = field.PlumeDensity(A, Apothem + 2f, 0f), d35 = field.PlumeDensity(A, Apothem + 3.5f, 0f);
            Console.WriteLine("SMOKEPLUME density 0.5 m " + d05.ToString("0.0000") + ", 2 m " + d2.ToString("0.0000") + ", 3.5 m " + d35.ToString("0.0000"));
            Assert.IsTrue(field.HasSource(1), "the canister is still pouring");
            Assert.Greater(d2, 0f, "smoke is out at 2 m");
            Assert.Greater(d05, d2);
            Assert.Greater(d2, d35);
            Assert.AreEqual(0f, field.PlumeDensity(A, Apothem + 2f, 3f), "beside the plume there is none");
            Assert.AreEqual(0f, field.PlumeDensity(A, Apothem + 4.5f, 0f), "past its end");
            Assert.AreEqual(0f, field.PlumeDensity(B, Apothem + 0.5f, 0f), "another room's frame has none");
            Assert.AreEqual(1, field.Plumes(A).Count);
        }

        [Test]
        public void ThePlumeConservesWhatLeavesTheRoom()
        {
            SmokeField field = new SmokeField(0f, 0f);
            field.AddRoom(A, Room());
            Pour(field, 2f, 1f);
            float poured = SmokeRules.SourceRate * 2f;
            float inRoom = field.TotalIn(A);
            Console.WriteLine("SMOKEPLUME poured " + poured.ToString("0.000") + ", room " + inRoom.ToString("0.000") + ", intake " + field.PlumeIntake.ToString("0.000")
                              + ", plume " + field.PlumeTotal(A).ToString("0.000") + ", lost " + field.PlumeLost.ToString("0.000"));
            Assert.Greater(field.PlumeIntake, poured * 0.05f, "a good part of it left");
            Assert.AreEqual(poured - inRoom, field.PlumeIntake, poured * 1e-3f, "what the room lost went into the plume");
            Assert.AreEqual(field.PlumeIntake, field.PlumeTotal(A) + field.PlumeLost, field.PlumeIntake * 1e-3f, "and the plume holds it or lost it off its end");
        }

        [Test]
        public void APlumeOutlivesItsShutDoorThenFades()
        {
            SmokeField field = Two(SmokeRules.VentRate);
            Pour(field, 3f, 1.5f);
            field.RemoveSource(1);
            field.ClearOpenings();
            Run(field, 0.5f);
            Assert.Greater(field.PlumeTotal(A), 0f, "smoke already out stays after the opening shuts");
            Assert.Greater(field.PlumeDensity(A, Apothem + 1f, 0f), 0f);
            Run(field, 10f);
            Assert.AreEqual(0f, field.PlumeTotal(A));
            Assert.AreEqual(0, field.Plumes(A).Count, "a plume with nothing left is dropped");
        }
    }
}
