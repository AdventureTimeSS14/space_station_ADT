// SPDX-FileCopyrightText: 2024-2026 Wega Team
// SPDX-FileCopyrightText: 2026 Adventure Time SS14 contributors
//
// SPDX-License-Identifier: GPL-3.0-only
//
// Ported from Wega (https://github.com/wega-team/ss14-wega).
// Modified by Adventure Time SS14 in 2026

using System.Linq;
using Content.Shared.StatusIcon;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Security.SecApartment;

[Serializable, NetSerializable]
public enum SecApartmentUiKey : byte
{
    Key
}

public static class SecuritySquadRules
{
    public const int MaxNameLength = 16;
    public static readonly TimeSpan TimerHistory = TimeSpan.FromMinutes(5);

    public static bool IsNameAvailable(string? name, IEnumerable<SecuritySquadView> squads, int except = 0)
    {
        if (string.IsNullOrWhiteSpace(name))
            return false;

        var trimmed = name.Trim();
        return trimmed.Length <= MaxNameLength
            && !trimmed.Any(char.IsControl)
            && !squads.Any(s => s.Number != except && string.Equals(s.Name, trimmed, StringComparison.OrdinalIgnoreCase));
    }
}

[Serializable, NetSerializable]
public sealed record SecuritySquadView(int Number, ProtoId<SecurityIconPrototype> Icon, Color Color, string Name, uint? Commander);

[Serializable, NetSerializable]
public sealed record SecuritySquadCrew(uint Id, string Name, string JobTitle, string JobIcon, int Squad);

[Serializable, NetSerializable]
public sealed record SecuritySquadTimer(string Label, bool Active, TimeSpan Time, TimeSpan Duration);

[Serializable, NetSerializable]
public sealed class SecuritySquadState(
    int maxSquads,
    List<SecuritySquadView> squads,
    List<SecuritySquadCrew> crew,
    List<SecuritySquadTimer> timers) : BoundUserInterfaceState
{
    public readonly int MaxSquads = maxSquads;
    public readonly List<SecuritySquadView> Squads = squads;
    public readonly List<SecuritySquadCrew> Crew = crew;
    public readonly List<SecuritySquadTimer> Timers = timers;
}

[Serializable, NetSerializable]
public sealed class CreateSecuritySquadMessage(string name) : BoundUserInterfaceMessage
{
    public readonly string Name = name;
}

[Serializable, NetSerializable]
public sealed class RenameSecuritySquadMessage(int squad, string name) : BoundUserInterfaceMessage
{
    public readonly int Squad = squad;
    public readonly string Name = name;
}

[Serializable, NetSerializable]
public sealed class DeleteSecuritySquadMessage(int squad) : BoundUserInterfaceMessage
{
    public readonly int Squad = squad;
}

[Serializable, NetSerializable]
public sealed class AssignSecuritySquadMessage(uint crewId, int squad) : BoundUserInterfaceMessage
{
    public readonly uint CrewId = crewId;
    public readonly int Squad = squad;
}

[Serializable, NetSerializable]
public sealed class SetSecuritySquadCommanderMessage(int squad, uint? commander) : BoundUserInterfaceMessage
{
    public readonly int Squad = squad;
    public readonly uint? Commander = commander;
}

[Serializable, NetSerializable]
public sealed class SetSecuritySquadColorMessage(int squad, Color color) : BoundUserInterfaceMessage
{
    public readonly int Squad = squad;
    public readonly Color Color = color;
}

[Serializable, NetSerializable]
public sealed class AutoSecuritySquadsMessage : BoundUserInterfaceMessage;
