namespace HideNSeek.Core
{
    /// <summary>The eight kinds of body part a drawn character is cut into (D-060). Looks only: no rule reads a part.</summary>
    public enum BodyPartKind { Head, Torso, UpperArm, LowerArm, Hand, UpperLeg, LowerLeg, Foot }

    /// <summary>
    /// How thick each part of one model is, in metres at the model's authored size (a scaled model multiplies them). Measured
    /// from the skinned mesh by <c>BodyMeasure</c> (the 80th percentile of how far the vertices a bone owns lie from its
    /// segment) and copied here; <c>BodyMeasureTests</c> fail when a model changes and the copy does not (D-039, D-057).
    /// </summary>
    public readonly struct PartRadii
    {
        public readonly float Head;

        /// <summary>How far the head capsule runs up from the head bone.</summary>
        public readonly float HeadLength;

        public readonly float Torso;
        public readonly float UpperArm;
        public readonly float LowerArm;
        public readonly float Hand;
        public readonly float UpperLeg;
        public readonly float LowerLeg;
        public readonly float Foot;

        public PartRadii(float head, float headLength, float torso, float upperArm, float lowerArm, float hand, float upperLeg, float lowerLeg, float foot)
        {
            Head = head;
            HeadLength = headLength;
            Torso = torso;
            UpperArm = upperArm;
            LowerArm = lowerArm;
            Hand = hand;
            UpperLeg = upperLeg;
            LowerLeg = lowerLeg;
            Foot = foot;
        }

        public float Of(BodyPartKind kind)
        {
            switch (kind)
            {
                case BodyPartKind.Head: return Head;
                case BodyPartKind.Torso: return Torso;
                case BodyPartKind.UpperArm: return UpperArm;
                case BodyPartKind.LowerArm: return LowerArm;
                case BodyPartKind.Hand: return Hand;
                case BodyPartKind.UpperLeg: return UpperLeg;
                case BodyPartKind.LowerLeg: return LowerLeg;
                default: return Foot;
            }
        }

        // Measured by Hide-N-Seek > Measure Bodies.
        public static readonly PartRadii Survivor = new PartRadii(0.099f, 0.241f, 0.189f, 0.085f, 0.073f, 0.052f, 0.108f, 0.088f, 0.084f);
        public static readonly PartRadii HeavyOni = new PartRadii(0.216f, 0.106f, 0.591f, 0.280f, 0.300f, 0.240f, 0.435f, 0.303f, 0.349f);
        public static readonly PartRadii StalkerOni = new PartRadii(0.121f, 0.260f, 0.231f, 0.162f, 0.326f, 0.067f, 0.157f, 0.071f, 0.079f);
    }
}
