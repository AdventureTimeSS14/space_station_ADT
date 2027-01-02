using System.Numerics;
using Content.Shared.Body;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Body;

[RegisterComponent]
public sealed partial class ADTDetachedLimbComponent : Component
{
    [DataField]
    public bool Named;

    [DataField]
    public Dictionary<ProtoId<OrganCategoryPrototype>, Vector2> Offsets = new()
    {
        ["Torso"] = Vector2.Zero,
        ["Head"] = new Vector2(0f, -0.296875f),
        ["ArmLeft"] = new Vector2(-0.1875f, 0f),
        ["ArmRight"] = new Vector2(0.21875f, 0f),
        ["HandLeft"] = new Vector2(-0.1875f, 0.125f),
        ["HandRight"] = new Vector2(0.21875f, 0.125f),
        ["LegLeft"] = new Vector2(-0.09375f, 0.359375f),
        ["LegRight"] = new Vector2(0.125f, 0.359375f),
        ["FootLeft"] = new Vector2(-0.09375f, 0.453125f),
        ["FootRight"] = new Vector2(0.125f, 0.453125f),
    };
}
