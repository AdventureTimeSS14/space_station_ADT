//

namespace Content.Server.Heretic.Components;

/// <summary>
///     Indicates that an entity can act as a protective blade.
/// </summary>
[RegisterComponent]
public sealed partial class ProtectiveBladeComponent : Component
{
    [DataField] public float Lifetime = 60f;
    [DataField] public float DamageAbsorption = 0.8f;
    [DataField] public float MinDamage = 5f;
    [ViewVariables(VVAccess.ReadWrite)] public float Timer = 60f;
}