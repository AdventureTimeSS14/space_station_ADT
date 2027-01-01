namespace Content.Server.ADT.Squads;

public sealed class DragonRiftMobSpawnedEvent(EntityUid mob) : EntityEventArgs
{
    public readonly EntityUid Mob = mob;
}
