using Content.Shared.Damage;
using Content.Shared.FixedPoint;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;
using Robust.Shared.Utility;

namespace Content.Shared.ADT.Medical.IV;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class BloodPackComponent : Component
{
    [DataField, AutoNetworkedField]
    public string Solution = "pack";

    [DataField, AutoNetworkedField]
    public EntityUid? AttachedTo;

    [DataField, AutoNetworkedField]
    public bool Injecting = true;

    [DataField, AutoNetworkedField]
    public string? Label;

    [DataField]
    public string MixedLabel = "x";

    [DataField]
    public FixedPoint2 TransferAmount = FixedPoint2.New(5);

    [DataField]
    public TimeSpan TransferDelay = TimeSpan.FromSeconds(3);

    [DataField]
    public TimeSpan TransferAt;

    [DataField]
    public TimeSpan NeedleDelay = TimeSpan.FromSeconds(3);

    [DataField]
    public float Range = 1.5f;

    [DataField]
    public float MinDrawLevel = 0.42f;

    [DataField]
    public DamageSpecifier? RipDamage;

    [DataField]
    public SpriteSpecifier? Tube;
}

[Serializable, NetSerializable]
public enum BloodPackVisuals
{
    Label
}
