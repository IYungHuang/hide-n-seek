namespace HideNSeek.Core
{
    /// <summary>The eight kinds of body part a drawn character is cut into (D-060). Looks only: no rule reads a part.</summary>
    public enum BodyPartKind { Head, Torso, UpperArm, LowerArm, Hand, UpperLeg, LowerLeg, Foot }

    /// <summary>
    /// How thick each part of one model is, in metres at the model's authored size (a scaled model multiplies them). Measured
    /// from the skinned mesh by <c>BodyMeasure</c> (the 80th percentile of the first surface met by rays cast square out
    /// from the part's segment) and copied here; <c>BodyMeasureTests</c> fail when a model changes and the copy does not (D-039, D-057).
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
        public static readonly PartRadii Survivor = new PartRadii(0.097f, 0.241f, 0.193f, 0.090f, 0.069f, 0.045f, 0.111f, 0.088f, 0.066f);
        public static readonly PartRadii HeavyOni = new PartRadii(0.388f, 0.143f, 0.574f, 0.262f, 0.246f, 0.209f, 0.488f, 0.290f, 0.309f);
        public static readonly PartRadii StalkerOni = new PartRadii(0.106f, 0.254f, 0.179f, 0.070f, 0.049f, 0.049f, 0.102f, 0.071f, 0.054f);
    }
}
