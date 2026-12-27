using Content.Shared.StatusIcon;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Security.SecApartment;

[Serializable, NetSerializable]
public enum SecApartmentUiKey : byte
{
    Key
}

public static class SecuritySquadLimits
{
    public const int MaxNameLength = 16;
    public static readonly SecuritySquadIcon[] Icons = Enum.GetValues<SecuritySquadIcon>();

    public static ProtoId<SecurityIconPrototype> GetIconPrototype(SecuritySquadIcon icon)
        => new($"ADTSecuritySquadIcon{icon}");
}

[Serializable, NetSerializable]
public enum SquadHealth : byte
{
    Unknown,
    Alive,
    Dead,
    Critical,
    Health0,
    Health1,
    Health2,
    Health3,
    Health4,
    Pending,
}

[Serializable, NetSerializable]
public sealed record SecuritySquadView(int Id, string Name, SecuritySquadIcon Icon, uint? Commander);

[Serializable, NetSerializable]
public sealed record SecuritySquadCrew(uint Id, string Name, string JobTitle, string JobIcon, int SquadId, SquadHealth Health);

[Serializable, NetSerializable]
public sealed record SecuritySquadTimer(NetEntity Id, string Label, bool Active, int Seconds, int? DurationSeconds);

[Serializable, NetSerializable]
public sealed class SecuritySquadState(
    NetEntity station,
    string stationName,
    int revision,
    List<SecuritySquadView> squads,
    List<SecuritySquadCrew> crew,
    List<SecuritySquadTimer> timers) : BoundUserInterfaceState
{
    public NetEntity Station { get; } = station;
    public string StationName { get; } = stationName;
    public int Revision { get; } = revision;
    public List<SecuritySquadView> Squads { get; } = squads;
    public List<SecuritySquadCrew> Crew { get; } = crew;
    public List<SecuritySquadTimer> Timers { get; } = timers;
}

[Serializable, NetSerializable]
public abstract class SecuritySquadMessage(NetEntity station, int revision) : BoundUserInterfaceMessage
{
    public NetEntity Station { get; } = station;
    public int Revision { get; } = revision;
}

[Serializable, NetSerializable]
public sealed class CreateSecuritySquadMessage(NetEntity station, int revision, string name) : SecuritySquadMessage(station, revision)
{
    public string Name { get; } = name;
}

[Serializable, NetSerializable]
public sealed class RenameSecuritySquadMessage(NetEntity station, int revision, int id, string name) : SecuritySquadMessage(station, revision)
{
    public int Id { get; } = id;
    public string Name { get; } = name;
}

[Serializable, NetSerializable]
public sealed class DeleteSecuritySquadMessage(NetEntity station, int revision, int id) : SecuritySquadMessage(station, revision)
{
    public int Id { get; } = id;
}

[Serializable, NetSerializable]
public sealed class SetSecuritySquadIconMessage(NetEntity station, int revision, int id, SecuritySquadIcon icon) : SecuritySquadMessage(station, revision)
{
    public int Id { get; } = id;
    public SecuritySquadIcon Icon { get; } = icon;
}

[Serializable, NetSerializable]
public sealed class AssignSecuritySquadMessage(NetEntity station, int revision, uint crewId, int squadId) : SecuritySquadMessage(station, revision)
{
    public uint CrewId { get; } = crewId;
    public int SquadId { get; } = squadId;
}

[Serializable, NetSerializable]
public sealed class SetSecuritySquadCommanderMessage(NetEntity station, int revision, int id, uint? commander) : SecuritySquadMessage(station, revision)
{
    public int Id { get; } = id;
    public uint? Commander { get; } = commander;
}

[Serializable, NetSerializable]
public sealed class AutoSecuritySquadsMessage(NetEntity station, int revision) : SecuritySquadMessage(station, revision);
