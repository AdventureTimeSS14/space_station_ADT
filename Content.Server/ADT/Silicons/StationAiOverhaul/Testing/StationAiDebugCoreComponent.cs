namespace Content.Server.ADT.Silicons.StationAiOverhaul;

[RegisterComponent]
public sealed partial class StationAiDebugCoreComponent : Component
{
    [DataField(required: true)] public int Resources;
}
