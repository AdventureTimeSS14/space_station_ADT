using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Heretic.Components.PathSpecific;

[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class RustRestoreComponent : Component
{
    [ViewVariables]
    public EntityUid? Source;

    [ViewVariables]
    public bool Restoring;

    [DataField, AutoPausedField]
    public TimeSpan NextRestore;

    [DataField]
    public TimeSpan RestoreDelay = TimeSpan.FromSeconds(0.5);

    [DataField]
    public int RestorePerStep = 4;

    [DataField]
    public int MaxRestoreSteps = 240;

    [ViewVariables]
    public List<RustRestoreEntry> Entries = new();

    [ViewVariables]
    public HashSet<(EntityUid Grid, Vector2i Indices)> TrackedTiles = new();

    [ViewVariables]
    public Dictionary<EntityUid, RustRestoreEntry> WallEntries = new();
}

public sealed class RustRestoreEntry
{
    public EntityUid Grid;
    public Vector2i Indices;
    public Tile? OriginalTile;
    public EntityUid? Wall;
    public EntProtoId? OriginalWall;
    public Angle Rotation;
    public bool Overlay;
    public bool Destroyed;
}
