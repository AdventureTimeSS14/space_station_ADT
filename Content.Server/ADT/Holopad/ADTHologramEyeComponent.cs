namespace Content.Server.ADT.Holopad;

[RegisterComponent]
public sealed partial class ADTHologramEyeComponent : Component
{
    [ViewVariables]
    public EntityUid Core;

    [ViewVariables]
    public EntityUid User;

    [ViewVariables]
    public EntityUid Holopad;

    [ViewVariables]
    public EntityUid Hologram;

    [ViewVariables]
    public (EntityUid? Grid, Vector2i Tile)? LastTile;

    [ViewVariables]
    public bool Blocked;
}
