using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>A move cracks walls instead of building doors, and enough blows break one into a hole (D-082).</summary>
    public class CrackedWallPlayTests : GrabArenaTests
    {
        private RoomMap map;
        private PlayerRig player;
        private ScriptedPlayerInput scripted;

        [TearDown]
        public void CrackTearDown()
        {
            GrayboxBootstrap.StartFloor = 1;
            GrayboxBootstrap.SeedOverride = null;
            GrayboxBootstrap.PropsEnabled = false;
            Time.timeScale = 1f;
        }

        private IEnumerator LoadFloor(int floor, ulong seed)
        {
            GrayboxBootstrap.StartFloor = floor;
            GrayboxBootstrap.SeedOverride = seed;
            yield return Load(1);
            game = GrayboxGame.Instance;
            map = game.Map;
            foreach (OniController each in Object.FindObjectsOfType<OniController>())
            {
                each.gameObject.SetActive(false);
            }

            player = game.Players[0];
            scripted = new ScriptedPlayerInput();
            player.Controller.InputSource = scripted;
            player.Pressure.SetSafeSeconds(100000f);
        }

        private ArrangedLayout Layout => (ArrangedLayout)map.Layout;

        /// <summary>By hand (graphics, HIDENSEEK_SHOTS): the wall through the player's own eyes as it takes kicks, and the hole after. Looking at them is the check.</summary>
        [UnityTest, Explicit("writes screenshots; run by name with graphics")]
        public IEnumerator CrackShots()
        {
            string folder = System.Environment.GetEnvironmentVariable("HIDENSEEK_SHOTS");
            Assert.IsFalse(string.IsNullOrEmpty(folder), "set HIDENSEEK_SHOTS");
            yield return LoadFloor(3, 11UL);
            (Room room, int edge) = FindWall(true);
            CrackedWall crack = Crack(room, edge);
            Vector3 mid = crack.Midpoint;
            Vector3 inward = -crack.Normal;
            inward.y = 0f;
            player.Controller.MoveTo(new Vector3(mid.x, room.Center.y, mid.z) + inward.normalized * 2.4f + Vector3.up * 0.05f);
            player.transform.rotation = Quaternion.LookRotation(-inward);
            Physics.SyncTransforms();
            yield return Seconds(0.3f);
            Debug.Log($"CRACKSHOT zone 1 m in front {room.IsDeadZone(mid + inward.normalized * 1f)} behind {room.IsDeadZone(mid - inward.normalized * 1f)} shown {crack.IsShown}");
            Shot(folder, "crack_0");
            Vector3 along = Vector3.Cross(Vector3.up, inward.normalized);
            Vector3 kickHeight = new Vector3(mid.x, room.Center.y + 1.0f, mid.z) + inward.normalized * 0.1f;
            for (int i = 1; i <= 4; i++)
            {
                // Two places, as two kickers or a kicker who moved: two craters.
                crack.TakeBlow(CrackRules.KickMomentum, CrackRules.KickLoudness, kickHeight + along * (i <= 2 ? -0.35f : 0.4f) + Vector3.up * (i <= 2 ? 0f : 0.3f), player.Controller);
                // A kick's interval: whatever a blow knocked off has fallen by the next.
                yield return Seconds(CrackRules.KickSeconds);
                if (i % 2 == 0)
                {
                    Shot(folder, "crack_" + i);
                }
            }

            crack.TakeBlow(CrackRules.KickMomentum, CrackRules.KickLoudness, mid, player.Controller);
            yield return Seconds(0.25f);
            Shot(folder, "crack_broken");
            yield return Seconds(1.5f);
            // The sign that hung on it is on the floor now.
            player.Camera.transform.localEulerAngles = new Vector3(35f, 0f, 0f);
            yield return null;
            Shot(folder, "crack_sign_down");
        }

        /// <summary>
        /// Whether the cracks fight the wall or the sign for depth (they sit 2-3 mm off the plug, the sign 5 mm, with no depth offset): the cracked,
        /// kicked wall seen from near to far and from square to grazing, each pose twice with the eye moved 2 mm, as the player's own camera
        /// settings render it. Looking at the pairs is the check; <c>CRACKFIGHT</c> logs the mean pixel change of each pair.
        /// </summary>
        [UnityTest, Explicit("writes screenshots; run by name with a graphics device and HIDENSEEK_SHOTS set")]
        public IEnumerator CrackDepthShots()
        {
            string folder = System.Environment.GetEnvironmentVariable("HIDENSEEK_SHOTS");
            Assert.IsFalse(string.IsNullOrEmpty(folder), "set HIDENSEEK_SHOTS");
            yield return LoadFloor(3, 11UL);
            (Room room, int edge) = FindWall(true);
            CrackedWall crack = Crack(room, edge);
            Vector3 mid = crack.Midpoint;
            Vector3 inward = -crack.Normal;
            inward.y = 0f;
            inward.Normalize();
            Vector3 along = Vector3.Cross(Vector3.up, inward);
            Vector3 kickHeight = new Vector3(mid.x, room.Center.y + 1.0f, mid.z) + inward * 0.1f;
            for (int i = 0; i < 4; i++)
            {
                crack.TakeBlow(CrackRules.KickMomentum, CrackRules.KickLoudness, kickHeight + along * (i < 2 ? -0.35f : 0.4f), player.Controller);
            }

            yield return Seconds(1f);
            Camera main = player.Camera;
            Camera eye = new GameObject("DepthEye").AddComponent<Camera>();
            eye.CopyFrom(main);
            eye.enabled = false;
            Vector3 look = new Vector3(mid.x, room.Center.y + 1.4f, mid.z);
            // (metres out from the wall, metres along it): square near, square far, then more and more grazing.
            Vector2[] poses = { new Vector2(2f, 0f), new Vector2(7f, 0f), new Vector2(4f, 3f), new Vector2(1.5f, 4f), new Vector2(0.6f, 4.5f) };
            for (int p = 0; p < poses.Length; p++)
            {
                Vector3 at = look + inward * poses[p].x + along * poses[p].y + Vector3.up * 0.2f;
                byte[] first = null;
                for (int k = 0; k < 2; k++)
                {
                    eye.transform.position = at + along * (0.002f * k);
                    eye.transform.LookAt(look);
                    RenderTexture target = new RenderTexture(960, 540, 24);
                    eye.targetTexture = target;
                    eye.Render();
                    RenderTexture.active = target;
                    Texture2D image = new Texture2D(960, 540, TextureFormat.RGB24, false);
                    image.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
                    image.Apply();
                    RenderTexture.active = null;
                    eye.targetTexture = null;
                    byte[] pixels = image.GetRawTextureData();
                    if (k == 0)
                    {
                        first = pixels;
                        System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, $"depth_{p}.png"), image.EncodeToPNG());
                    }
                    else
                    {
                        System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, $"depth_{p}_moved.png"), image.EncodeToPNG());
                        long sum = 0;
                        int big = 0;
                        for (int b = 0; b < pixels.Length; b++)
                        {
                            int d = System.Math.Abs(pixels[b] - first[b]);
                            sum += d;
                            big += d > 60 ? 1 : 0;
                        }

                        Debug.Log($"CRACKFIGHT pose {p} out {poses[p].x} along {poses[p].y} distance {Vector3.Distance(at, look):F1} mean change {sum / (float)pixels.Length:F2} channels changed by more than 60: {big}");
                    }

                    Object.Destroy(target);
                    Object.Destroy(image);
                }
            }

            Object.Destroy(eye.gameObject);
        }

        [UnityTest]
        public IEnumerator ABlowOnTheSignKnocksItOffABlowBesideItDoesNot()
        {
            yield return LoadFloor(3, 11UL);
            (Room room, int edge) = FindWall(true);
            CrackedWall crack = Crack(room, edge);
            Renderer sign = room.Edges[edge].Panels.GetComponentsInChildren<Renderer>().First(r => r.name.StartsWith("Decal_Sector"));
            Vector3 inward = -crack.Normal;
            inward.y = 0f;
            inward.Normalize();
            Vector3 along = Vector3.Cross(Vector3.up, inward);
            // Beside the plate: well to its side, at kick height.
            Vector3 beside = sign.transform.position + along * (sign.transform.lossyScale.x * 0.5f + 0.4f) * (Vector3.Dot(sign.transform.position - crack.Midpoint, along) > 0f ? -1f : 1f);
            beside.y = room.Center.y + 1.0f;
            crack.TakeBlow(CrackRules.KickMomentum, CrackRules.KickLoudness, beside + inward * 0.1f, player.Controller);
            yield return null;
            Assert.IsTrue(sign.enabled, "a blow beside the sign leaves it hanging");
            Assert.AreEqual(0, Object.FindObjectsOfType<Rigidbody>().Count(b => b.name == "FallenSign"));
            crack.TakeBlow(CrackRules.KickMomentum, CrackRules.KickLoudness, sign.transform.position + inward * 0.1f, player.Controller);
            yield return Seconds(1.5f);
            Assert.IsFalse(sign.enabled, "a blow on the sign tears it off");
            Rigidbody fallen = Object.FindObjectsOfType<Rigidbody>().FirstOrDefault(b => b.name == "FallenSign");
            Assert.IsNotNull(fallen, "it is a loose plate now");
            // Fallen at the foot of a standing wall, a 1.1 m plate comes to rest leaning on it or lying flat.
            Debug.Log($"SIGNDOWN centre {fallen.position.y - room.Center.y:F2} m over the floor, tipped {Vector3.Angle(fallen.transform.forward, Vector3.up):F0} deg from flat, speed {fallen.linearVelocity.magnitude:F2}");
            Assert.Less(fallen.position.y, room.Center.y + sign.transform.lossyScale.y * 0.5f + 0.2f, "down from where it hung");
            Assert.Less(fallen.linearVelocity.magnitude, 0.05f, "and at rest");
            Assert.IsFalse(crack.IsBroken, "the wall itself still stands");
        }

        [UnityTest]
        public IEnumerator AHangingSignStaysASquarePlate()
        {
            yield return LoadFloor(3, 11UL);
            (Room room, int edge) = FindWall(true);
            CrackedWall crack = Crack(room, edge);
            for (int i = 0; i < 4; i++)
            {
                crack.TakeBlow(CrackRules.KickMomentum, CrackRules.KickLoudness, crack.Midpoint, player.Controller);
            }

            yield return Seconds(0.2f);
            int checkedSigns = 0;
            foreach (Renderer sign in room.Edges[edge].Panels.GetComponentsInChildren<Renderer>())
            {
                if (!sign.name.StartsWith("Decal_Sector"))
                {
                    continue;
                }

                checkedSigns++;
                Vector3 across = sign.transform.TransformVector(Vector3.right);
                Vector3 up = sign.transform.TransformVector(Vector3.up);
                float corner = Vector3.Angle(across, up);
                Vector3 normal = sign.transform.forward;
                Debug.Log($"SIGNSHAPE corner {corner:F2} deg, width {across.magnitude:F3} height {up.magnitude:F3}, tilt {Vector3.SignedAngle(Vector3.up, up, normal):F1} deg");
                Assert.AreEqual(90f, corner, 0.5f, "the plate keeps square corners as it hangs (no shear)");
                Assert.AreEqual(across.magnitude, up.magnitude, 0.01f, "and its size");
                Transform body = sign.transform.Find("Decal_Plate");
                Assert.IsNotNull(body, "the sign has a steel body behind its face");
                float thickness = body.TransformVector(Vector3.forward).magnitude;
                Debug.Log($"SIGNSHAPE plate thickness {thickness * 1000f:F1} mm, corner {Vector3.Angle(body.TransformVector(Vector3.right), body.TransformVector(Vector3.up)):F2} deg");
                Assert.AreEqual(WallVisualApplier.SignPlateThickness, thickness, 0.0005f);
            }

            Assert.Greater(checkedSigns, 0, "the wall has a sign");
        }

        /// <summary>
        /// The plug is 1 cm thinner than the walls beside it, so their faces stand 5 mm proud of it and the sign hangs exactly at their face: a
        /// plate that swung past the plug's end went into the wall beside it and was cut off along the wall's end (the user's recording,
        /// 2026-11-09). Hanging from either upper corner, it stops where its corner meets the wall beside.
        /// </summary>
        [UnityTest]
        public IEnumerator AHangingSignStopsAtTheWallBeside([Values(-1f, 1f)] float side)
        {
            yield return LoadFloor(3, 11UL);
            (Room room, int edge) = FindWall(true);
            CrackedWall crack = Crack(room, edge);
            var signsField = typeof(CrackedWall).GetField("signs", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var list = (System.Collections.IList)signsField.GetValue(crack);
            Assert.Greater(list.Count, 0, "the wall has a sign");
            foreach (object sag in list)
            {
                sag.GetType().GetField("Side").SetValue(sag, side);
            }

            // Just short of breaking: the most the plate hangs.
            crack.TakeBlow(CrackRules.WallStrength + CrackRules.MomentumFloor - 1f, CrackRules.KickLoudness, crack.Midpoint, player.Controller);
            yield return Seconds(1f);
            Assert.IsFalse(crack.IsBroken);
            RoomEdgePanels panels = room.Edges[edge].Panels;
            Vector3 along = Vector3.Cross(Vector3.up, panels.OutwardLocal).normalized;
            float half = panels.Width * 0.5f;
            foreach (Renderer sign in panels.GetComponentsInChildren<Renderer>())
            {
                if (!sign.name.StartsWith("Decal_Sector"))
                {
                    continue;
                }

                float tilt = Vector3.Angle(Vector3.up, sign.transform.up);
                float widest = 0f;
                foreach (Vector2 c in new[] { new Vector2(-0.5f, -0.5f), new Vector2(0.5f, -0.5f), new Vector2(0.5f, 0.5f), new Vector2(-0.5f, 0.5f) })
                {
                    Vector3 local = panels.transform.InverseTransformPoint(sign.transform.TransformPoint(c.x, c.y, 0f));
                    widest = Mathf.Max(widest, Mathf.Abs(Vector3.Dot(local - panels.ClosedMidLocal, along)));
                }

                Debug.Log($"SIGNREACH side {side} tilt {tilt:F1} deg, widest corner {widest:F3} m from the plug's middle, plug half width {half:F3}");
                Assert.LessOrEqual(widest, half + 0.002f, "no corner of the plate reaches past the plug into the wall beside it");
                Assert.Greater(tilt, 1f, "it still hangs askew");
            }
        }

        /// <summary>
        /// Hung from the upper corner near the wall beside it, a plate meets that wall after about a degree and looks bolted on straight (the
        /// user, 2026-11-09: "歪 1.4 度看不出有被擠壞"); each hangs from the corner it can swing furthest from, so every one shows the squeeze.
        /// </summary>
        [UnityTest]
        public IEnumerator EverySignHangsVisiblyAskew([Values(11UL, 12UL, 13UL, 14UL)] ulong seed)
        {
            yield return LoadFloor(3, seed);
            (Room room, int edge) = FindWall(true);
            CrackedWall crack = Crack(room, edge);
            crack.TakeBlow(CrackRules.WallStrength + CrackRules.MomentumFloor - 1f, CrackRules.KickLoudness, crack.Midpoint, player.Controller);
            yield return Seconds(1f);
            int checkedSigns = 0;
            foreach (Renderer sign in room.Edges[edge].Panels.GetComponentsInChildren<Renderer>())
            {
                if (!sign.name.StartsWith("Decal_Sector"))
                {
                    continue;
                }

                checkedSigns++;
                float tilt = Vector3.Angle(Vector3.up, sign.transform.up);
                Debug.Log($"SIGNTILT seed {seed} tilt {tilt:F1} deg");
                Assert.Greater(tilt, 10f, "the plate hangs visibly askew from a wall about to give");
            }

            Assert.Greater(checkedSigns, 0, "the wall has a sign");
        }

        [UnityTest]
        public IEnumerator ABreakRaisesDust()
        {
            yield return LoadFloor(3, 11UL);
            (Room room, int edge) = FindWall(true);
            CrackedWall crack = Crack(room, edge);
            crack.TakeBlow(CrackRules.WallStrength + CrackRules.MomentumFloor, CrackRules.KickLoudness, crack.Midpoint, player.Controller);
            yield return null;
            ParticleSystem dust = Object.FindObjectsOfType<ParticleSystem>().FirstOrDefault(p => p.name == "RubbleDust");
            Assert.IsNotNull(dust, "the break raises a cloud of dust");
            Assert.IsTrue(dust.isPlaying);
            yield return Seconds(RubbleDust.DustSeconds + 1.2f);
            Assert.IsFalse(Object.FindObjectsOfType<ParticleSystem>().Any(p => p.name == "RubbleDust"), "and it settles");
        }

        [UnityTest]
        public IEnumerator RubbleDustIsOnlyALook()
        {
            yield return LoadFloor(3, 11UL);
            (Room room, int edge) = FindWall(true);
            CrackedWall crack = Crack(room, edge);
            crack.TakeBlow(CrackRules.WallStrength + CrackRules.MomentumFloor, CrackRules.KickLoudness, crack.Midpoint, player.Controller);
            yield return null;
            Assert.IsTrue(game.Air.IsIdle, "the dust is not in the smoke field: nothing is hidden by it");
            ParticleSystem dust = Object.FindObjectsOfType<ParticleSystem>().FirstOrDefault(p => p.name == "RubbleDust");
            Assert.IsNotNull(dust, "but it is there to see");
            ParticleSystem.Particle[] puffs = new ParticleSystem.Particle[dust.main.maxParticles];
            int count = dust.GetParticles(puffs);
            Assert.Greater(count, 0);
            Assert.LessOrEqual(count, SmokeView.PourPerSecond * 0.25f + 1, "about a quarter of one second of a canister's puffs");
            for (int i = 0; i < count; i++)
            {
                Assert.LessOrEqual(puffs[i].startColor.a, Mathf.RoundToInt(RubbleDust.MaxAlpha * 255f), "thin: never more than " + RubbleDust.MaxAlpha + " at the start");
            }

            Assert.IsTrue(game.Air.IsIdle);
            yield return Seconds(RubbleDust.DustSeconds + 0.5f);
            Assert.IsFalse(Object.FindObjectsOfType<ParticleSystem>().Any(p => p.name == "RubbleDust" && p.particleCount > 0), "and it is gone in a moment");
        }

        [UnityTest]
        public IEnumerator TheGritStaysUntilTheRoundIsReset()
        {
            yield return LoadFloor(3, 11UL);
            (Room room, int edge) = FindWall(true);
            CrackedWall crack = Crack(room, edge);
            Vector3 mid = crack.Midpoint;
            crack.TakeBlow(CrackRules.WallStrength + CrackRules.MomentumFloor, CrackRules.KickLoudness, mid, player.Controller);
            yield return Seconds(RubbleDust.DustSeconds + 1.2f);
            Transform[] grit = Object.FindObjectsOfType<Transform>().Where(t => t.name == "RubbleGrit").ToArray();
            Assert.AreEqual(2, grit.Length, "a layer of grit on either side of the wall");
            Vector3 normal = Flat(crack.Normal).normalized;
            float[] off = new float[grit.Length];
            for (int i = 0; i < grit.Length; i++)
            {
                Room on = grit[i].GetComponentInParent<Room>();
                Assert.IsNotNull(on, "it lies under its room, so it moves with it");
                Assert.AreEqual(on.Center.y, grit[i].position.y, 0.02f, "on the floor");
                // Its middle is half its depth in front of its own room's face, which is up to two panels' thickness from this panel's middle.
                off[i] = Vector3.Dot(Flat(grit[i].position - mid), normal);
                Debug.Log($"RUBBLEGRIT {on.name} {off[i]:F2} m across the wall from this panel's middle");
                Assert.That(Mathf.Abs(off[i]), Is.InRange(RubbleDust.GritDepth * 0.5f - 0.15f, RubbleDust.GritDepth * 0.5f + 0.55f), "in front of the wall");
            }

            Assert.Less(off[0] * off[1], 0f, "one on each side");

            game.ResetRound();
            yield return null;
            Assert.IsFalse(Object.FindObjectsOfType<Transform>().Any(t => t.name == "RubbleGrit"), "the round reset sweeps it away");
            Assert.AreEqual(0, RubbleDust.Count);
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        private void Shot(string folder, string file)
        {
            Camera camera = player.Camera;
            RenderTexture target = new RenderTexture(960, 540, 24);
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            Texture2D image = new Texture2D(960, 540, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
            image.Apply();
            RenderTexture.active = null;
            camera.targetTexture = null;
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, file + ".png"), image.EncodeToPNG());
            Object.Destroy(target);
            Object.Destroy(image);
        }

        /// <summary>The first edge (rooms and edges in a fixed order) that is a wall with a plug to crack; with or without a room across it.</summary>
        private (Room Room, int Edge) FindWall(bool roomAcross)
        {
            foreach (Room room in Object.FindObjectsOfType<Room>().OrderBy(r => r.Coord.x).ThenBy(r => r.Coord.y))
            {
                RoomId id = RoomMap.ToId(room);
                for (int e = 0; e < 6; e++)
                {
                    ResolvedEdge edge = Layout.Edges(id)[e];
                    if (edge.State == EdgeState.Wall && edge.Across.HasValue == roomAcross && room.Edges[e] != null && room.Edges[e].Panels != null)
                    {
                        return (room, e);
                    }
                }
            }

            Assert.Fail("no wall to crack");
            return default;
        }

        private CrackedWall Crack(Room room, int edge)
        {
            map.RoomDoors.SetCracked(RoomMap.ToId(room), edge, true);
            game.Reconfig.SyncCracks();
            CrackedWall crack = map.Cracks.Single(c => c.Room == room && c.LocalEdge == edge);
            crack.Dock();
            return crack;
        }

        private static float StandingHeight(PhysicalProp piece, float floorY) => piece.GetComponentInChildren<Collider>().bounds.max.y - floorY;

        [UnityTest]
        public IEnumerator ABrokenWallLeavesTwentyToThirtyPieces()
        {
            yield return LoadFloor(3, 11UL);
            (Room room, int edge) = FindWall(true);
            CrackedWall crack = Crack(room, edge);
            crack.TakeBlow(CrackRules.WallStrength + CrackRules.MomentumFloor, CrackRules.KickLoudness, crack.Midpoint, player.Controller);
            yield return null;
            Assert.IsTrue(crack.IsBroken);
            // A piece is the room's side layer of its panel (RubbleRules.LayerShare of the thickness).
            float thickness = room.Edges[edge].Panels.Thickness * RubbleRules.LayerShare;
            Assert.That(Rubble.All.Count, Is.InRange(20, 30));
            float lightest = float.MaxValue, heaviest = 0f;
            foreach (PhysicalProp piece in Rubble.All)
            {
                Assert.AreEqual(PropKind.Rubble, piece.Spec.Kind);
                Assert.IsTrue(piece.Spec.StepOver);
                MeshFilter filter = piece.GetComponent<MeshFilter>();
                float volume = 0f;
                Vector3[] v = filter.sharedMesh.vertices;
                int[] t = filter.sharedMesh.triangles;
                for (int i = 0; i < t.Length; i += 3)
                {
                    volume += Vector3.Dot(v[t[i]], Vector3.Cross(v[t[i + 1]], v[t[i + 2]])) / 6f;
                }

                // Unity's triangles are clockwise from outside, so the signed volume of the mesh comes out negative.
                Assert.AreEqual(RubbleRules.ConcreteDensity * Mathf.Abs(volume), piece.Spec.Mass, piece.Spec.Mass * 0.01f, "mass is density times the prism's volume");
                Assert.AreEqual(thickness, piece.GetComponent<MeshFilter>().sharedMesh.bounds.size.z, 1e-4f);
                Assert.LessOrEqual(piece.GetComponent<MeshFilter>().sharedMesh.bounds.size.x, RubbleRules.MaxPieceSize);
                Assert.LessOrEqual(piece.GetComponent<MeshFilter>().sharedMesh.bounds.size.y, RubbleRules.MaxPieceSize);
                lightest = Mathf.Min(lightest, piece.Spec.Mass);
                heaviest = Mathf.Max(heaviest, piece.Spec.Mass);
            }

            Debug.Log($"RUBBLE count {Rubble.All.Count} mass {lightest:F1}..{heaviest:F1} kg");
        }

        [UnityTest]
        public IEnumerator ThePiecesComeToRestLowEnoughToStepOver([Values(11UL, 12UL, 13UL, 14UL)] ulong seed)
        {
            yield return LoadFloor(3, seed);
            (Room room, int edge) = FindWall(true);
            CrackedWall crack = Crack(room, edge);
            float floorY = room.Center.y;
            crack.TakeBlow(CrackRules.WallStrength + CrackRules.MomentumFloor, CrackRules.KickLoudness, crack.Midpoint, player.Controller);
            yield return Seconds(4f);
            float highest = 0f;
            foreach (PhysicalProp piece in Rubble.All)
            {
                Assert.Less(piece.Body.linearVelocity.magnitude, 0.05f, "at rest");
                highest = Mathf.Max(highest, StandingHeight(piece, floorY));
            }

            Debug.Log($"RUBBLEHEIGHT seed {seed} pieces {Rubble.All.Count} highest top {highest:F3} m over the floor");
            Assert.LessOrEqual(highest, RigidCharacter.MaxStep, "the pile can be stepped over");
        }

        [UnityTest]
        public IEnumerator RubbleIsNoObstacleForTheNavigation()
        {
            yield return LoadFloor(3, 11UL);
            (Room room, int edge) = FindWall(true);
            CrackedWall crack = Crack(room, edge);
            int Blocks() => Layout.Rooms.Sum(id => map.PropsIn(id).Count);
            int before = Blocks();
            crack.TakeBlow(CrackRules.WallStrength + CrackRules.MomentumFloor, CrackRules.KickLoudness, crack.Midpoint, player.Controller);
            yield return Seconds(3f);
            Assert.Greater(Rubble.All.Count, 0);
            Assert.AreEqual(before, Blocks(), "no piece is a block of the rooms' navigation");
        }

        [UnityTest]
        public IEnumerator APlayerWalksThroughTheRubble()
        {
            yield return LoadFloor(3, 11UL);
            (Room room, int edge) = FindWall(true);
            CrackedWall crack = Crack(room, edge);
            Vector3 mid = crack.Midpoint;
            Vector3 normal = crack.Normal;
            crack.TakeBlow(CrackRules.WallStrength + CrackRules.MomentumFloor, CrackRules.KickLoudness, mid, player.Controller);
            yield return Seconds(3f);
            Vector3 start = mid - normal * 2f;
            Teleport(player.Controller, new Vector3(start.x, room.Center.y + 0.1f, start.z));
            player.transform.rotation = Quaternion.LookRotation(normal);
            Physics.SyncTransforms();
            yield return null;
            scripted.Current = new PlayerInputFrame { MoveY = 1f };
            yield return Until(() => Vector3.Dot(player.Controller.PhysicalPosition - mid, normal) > 1.5f, 6f, "the player to be through");
            scripted.Current = default;
        }

        [UnityTest]
        public IEnumerator ARunIntoAPieceIsHeardAWalkIsNot()
        {
            yield return LoadFloor(3, 11UL);
            (Room room, int edge) = FindWall(true);
            CrackedWall crack = Crack(room, edge);
            crack.TakeBlow(CrackRules.WallStrength + CrackRules.MomentumFloor, CrackRules.KickLoudness, crack.Midpoint, player.Controller);
            yield return Seconds(3f);
            Vector3 centre = room.Center;
            foreach (bool run in new[] { false, true })
            {
                // One piece, lying still in the open, and the player coming at it along a line.
                PhysicalProp piece = Rubble.All.OrderBy(p => Mathf.Abs(p.Spec.Mass - 25f)).First();
                Vector3 at = new Vector3(centre.x, room.Center.y + 0.2f, centre.z) + (run ? Vector3.right : Vector3.left) * 1.5f;
                piece.Apply(new PropState { Position = at, Rotation = Quaternion.identity });
                yield return Seconds(1.5f);
                int before = map.NoiseLog.TotalAdded;
                Vector3 from = piece.transform.position + Vector3.back * 3f;
                Teleport(player.Controller, new Vector3(from.x, room.Center.y + 0.1f, from.z));
                player.transform.rotation = Quaternion.LookRotation(Vector3.forward);
                Physics.SyncTransforms();
                yield return null;
                // Walk is the walking gait (2.8 m/s); without it the default gait is the run.
                scripted.Current = new PlayerInputFrame { MoveY = 1f, Walk = !run, Sprint = run };
                yield return Seconds(run ? 1.0f : 1.8f);
                scripted.Current = default;
                int heard = map.NoiseLog.TotalAdded - before;
                Debug.Log($"RUBBLENOISE run {run} piece {piece.Spec.Mass:F1} kg noises {heard}");
                if (run)
                {
                    Assert.Greater(heard, 0, "a run into a piece is heard");
                }
                else
                {
                    Assert.AreEqual(0, heard, "a walk into a piece is not");
                }
            }
        }

        [UnityTest]
        public IEnumerator ARoundResetTakesEveryPieceAway()
        {
            yield return LoadFloor(3, 11UL);
            (Room room, int edge) = FindWall(true);
            CrackedWall crack = Crack(room, edge);
            crack.TakeBlow(CrackRules.WallStrength + CrackRules.MomentumFloor, CrackRules.KickLoudness, crack.Midpoint, player.Controller);
            yield return Seconds(1f);
            Assert.Greater(Rubble.All.Count, 0);
            game.ResetRound();
            yield return null;
            Assert.AreEqual(0, Rubble.All.Count);
            Assert.AreEqual(0, PhysicalProps.All.Count(p => p is PhysicalProp prop && prop.Spec.Kind == PropKind.Rubble));
            Assert.AreEqual(0, Object.FindObjectsOfType<Transform>().Count(t => t.name.StartsWith("Rubble_")));
        }

        [UnityTest]
        public IEnumerator ABodyAgainstTheWallIsNotThrown()
        {
            yield return LoadFloor(3, 11UL);
            (Room room, int edge) = FindWall(true);
            CrackedWall crack = Crack(room, edge);
            Vector3 mid = crack.Midpoint;
            Vector3 normal = crack.Normal;
            // Its capsule 0.26 m off the face (the face is half a plug's thickness from the middle).
            float half = room.Edges[edge].Panels.Thickness * 0.5f;
            Vector3 start = mid - normal * (half + 0.26f);
            Teleport(player.Controller, new Vector3(start.x, room.Center.y + 0.1f, start.z));
            player.transform.rotation = Quaternion.LookRotation(normal);
            Physics.SyncTransforms();
            yield return Seconds(0.3f);
            // From the far side, so every piece is thrown at the player.
            crack.TakeBlow(CrackRules.WallStrength + CrackRules.MomentumFloor, CrackRules.KickLoudness, mid + normal * 0.5f, null);
            float fastest = 0f;
            float end = Time.time + 1f;
            while (Time.time < end)
            {
                yield return null;
                fastest = Mathf.Max(fastest, player.Controller.PlanarVelocity.magnitude);
            }

            Debug.Log($"RUBBLETHROW fastest planar speed {fastest:F2} m/s");
            Assert.Less(fastest, 1.5f);
        }

        [UnityTest]
        public IEnumerator ACrackFacingNothingOnlyLeavesPiecesOnItsRoomsSide()
        {
            yield return LoadFloor(3, 11UL);
            (Room room, int edge) = FindWall(false);
            CrackedWall crack = Crack(room, edge);
            Vector3 mid = crack.Midpoint;
            Vector3 normal = crack.Normal;
            crack.TakeBlow(CrackRules.WallStrength + CrackRules.MomentumFloor, CrackRules.KickLoudness, mid - normal * 0.3f, player.Controller);
            yield return null;
            Assert.That(Rubble.All.Count, Is.InRange(10, 15));
            yield return Seconds(3f);
            foreach (PhysicalProp piece in Rubble.All)
            {
                bool outside = Vector3.Dot(piece.transform.position - mid, normal) > 0.5f;
                Assert.IsFalse(outside && piece.transform.position.y > AbyssRules.FallY, "nothing is left hanging over the abyss: " + piece.name);
            }
        }

        [UnityTest]
        public IEnumerator AGelThrowsThePiecesFurtherThanAKick()
        {
            float[] mean = new float[2];
            for (int how = 0; how < 2; how++)
            {
                yield return LoadFloor(3, 11UL);
                (Room room, int edge) = FindWall(true);
                CrackedWall crack = Crack(room, edge);
                Vector3 mid = crack.Midpoint;
                Vector3 normal = crack.Normal;
                Vector3 face = mid - normal * (room.Edges[edge].Panels.Thickness * 0.5f + 0.01f);
                face.y = room.Center.y + CrackRules.GelStickHeight;
                if (how == 0)
                {
                    crack.TakeBlow(CrackRules.WallStrength + CrackRules.MomentumFloor, CrackRules.KickLoudness, face, player.Controller);
                }
                else
                {
                    player.Pressure.SetSafeSeconds(100000f);
                    Teleport(player.Controller, new Vector3(mid.x, room.Center.y + 0.1f, mid.z) - normal * 6f);
                    BreachGel.Create(crack, face, -normal, room.transform, player);
                    yield return Seconds(CrackRules.GelFuseSeconds + 0.5f);
                    Assert.IsTrue(crack.IsBroken || !map.Cracks.Contains(crack), "the gel broke it");
                }

                yield return Seconds(3f);
                Assert.Greater(Rubble.All.Count, 0);
                mean[how] = Rubble.All.Average(p => Mathf.Abs(Vector3.Dot(p.transform.position - mid, normal)));
            }

            Debug.Log($"RUBBLEGEL mean distance from the wall: kick {mean[0]:F2} m, gel {mean[1]:F2} m");
            Assert.Greater(mean[1], mean[0], "the blast throws them further than a kick pushes");
        }

        private static bool InBlock(WallBlock block, Vector3 p)
        {
            float dx = p.x - block.CenterX, dz = p.z - block.CenterZ;
            float along = dx * block.AxisX + dz * block.AxisZ;
            float across = -dx * block.AxisZ + dz * block.AxisX;
            return Mathf.Abs(along) <= block.HalfLength && Mathf.Abs(across) <= block.HalfWidth;
        }

        private IEnumerator Until(System.Func<bool> done, float gameSeconds, string what)
        {
            float start = Time.time;
            while (!done())
            {
                Assert.Less(Time.time - start, gameSeconds, "timed out waiting for " + what);
                yield return null;
            }
        }

        private IEnumerator RunOneMove()
        {
            int done = game.Reconfig.Done;
            Time.timeScale = 4f;
            game.Reconfig.TriggerNow();
            yield return Until(() => game.Reconfig.Done > done && game.Reconfig.Phase == ReconfigPhase.Idle, 60f, "the move to finish");
            Time.timeScale = 1f;
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
        }

        [UnityTest]
        public IEnumerator AMoveThatCutsTheWayCracksAWallInsteadOfBuildingADoor()
        {
            int cracked = 0;
            for (ulong seed = 11; seed < 19 && cracked == 0; seed++)
            {
                yield return LoadFloor(3, seed);
                yield return RunOneMove();
                foreach (Room room in Object.FindObjectsOfType<Room>())
                {
                    foreach (RoomEdge edge in room.Edges)
                    {
                        Assert.IsFalse(edge != null && edge.DoorBuiltLater, "a move builds no doors on the way");
                    }
                }

                RoomId exit = game.Reconfig != null ? RoomMap.ToId(ExitGate.Instance.ExitRoom) : default;
                Assert.AreEqual(Layout.Rooms.Count, ArrangementConnectivity.RoomsThatReach(Layout, map.RoomDoors, exit).Count, "everyone can still walk to the exit");
                cracked += map.Cracks.Count;
                foreach (CrackedWall crack in map.Cracks)
                {
                    Assert.IsTrue(map.RoomDoors.Cracked(RoomMap.ToId(crack.Room), crack.LocalEdge));
                }
            }

            Assert.Greater(cracked, 0, "some move on some seed cracks a wall");
        }

        [UnityTest]
        public IEnumerator ACrackShowsOnlyOnceTheRoomsHaveDocked()
        {
            yield return LoadFloor(3, 21UL);
            (Room room, int edge) = FindWall(true);
            game.Reconfig.TriggerNow();
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.AreNotEqual(ReconfigPhase.Idle, game.Reconfig.Phase);
            map.RoomDoors.SetCracked(RoomMap.ToId(room), edge, true);
            game.Reconfig.SyncCracks();
            CrackedWall crack = map.Cracks.Single();
            yield return null;
            yield return null;
            Assert.IsFalse(crack.IsShown, "a crack made by a move waits for the rooms to dock");
            Assert.IsFalse(crack.IsHittable);
            crack.Dock();
            yield return null;
            Assert.IsTrue(crack.IsShown);
            Assert.IsFalse(crack.IsHittable, "still not while the floor moves");
        }

        [UnityTest]
        public IEnumerator BlowsAddUpToABreak()
        {
            yield return LoadFloor(3, 22UL);
            (Room room, int edge) = FindWall(true);
            CrackedWall crack = Crack(room, edge);
            yield return null;
            Assert.IsTrue(crack.IsShown);
            crack.TakeBlow(CrackRules.MomentumFloor, 0.8f, crack.Midpoint, null);
            Assert.AreEqual(0f, crack.Damage, "a blow at the floor does nothing");
            for (int i = 0; i < 4; i++)
            {
                crack.TakeBlow(CrackRules.KickMomentum, 0.8f, crack.Midpoint, null);
            }

            Assert.IsFalse(crack.IsBroken);
            Assert.AreEqual(4f * CrackRules.Damage(CrackRules.KickMomentum), crack.Damage, 1e-3f);
            crack.TakeBlow(CrackRules.KickMomentum, 0.8f, crack.Midpoint, null);
            Assert.IsTrue(crack.IsBroken);
        }

        [UnityTest]
        public IEnumerator TwoPlayersKickingBreakItOnce()
        {
            yield return LoadFloor(3, 23UL);
            (Room room, int edge) = FindWall(true);
            CrackedWall crack = Crack(room, edge);
            // The same wall from both rooms: the blows add up on one wall.
            int before = map.NoiseLog.TotalAdded;
            for (int i = 0; i < 6; i++)
            {
                CrackedWall hit = map.CrackNear(i % 2 == 0 ? crack.Midpoint - crack.Normal * 0.8f : crack.Midpoint + crack.Normal * 0.8f,
                    i % 2 == 0 ? crack.Normal : -crack.Normal, CrackRules.KickReach);
                if (hit != null)
                {
                    hit.TakeBlow(CrackRules.KickMomentum, 0.8f, crack.Midpoint, null);
                }
            }

            Assert.AreEqual(5 + 1, map.NoiseLog.TotalAdded - before, "five blows and one break, the sixth finds nothing");
            Assert.AreEqual(EdgeDoorKind.Hole, map.RoomDoors[RoomMap.ToId(room), edge]);
            yield return null;
            Assert.AreEqual(0, map.Cracks.Count);
        }

        [UnityTest]
        public IEnumerator ABrokenWallIsWalkedBothWaysByPeopleAndOnis()
        {
            yield return LoadFloor(3, 24UL);
            (Room room, int edge) = FindWall(true);
            RoomId id = RoomMap.ToId(room);
            ResolvedEdge across = Layout.Edges(id)[edge];
            Room other = map.Get(across.Across.Value);
            CrackedWall crack = Crack(room, edge);
            Vector3 mid = crack.Midpoint;
            Vector3 normal = crack.Normal;
            Assert.IsTrue(NavBlocks.WallsAround(room).Any(b => InBlock(b, mid)), "the cracked wall is a wall to the navigation");
            crack.Break();
            Physics.SyncTransforms();

            ResolvedEdge now = Layout.Edges(id)[edge];
            Assert.AreEqual(EdgeState.Open, now.State);
            Assert.IsTrue(DoorFates.CanOniWalk(map.RoomDoors, now), "an oni walks it");
            Assert.IsTrue(DoorFates.CanOniWalk(map.RoomDoors, Layout.Edges(across.Across.Value)[across.AcrossLocalEdge]), "from the other side too");
            CollectionAssert.Contains(Layout.Neighbors(id), across.Across.Value);
            Assert.IsTrue(room.IsConnectedTo(other));
            Assert.IsFalse(room.Edges[edge].PlugOn);
            Assert.IsFalse(other.Edges[across.AcrossLocalEdge].PlugOn);
            Assert.IsFalse(NavBlocks.WallsAround(room).Any(b => InBlock(b, mid)), "the navigation no longer has a wall there");
            Assert.IsFalse(NavBlocks.WallsAround(other).Any(b => InBlock(b, mid)));

            foreach (float side in new[] { 1f, -1f })
            {
                Vector3 start = mid - normal * 2.5f * side;
                Teleport(player.Controller, new Vector3(start.x, 0.1f, start.z));
                player.transform.rotation = Quaternion.LookRotation(normal * side);
                Physics.SyncTransforms();
                yield return null;
                scripted.Current = new PlayerInputFrame { MoveY = 1f };
                yield return Seconds(2.2f);
                scripted.Current = default;
                Assert.Greater(Vector3.Dot(player.Controller.PhysicalPosition - mid, normal * side), 1f, "walked through the hole " + (side > 0 ? "out" : "in"));
            }
        }

        [UnityTest]
        public IEnumerator APlayerInTheWayIsNotStuckInAWallThatBreaks()
        {
            yield return LoadFloor(3, 25UL);
            (Room room, int edge) = FindWall(true);
            CrackedWall crack = Crack(room, edge);
            Vector3 mid = crack.Midpoint;
            Vector3 normal = crack.Normal;
            // Right up against the wall's face, and a second player-sized body in the plug's own thickness is impossible, so this is as close as it gets.
            Vector3 start = mid - normal * 0.45f;
            Teleport(player.Controller, new Vector3(start.x, 0.1f, start.z));
            Physics.SyncTransforms();
            yield return Seconds(0.3f);
            Vector3 stood = player.Controller.PhysicalPosition;
            crack.Break();
            yield return Seconds(0.3f);
            Assert.Less(Vector3.Distance(stood, player.Controller.PhysicalPosition), 0.2f, "the floor under it did not change");
            Collider[] overlaps = Physics.OverlapCapsule(player.Controller.PhysicalPosition + Vector3.up * 0.4f, player.Controller.PhysicalPosition + Vector3.up * 1.2f, 0.2f,
                1 << GrayboxLayers.TallWall, QueryTriggerInteraction.Ignore);
            Assert.AreEqual(0, overlaps.Length, "no wall left inside the body");
            scripted.Current = new PlayerInputFrame { MoveY = 1f };
            player.transform.rotation = Quaternion.LookRotation(normal);
            yield return Seconds(2f);
            scripted.Current = default;
            Assert.Greater(Vector3.Dot(player.Controller.PhysicalPosition - mid, normal), 0.8f, "and it walks on through");
        }

        [UnityTest]
        public IEnumerator ACrackMovesWithItsRoomAndFacingNothingBreaksOntoTheAbyss()
        {
            yield return LoadFloor(3, 26UL);
            (Room room, int edge) = FindWall(true);
            CrackedWall crack = Crack(room, edge);
            Vector3 before = crack.Midpoint;
            Vector3 offset = before - room.transform.position;
            offset.y = 0f;
            float angle = Vector3.SignedAngle(offset, Vector3.right, Vector3.up);
            // The room turns one step in place: its wall goes with it.
            RoomId id = RoomMap.ToId(room);
            map.Arrangement.Place(id, room.Cell, room.Turn + 1);
            ReconfigDirector.Settle(room, room.Cell, room.Turn + 1);
            Layout.Refresh();
            yield return Seconds(0.3f);
            Physics.SyncTransforms();
            Vector3 moved = crack.Midpoint - room.transform.position;
            moved.y = 0f;
            Assert.AreEqual(offset.magnitude, moved.magnitude, 0.01f);
            Assert.AreEqual(60f, Mathf.Abs(Vector3.SignedAngle(offset, moved, Vector3.up)), 1f, "it turned with its room (angle " + angle + ")");
            yield return null;

            // A wall on the rim, facing no room: broken, it is a doorway onto the abyss.
            (Room rimRoom, int rimEdge) = FindWall(false);
            CrackedWall rim = Crack(rimRoom, rimEdge);
            rim.Break();
            ResolvedEdge now = Layout.Edges(RoomMap.ToId(rimRoom))[rimEdge];
            Assert.AreEqual(EdgeState.FacesNothing, now.State);
            Assert.AreEqual(EdgeDoorKind.Hole, map.RoomDoors[RoomMap.ToId(rimRoom), rimEdge]);
            Assert.IsFalse(rimRoom.Edges[rimEdge].PlugOn, "open to the abyss");
        }

        [UnityTest]
        public IEnumerator AnEdgeThatGotADoorHidesItsCrack()
        {
            yield return LoadFloor(3, 27UL);
            (Room room, int edge) = FindWall(true);
            RoomId id = RoomMap.ToId(room);
            ResolvedEdge across = Layout.Edges(id)[edge];
            CrackedWall crack = Crack(room, edge);
            crack.TakeBlow(CrackRules.KickMomentum, 0.8f, crack.Midpoint, null);
            yield return null;
            Assert.IsTrue(crack.IsShown);
            float damage = crack.Damage;
            map.RoomDoors[across.Across.Value, across.AcrossLocalEdge] = EdgeDoorKind.Swing;
            Layout.Refresh();
            RoomEdgeApplier.Apply(map, new[] { (across.Across.Value, across.AcrossLocalEdge) });
            yield return null;
            Assert.IsFalse(crack.IsShown, "a doorway has no crack to show");
            Assert.IsFalse(crack.IsHittable);
            Assert.AreEqual(damage, crack.Damage, "but what it took stays");
            Assert.IsTrue(map.RoomDoors.Cracked(id, edge));
        }

        [UnityTest]
        public IEnumerator ARoundResetPutsEveryCrackBack()
        {
            yield return LoadFloor(3, 28UL);
            (Room room, int edge) = FindWall(true);
            (Room rimRoom, int rimEdge) = FindWall(false);
            CrackedWall standing = Crack(room, edge);
            standing.TakeBlow(CrackRules.KickMomentum, 0.8f, standing.Midpoint, null);
            CrackedWall broken = Crack(rimRoom, rimEdge);
            broken.Break();
            Assert.AreEqual(EdgeDoorKind.Hole, map.RoomDoors[RoomMap.ToId(rimRoom), rimEdge]);
            game.ResetRound();
            yield return null;
            Assert.AreEqual(0, map.Cracks.Count);
            foreach (RoomId id in map.RoomDoors.Rooms)
            {
                for (int e = 0; e < 6; e++)
                {
                    Assert.IsFalse(map.RoomDoors.Cracked(id, e));
                    Assert.AreNotEqual(EdgeDoorKind.Hole, map.RoomDoors[id, e]);
                }
            }

            Assert.IsTrue(rimRoom.Edges[rimEdge].PlugOn, "the broken wall is back");
            Assert.IsTrue(rimRoom.Edges[rimEdge].PlugFullyShut);
        }

        [UnityTest]
        public IEnumerator FloorsOneAndTwoHaveNoCracks([Values(1, 2)] int floor)
        {
            yield return LoadFloor(floor, 31UL);
            Assert.IsNull(game.Reconfig);
            Assert.AreEqual(0, map.Cracks.Count);
            foreach (RoomId id in map.RoomDoors.Rooms)
            {
                for (int e = 0; e < 6; e++)
                {
                    Assert.IsFalse(map.RoomDoors.Cracked(id, e));
                }
            }
        }
    }
}
