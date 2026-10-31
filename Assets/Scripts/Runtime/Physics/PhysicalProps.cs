using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HideNSeek
{
    /// <summary>Every enabled <see cref="IPhysicalProp"/>. Props register in OnEnable and leave in OnDisable.</summary>
    public static class PhysicalProps
    {
        private static readonly List<IPhysicalProp> props = new List<IPhysicalProp>();

        public static IReadOnlyList<IPhysicalProp> All => props;

        public static void Register(IPhysicalProp prop)
        {
            if (prop != null && !props.Contains(prop))
            {
                props.Add(prop);
            }
        }

        public static void Unregister(IPhysicalProp prop)
        {
            props.Remove(prop);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Init()
        {
            props.Clear();
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
        }

        // A scene reload destroys its props; drop any that are gone so tests and rounds never see a leaked one.
        private static void OnSceneUnloaded(Scene scene)
        {
            props.RemoveAll(p => p == null || (p is Object o && o == null));
        }
    }
}
