using Content.Shared.FixedPoint;
using Robust.Shared.GameStates;

namespace Content.Shared.ADT.Heretic.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class RaggedSwordComponent : Component
{
    [DataField, AutoNetworkedField]
    public int Kills;

    [DataField]
    public FixedPoint2 BaseDamage = 15;

    [DataField]
    public FixedPoint2 DamagePerKill = 5;

    [DataField]
    public FixedPoint2 MaxDamage = 55;

    [DataField]
    public float BaseHealPerGroup = 0.25f;

    [DataField]
    public float HealPerKill = 0.0625f;

    [DataField]
    public float MaxHealPerGroup = 0.75f;

    [DataField]
    public float SpeedPerKill = 0.02f;

    [DataField]
    public float MaxSpeedBonus = 0.16f;

    [DataField]
    public TimeSpan KillCreditWindow = TimeSpan.FromSeconds(2);

    [ViewVariables]
    public EntityUid? User;

    [ViewVariables]
    public Dictionary<EntityUid, (TimeSpan Time, EntityUid User)> RecentHits = new();
}