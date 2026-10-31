using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HideNSeek
{
    /// <summary>Every enabled <see cref="IPhysicalBody"/>. Bodies register in OnEnable and leave in OnDisable.</summary>
    public static class PhysicalBodies
    {
        private static readonly List<IPhysicalBody> bodies = new List<IPhysicalBody>();

        public static IReadOnlyList<IPhysicalBody> All => bodies;

        public static void Register(IPhysicalBody body)
        {
            if (body != null && !bodies.Contains(body))
            {
                bodies.Add(body);
            }
        }

        public static void Unregister(IPhysicalBody body)
        {
            bodies.Remove(body);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Init()
        {
            bodies.Clear();
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
        }

        // A scene reload destroys its bodies; drop any that are gone so tests and rounds never see a leaked one.
        private static void OnSceneUnloaded(Scene scene)
        {
            bodies.RemoveAll(b => b == null || (b is Object o && o == null));
        }
    }
}
