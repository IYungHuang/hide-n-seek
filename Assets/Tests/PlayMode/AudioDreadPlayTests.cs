using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class AudioDreadPlayTests
    {
        private static readonly string[] RequiredAmbientClips =
        {
            "amb_facility_bed",
            "amb_chapel_organ",
            "amb_atrium_fan",
            "amb_lavatory_drips",
            "amb_observatory_tape",
            "amb_substation_hum"
        };

        [Test]
        public void AllSixAmbientBedsLoadCleanlyWithValidLength()
        {
            foreach (string clipName in RequiredAmbientClips)
            {
                AudioClip clip = GrayboxAudio.LoadResourceClip(clipName);
                Assert.That(clip, Is.Not.Null, $"Expected Resources/Audio/{clipName} to load cleanly.");
                Assert.That(clip.length, Is.GreaterThan(1f), $"Expected {clipName} length > 1s, got {clip.length:F2}s.");
            }
        }

        [Test]
        public void RoomAmbienceControllerDeepensReverbOnFloor10ComparedToFloor1()
        {
            RoomArchetypeId[] archetypes =
            {
                RoomArchetypeId.Utility,
                RoomArchetypeId.SubterraneanChapel,
                RoomArchetypeId.VentilationAtrium
            };

            float dreadF1 = FloorDescentProfile.ForFloor(1).AmbientDreadFactor;
            float dreadF10 = FloorDescentProfile.ForFloor(10).AmbientDreadFactor;
            Assert.That(dreadF10, Is.GreaterThan(dreadF1), "Floor 10 AmbientDreadFactor should exceed Floor 1.");

            foreach (RoomArchetypeId archetype in archetypes)
            {
                RoomAmbienceController.ReverbParameters f1 = RoomAmbienceController.ComputeReverbForFloor(archetype, 1);
                RoomAmbienceController.ReverbParameters f10 = RoomAmbienceController.ComputeReverbForFloor(archetype, 10);

                Assert.That(f10.DecayTime, Is.GreaterThan(f1.DecayTime),
                    $"Expected Floor 10 DecayTime > Floor 1 for {archetype}.");
                Assert.That(f10.ReverbLevel, Is.GreaterThan(f1.ReverbLevel),
                    $"Expected Floor 10 ReverbLevel > Floor 1 for {archetype}.");
            }
        }

        [UnityTest]
        public IEnumerator DistantCueDirectorPresenceSuppressesDuplicateGroanOwnership()
        {
            var host = new GameObject("TestDistantCueHost");
            try
            {
                DistantHorrorCueDirector director = host.AddComponent<DistantHorrorCueDirector>();
                Assert.That(director, Is.Not.Null);
                yield return null;

                Assert.That(RoomAmbienceController.IsDistantCueDirectorActive(), Is.True,
                    "RoomAmbienceController should detect active DistantHorrorCueDirector and defer groans.");
            }
            finally
            {
                Object.Destroy(host);
            }
        }

        [UnityTest]
        public IEnumerator GrayboxAudioSetTensionDreadModulatesCleanlyWithoutErrors()
        {
            var audioObj = new GameObject("TestGrayboxAudio");
            try
            {
                GrayboxAudio audio = audioObj.AddComponent<GrayboxAudio>();
                yield return null;

                audio.SetTensionDread(0.8f);
                Assert.That(audio.TargetTensionDread, Is.EqualTo(0.8f).Within(0.001f));

                float endTime = Time.realtimeSinceStartup + 0.25f;
                while (Time.realtimeSinceStartup < endTime)
                {
                    yield return null;
                }

                Assert.That(audio.CurrentTensionDread, Is.GreaterThan(0.05f),
                    "CurrentTensionDread should ramp upward toward target tension.");

                // Clamp & NaN safety
                audio.SetTensionDread(float.NaN);
                Assert.That(audio.TargetTensionDread, Is.EqualTo(0f));

                audio.SetTensionDread(2.5f);
                Assert.That(audio.TargetTensionDread, Is.EqualTo(1f));

                audio.SetTensionDread(-1.0f);
                Assert.That(audio.TargetTensionDread, Is.EqualTo(0f));
            }
            finally
            {
                Object.Destroy(audioObj);
            }
        }
    }
}
