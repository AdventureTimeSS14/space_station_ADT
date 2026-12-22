using Content.Shared.ADT.Arena;

namespace Content.Server.ADT.Arena;

[ByRefEvent]
public readonly record struct ADTArenaRoundStartedEvent(ADTArenaGamePrototype Game);

[ByRefEvent]
public readonly record struct ADTArenaAvatarSpawnedEvent(ADTArenaTeam Team, EntityUid Avatar);

[ByRefEvent]
public record struct ADTArenaGetInfoEvent(ADTArenaTeam Team, string Info);

[ByRefEvent]
public readonly record struct ADTArenaPlayerJoinedEvent(ADTArenaTeam Team, EntityUid User);

[ByRefEvent]
public readonly record struct ADTArenaPlayerLeftEvent(ADTArenaTeam Team, EntityUid User);

[ByRefEvent]
public readonly record struct ADTArenaSessionEndingEvent;
