using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Resources-loadable catalog referencing the high-craft D-6/D-7 prop prefabs under <c>Assets/Art/Props/</c>
    /// so Standalone macOS builds include them automatically without modifying <c>Graybox.unity</c> or moving LFS assets.
    /// </summary>
    public sealed class HeroPropCatalog : ScriptableObject
    {
        public const string ResourcesPath = "Props/HeroPropCatalog";

        public GameObject GothicCenser;
        public GameObject GothicChalice;
        public GameObject BrokenChurchPew;
        public GameObject ChapelAltarTable;
        public GameObject MedicalCart;
        public GameObject RustyHospitalBed;

        private static HeroPropCatalog cached;

        public static HeroPropCatalog Load()
        {
            if (cached == null)
            {
                cached = Resources.Load<HeroPropCatalog>(ResourcesPath);
            }
            return cached;
        }
    }
}
