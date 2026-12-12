using Content.Shared.Chemistry.Reaction;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Metabolism;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Vampire.Components;

[Access(typeof(SharedVampireSystem))]
[RegisterComponent, NetworkedComponent]
public sealed partial class VampireBodyComponent : Component
{
    [DataField]
    public ProtoId<DamageModifierSetPrototype> DamageModifierSet = "Vampire";

    [DataField]
    public ProtoId<MetabolizerTypePrototype> MetabolizerType = "Vampire";

    [DataField]
    public Color EyeColor = Color.FromHex("#E22218FF");

    [DataField]
    public ProtoId<ReactiveGroupPrototype> UnholyReactiveGroup = "Unholy";

    [DataField]
    public List<string> RemovedComponents = new()
    {
        "Pacified",
        "Perishable",
        "TemperatureSpeed",
        "Barotrauma",
    };

    [DataField]
    public List<EntProtoId> RemovedStatusEffects = new()
    {
        "StatusEffectClumsyClown",
    };
}
