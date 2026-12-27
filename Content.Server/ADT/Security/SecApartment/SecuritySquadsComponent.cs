using Content.Shared.ADT.Security.SecApartment;

namespace Content.Server.ADT.Security.SecApartment;

[RegisterComponent]
public sealed partial class SecuritySquadsComponent : Component
{
    public readonly Dictionary<int, SecuritySquadView> Squads = new();
    public readonly Dictionary<uint, int> Assignments = new();
    public readonly Dictionary<uint, EntityUid> Wearers = new();
    public readonly Dictionary<EntityUid, TimeSpan> StoppedTimers = new();

    public int NextId = 1;
    public int Revision;
}
