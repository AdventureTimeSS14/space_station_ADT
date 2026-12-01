using Robust.Shared.Physics.Collision.Shapes;

namespace Content.Server.ADT.SizeAttribute
{
    [RegisterComponent]
    public sealed partial class SizeAttributeWhitelistComponent : Component
    {
        // Short
        [DataField("short")]
        public bool Short = false;

        [DataField("shortscale")]
        public float ShortScale = 0f;

        [DataField("shortDensity")]
        public float ShortDensity = 0f;

        [DataField("shortPseudoItem")]
        public bool ShortPseudoItem = false;

        [DataField("shortCosmeticOnly")]
        public bool ShortCosmeticOnly = true;

        // Low
        [DataField("low")]
        public bool Low = false;

        [DataField("lowscale")]
        public float LowScale = 0f;

        [DataField("lowDensity")]
        public float LowDensity = 0f;

        [DataField("lowPseudoItem")]
        public bool LowPseudoItem = false;

        [DataField("lowCosmeticOnly")]
        public bool LowCosmeticOnly = true;

        // High
        [DataField("high")]
        public bool High = false;

        [DataField("highscale")]
        public float HighScale = 0f;

        [DataField("highDensity")]
        public float HighDensity = 0f;

        [DataField("highPseudoItem")]
        public bool HighPseudoItem = false;

        [DataField("highCosmeticOnly")]
        public bool HighCosmeticOnly = true;

        // Tall
        [DataField("tall")]
        public bool Tall = false;

        [DataField("tallscale")]
        public float TallScale = 0f;

        [DataField("tallDensity")]
        public float TallDensity = 0f;

        [DataField("tallPseudoItem")]
        public bool TallPseudoItem = false;

        [DataField("tallCosmeticOnly")]
        public bool TallCosmeticOnly = true;
    }
}
