// SPDX-License-Identifier: MIT
// Copyright (c) 2026 RMC-14, https://github.com/RMC-14/RMC-14

using Content.Shared._RMC14.Marines.Squads;
using Content.Shared.StatusIcon;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._RMC14.Tracker.SquadLeader;

[Serializable, NetSerializable]
public enum SquadLeaderTrackerUI : byte
{
    Key,
}

[Serializable, NetSerializable]
public readonly record struct SquadLeaderTrackerMember(NetEntity Id, string Name, ProtoId<JobIconPrototype>? Icon);

[Serializable, NetSerializable]
public sealed class SquadLeaderTrackerBoundUserInterfaceState(
    string squadName,
    NetEntity? leader,
    NetEntity? target,
    bool canSetObjectives,
    int maxObjectiveLength,
    List<SquadLeaderTrackerMember> members,
    Dictionary<SquadObjectiveType, string> objectives) : BoundUserInterfaceState
{
    public readonly string SquadName = squadName;
    public readonly NetEntity? Leader = leader;
    public readonly NetEntity? Target = target;
    public readonly bool CanSetObjectives = canSetObjectives;
    public readonly int MaxObjectiveLength = maxObjectiveLength;
    public readonly List<SquadLeaderTrackerMember> Members = members;
    public readonly Dictionary<SquadObjectiveType, string> Objectives = objectives;
}

[Serializable, NetSerializable]
public sealed class SquadLeaderTrackerChangeTrackedMsg(NetEntity? target) : BoundUserInterfaceMessage
{
    public readonly NetEntity? Target = target;
}

[Serializable, NetSerializable]
public sealed class SquadLeaderTrackerSetObjectiveMsg(SquadObjectiveType type, string objective) : BoundUserInterfaceMessage
{
    public readonly SquadObjectiveType Type = type;
    public readonly string Objective = objective;
}
