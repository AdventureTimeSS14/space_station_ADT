using Content.Shared.ADT.Crawling;

namespace Content.Shared.ADT.Collision.Knockdown;

[RegisterComponent]
public sealed partial class KnockdownOnCollideComponent : Component
{
    [DataField]
    public bool Drop;
}
