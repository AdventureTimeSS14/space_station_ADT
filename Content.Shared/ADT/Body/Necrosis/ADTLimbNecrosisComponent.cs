using Robust.Shared.GameStates;

namespace Content.Shared.ADT.Body.Necrosis;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ADTLimbNecrosisComponent : Component
{
    [DataField]
    public float Germs;

    [DataField, AutoNetworkedField]
    public bool Dead;

    [DataField]
    public float LevelOne = 100f;

    [DataField]
    public float LevelTwo = 500f;

    [DataField]
    public float LevelThree = 1000f;

    [DataField]
    public int ExtraGrowthMin = 2;

    [DataField]
    public int ExtraGrowthMax = 6;

    [DataField]
    public Color DeadTint = new(0.5f, 0.62f, 0.42f);

    [DataField]
    public Color? OriginalSkin;
}
