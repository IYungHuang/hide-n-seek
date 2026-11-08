namespace HideNSeek.Core
{
    /// <summary>
    /// Where the hips of the clip <c>GelKneel</c> are against where they are at its hold, per frame (30 fps), in the body's frame: forward and to the left (m). The capsule follows
    /// them while the body kneels (<c>GelPlacer</c>), so the planted foot stays where it is and nothing glides back when the clip ends. Written by
    /// <c>tools/blender/gel_side_kneel.py</c> (<c>gel_side.json</c> "path"); copy the numbers again when the clip changes.
    /// </summary>
    public static class GelHipsPath
    {
        public static readonly float[] Forward = { 0.1346f, 0.1350f, 0.1363f, 0.1387f, 0.1423f, 0.1473f, 0.1528f, 0.1580f, 0.1618f, 0.1634f, 0.1625f, 0.1607f, 0.1592f, 0.1578f, 0.1482f, 0.1261f, 0.0975f, 0.0676f, 0.0404f, 0.0190f, 0.0050f, -0.0000f, -0.0000f, -0.0000f, -0.0000f, -0.0000f, -0.0000f, -0.0000f, -0.0000f, -0.0000f, -0.0000f, -0.0000f, -0.0000f, -0.0000f, -0.0000f, -0.0000f, -0.0000f, -0.0000f, -0.0000f, -0.0000f, -0.0000f, -0.0000f, -0.0000f, -0.0000f, -0.0000f, -0.0000f, -0.0000f, -0.0000f, -0.0000f, -0.0000f, 0.0122f, 0.0453f, 0.0908f, 0.1351f, 0.1590f, 0.1651f, 0.1709f, 0.1766f, 0.1818f, 0.1860f, 0.1890f, 0.1916f, 0.1942f, 0.1969f, 0.1997f, 0.2024f, 0.2049f, 0.2074f, 0.2097f, 0.2116f, 0.2131f, 0.2138f, 0.2135f, 0.2130f, 0.2124f, 0.2120f };

        public static readonly float[] Left = { 0.0147f, 0.0146f, 0.0165f, 0.0213f, 0.0286f, 0.0387f, 0.0508f, 0.0655f, 0.0824f, 0.0988f, 0.1121f, 0.1213f, 0.1261f, 0.1277f, 0.1220f, 0.1066f, 0.0855f, 0.0624f, 0.0396f, 0.0195f, 0.0053f, 0.0000f, 0.0000f, 0.0000f, 0.0000f, 0.0000f, 0.0000f, 0.0000f, 0.0000f, 0.0000f, 0.0000f, 0.0000f, 0.0000f, 0.0000f, 0.0000f, 0.0000f, 0.0000f, 0.0000f, 0.0000f, 0.0000f, 0.0000f, 0.0000f, 0.0000f, 0.0000f, 0.0000f, 0.0000f, 0.0000f, 0.0000f, 0.0000f, 0.0000f, 0.0044f, 0.0151f, 0.0286f, 0.0405f, 0.0456f, 0.0453f, 0.0447f, 0.0439f, 0.0426f, 0.0408f, 0.0376f, 0.0335f, 0.0288f, 0.0232f, 0.0162f, 0.0068f, -0.0040f, -0.0150f, -0.0253f, -0.0339f, -0.0401f, -0.0443f, -0.0473f, -0.0496f, -0.0518f, -0.0545f };

        public static void At(float seconds, out float forward, out float left)
        {
            float f = seconds * 30f;
            int last = Forward.Length - 1;
            if (f <= 0f || last <= 0)
            {
                forward = Forward[0];
                left = Left[0];
                return;
            }

            if (f >= last)
            {
                forward = Forward[last];
                left = Left[last];
                return;
            }

            int a = (int)f;
            float t = f - a;
            forward = Forward[a] + (Forward[a + 1] - Forward[a]) * t;
            left = Left[a] + (Left[a + 1] - Left[a]) * t;
        }
    }
}
