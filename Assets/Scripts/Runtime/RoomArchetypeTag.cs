using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Attaches a Plan D room archetype assignment and wall stencil sign (e.g. D-04, P-03, E-09)
    /// as children of a <see cref="Room"/> so landmarks travel and rotate intact with B-029 reconfiguration.
    /// </summary>
    public sealed class RoomArchetypeTag : MonoBehaviour
    {
        public RoomArchetypeAssignment Assignment { get; private set; }
        public string StencilCode => Assignment.StencilCode;
        public RoomArchetypeId Archetype => Assignment.Archetype;

        private GameObject stencilSign;

        public void Configure(RoomArchetypeAssignment assignment)
        {
            Assignment = assignment;
            BuildStencilSign();
        }

        private void BuildStencilSign()
        {
            if (stencilSign != null)
            {
                DestroyImmediate(stencilSign);
            }

            if (string.IsNullOrEmpty(Assignment.StencilCode))
            {
                return;
            }

            stencilSign = new GameObject($"Stencil_{Assignment.StencilCode}");
            stencilSign.transform.SetParent(transform, false);
            // Mounted high on an interior wall panel (2.25 m) so it never blocks doorways or floors.
            stencilSign.transform.localPosition = new Vector3(-2.35f, 2.25f, -5.65f);
            stencilSign.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            TextMesh text = stencilSign.AddComponent<TextMesh>();
            text.text = Assignment.StencilCode;
            text.characterSize = 0.24f;
            text.fontSize = 48;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.color = new Color(0.86f, 0.84f, 0.72f, 0.92f);
        }
    }
}
