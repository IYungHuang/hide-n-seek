using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// The rooms' sector signs after a floor has moved (the user's recording, 2026-11-09: SEC-14 flickered right after a move): a sign that
    /// is drawn lies on a shut plug, never on a face of something else, and does not blink on and off.
    /// </summary>
    public class SectorSignAfterMovePlayTests : GrabArenaTests
    {
        [TearDown]
        public void SignTearDown()
        {
            GrayboxBootstrap.StartFloor = 1;
        }

        [UnityTest]
        public IEnumerator AfterAMoveEveryShownSignLiesOnAShutPlugAndHoldsStill()
        {
            GrayboxBootstrap.StartFloor = 3;
            yield return Load(1);
            game = GrayboxGame.Instance;
            game.Players[0].Pressure.SetSafeSeconds(100000f);
            game.Reconfig.TriggerNow();
            float until = Time.time + 60f;
            while (Time.time < until && !game.Reconfig.IsApart)
            {
                yield return null;
            }

            Assert.IsTrue(game.Reconfig.IsApart, "the rooms spread");
            // Watch from the start of the move until 4 s after the rooms have docked.
            List<Renderer> signs = new List<Renderer>();
            foreach (Renderer each in Object.FindObjectsOfType<Renderer>(true))
            {
                if (each.name.StartsWith("Decal_Sector"))
                {
                    signs.Add(each);
                }
            }

            Assert.Greater(signs.Count, 0);
            Dictionary<Renderer, bool> last = new Dictionary<Renderer, bool>();
            Dictionary<Renderer, int> flips = new Dictionary<Renderer, int>();
            foreach (Renderer sign in signs)
            {
                last[sign] = Shown(sign);
                flips[sign] = 0;
            }

            float docked = -1f;
            until = Time.time + 60f;
            List<string> bad = new List<string>();
            while (Time.time < until && (docked < 0f || Time.time < docked + 4f))
            {
                yield return null;
                if (docked < 0f && !game.Reconfig.IsApart)
                {
                    docked = Time.time;
                }

                foreach (Renderer sign in signs)
                {
                    bool shown = Shown(sign);
                    if (shown != last[sign])
                    {
                        flips[sign]++;
                        last[sign] = shown;
                    }

                    if (docked >= 0f && shown && Coplanar(sign, out string with) && bad.Count < 20)
                    {
                        RoomEdgePanels panels = sign.GetComponentInParent<RoomEdgePanels>();
                        string more = panels == null ? "no panels" : $"progress {panels.Progress:F2} sign local {panels.transform.InverseTransformPoint(sign.transform.position)} closed mid {panels.ClosedMidLocal} width {panels.Width:F2} parent {sign.transform.parent.name}";
                        bad.Add($"{Path(sign.transform)} lies on {with} at {Time.time - docked:F2} s after docking; {more}");
                    }
                }
            }

            Assert.GreaterOrEqual(docked, 0f, "the rooms docked");
            foreach (KeyValuePair<Renderer, int> each in flips)
            {
                if (each.Value > 2)
                {
                    bad.Add($"{Path(each.Key.transform)} was switched {each.Value} times");
                }
            }

            foreach (string line in bad)
            {
                Debug.Log("SIGNFLICKER " + line);
            }

            Assert.IsEmpty(bad, string.Join("\n", bad));
        }

        private static bool Shown(Renderer sign) => sign.enabled && sign.gameObject.activeInHierarchy;

        /// <summary>Whether something other than the sign's own plug has a face within 2 mm of the sign's face, right behind it.</summary>
        private static bool Coplanar(Renderer sign, out string with)
        {
            with = null;
            Transform quad = sign.transform;
            // The quad looks at the room along its -z.
            Vector3 into = quad.forward;
            Vector3 from = quad.position - into * 0.05f;
            foreach (RaycastHit hit in Physics.RaycastAll(from, into, 0.1f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (Mathf.Abs(hit.distance - 0.05f) < 0.002f)
                {
                    with = Path(hit.collider.transform) + " at local " + hit.collider.transform.localPosition + " scale " + hit.collider.transform.localScale;
                    return true;
                }
            }

            return false;
        }

        private static string Path(Transform t)
        {
            string path = t.name;
            for (int i = 0; i < 3 && t.parent != null; i++)
            {
                t = t.parent;
                path = t.name + "/" + path;
            }

            return path;
        }
    }
}
