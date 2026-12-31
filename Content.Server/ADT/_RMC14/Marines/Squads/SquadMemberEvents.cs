// SPDX-License-Identifier: MIT
// Copyright (c) 2026 RMC-14, https://github.com/RMC-14/RMC-14

namespace Content.Server._RMC14.Marines.Squads;

[ByRefEvent]
public readonly record struct SquadMemberAddedEvent(Entity<SquadTeamComponent> Squad, EntityUid Member);

[ByRefEvent]
public readonly record struct SquadMemberRemovedEvent(Entity<SquadTeamComponent> Squad, EntityUid Member);
