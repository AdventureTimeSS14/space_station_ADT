using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Clothing
{
    [RegisterComponent]
    public sealed partial class ClothingGrantComponentComponent : Component
    {
        [DataField("component", required: true)]
        [AlwaysPushInheritance]
        public ComponentRegistry Components { get; private set; } = new();

        [DataField]
        public HashSet<string> Added = new();
    }
}
