using Content.Server.Research.Components;
using Content.Shared.Research.Components;
using Content.Shared.Research.Prototypes;
using Content.Shared.ADT.Research;

namespace Content.Server.Research.Systems;

public sealed partial class ResearchSystem
{
    private void RefreshTelecomResearch()
    {
        var servers = EntityQueryEnumerator<ResearchServerComponent, TechnologyDatabaseComponent>();
        while (servers.MoveNext(out var server, out _, out var database))
            UpdateTechnologyCards(server, database);

        var consoles = EntityQueryEnumerator<ResearchConsoleComponent>();
        while (consoles.MoveNext(out var console, out var component))
            UpdateConsoleInterface(console, component);
    }

    private void UpdateConsoleInterface(EntityUid uid, ResearchConsoleComponent? component = null, ResearchClientComponent? clientComponent = null)
    {
        if (!Resolve(uid, ref component, ref clientComponent, false))
            return;

        TryGetClientServer(uid, out var server, out var serverComponent, clientComponent);
        var database = CompOrNull<TechnologyDatabaseComponent>(server);
        var researches = new Dictionary<string, ResearchAvailablity>();
        foreach (var tech in ProtoMan.EnumeratePrototypes<TechnologyPrototype>())
        {
            if (!IsTechnologyEnabled(tech))
                continue;

            var availability = ResearchAvailablity.Unavailable;
            if (database != null && serverComponent != null)
            {
                if (database.UnlockedTechnologies.Contains(tech.ID))
                    availability = ResearchAvailablity.Researched;
                else if (tech.Cost <= serverComponent.Points && IsTechnologyAvailable(database, tech))
                    availability = ResearchAvailablity.Available;
            }
            researches.Add(tech.ID, availability);
        }

        var points = clientComponent.ConnectedToServer ? serverComponent?.Points ?? 0 : 0;
        _uiSystem.SetUiState(uid, ResearchConsoleUiKey.Key, new ResearchConsoleBoundInterfaceState(points, researches));
    }
}
