namespace Content.Server.ADT.Devil;

[RegisterComponent]
public sealed partial class ADTDevilEconomyComponent : Component
{
    public int Souls = 1;

    public bool SpiritSight = true;
    public bool SpiritHearing = true;
    public TimeSpan PhaseStartedAt;
    public TimeSpan PhaseReadyAt;
    public TimeSpan DisguiseStartedAt;
    public TimeSpan DisguiseReadyAt;
    public EntityUid? SuspendedBody;
    public bool RebirthPending;
    public readonly List<EntityUid> DisguiseCopies = new();
}
