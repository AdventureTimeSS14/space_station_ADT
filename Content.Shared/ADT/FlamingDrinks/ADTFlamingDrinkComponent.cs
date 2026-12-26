using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using Content.Shared.Metabolism;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.FlamingDrinks;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
[Access(typeof(SharedADTFlamingDrinkSystem))]
public sealed partial class ADTFlamingDrinkComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool Lit;

    [DataField]
    public string Solution = "drink";

    [DataField]
    public ProtoId<ReagentPrototype> Alcohol = "Ethanol";

    [DataField]
    public ProtoId<MetabolismStagePrototype> AlcoholStage = "Digestion";

    [DataField]
    public FixedPoint2 MinVolume = 2;

    [DataField]
    public float MinStrength = 0.25f;

    [DataField]
    public Color LightColor = Color.FromHex("#3D8BFF");

    [DataField]
    public float LightRadius = 1.5f;

    [DataField]
    public float LightEnergy = 0.6f;

    [DataField]
    public float ClumsySpillChance = 0.5f;

    [DataField]
    public float ClumsyFireStacks = 1f;

    [DataField]
    public ProtoId<ADTFlamingDrinkVisualsPrototype> Visuals = "ADTFlamingDrink";
}

public enum ADTFlamingDrinkLayers : byte
{
    Flame,
}
