using System.Numerics;
using Content.Shared.Movement.Systems;
using Robust.Shared.GameStates;

namespace Content.Shared.ADT.Posing;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class PosingComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite), AutoNetworkedField]
    public Vector2 CurrentOffset = Vector2.Zero;

    [ViewVariables(VVAccess.ReadWrite), AutoNetworkedField]
    public Angle CurrentAngle = Angle.Zero;

    [DataField]
    public Vector2 OffsetLimits = new(17f / 32f, 17f / 32f);

    [DataField]
    public float AngleLimits = 180f;

    [ViewVariables, AutoNetworkedField]
    public bool Shifting;

    [ViewVariables]
    public MoveButtons HeldPosingButtons = MoveButtons.None;

    [ViewVariables]
    public bool TiltLeftHeld;

    [ViewVariables]
    public bool TiltRightHeld;

    [DataField]
    public Vector2 DefaultOffset = Vector2.Zero;

    [DataField]
    public float DefaultAngle = 0f;
}
