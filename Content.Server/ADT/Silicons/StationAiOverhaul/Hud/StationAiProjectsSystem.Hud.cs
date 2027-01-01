using System.Linq;
using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Content.Shared.AlertLevel;
using Content.Shared.Silicons.StationAi;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Silicons.StationAiOverhaul;

public sealed partial class StationAiProjectsSystem
{
    [Dependency] private AlertLevelSystem _hudAlerts = default!;
    private readonly List<AiProjectView> _hudResearch = [];
    private readonly List<AiProjectId> _hudResearched = [];
    private readonly Dictionary<AiProjectId, int> _hudCharges = [];

    private void InitializeHud()
    {
        SubscribeLocalEvent<StationAiProjectsComponent, PlayerAttachedEvent>(OnHudAttached);
        SubscribeLocalEvent<StationAiProjectsComponent, PlayerDetachedEvent>(OnHudDetached);
        SubscribeNetworkEvent<StationAiHudRequestEvent>(OnHudRequested);
    }

    private void OnHudAttached(Entity<StationAiProjectsComponent> ent, ref PlayerAttachedEvent args)
    {
        ent.Comp.LastHud = null;
        ent.Comp.HudRequestAnswered = false;
        SendHud(ent, ent.Comp);
    }

    private void OnHudDetached(Entity<StationAiProjectsComponent> ent, ref PlayerDetachedEvent args)
    {
        ent.Comp.LastHud = null;
        ent.Comp.HudRequestAnswered = false;
    }

    private void OnHudRequested(StationAiHudRequestEvent args, EntitySessionEventArgs session)
    {
        if (session.SenderSession.AttachedEntity is not { } brain ||
            !HasComp<StationAiBrainComponent>(brain) || !HasComp<StationAiHeldComponent>(brain) ||
            !TryComp<StationAiProjectsComponent>(brain, out var data) || data.HudRequestAnswered)
            return;

        data.HudRequestAnswered = true;
        data.LastHud = null;
        SendHud(brain, data);
    }

    private void SendHud(EntityUid brain, StationAiProjectsComponent data)
    {
        if (!TryComp<ActorComponent>(brain, out var actor))
            return;

        var station = data.Network.Owner is { } owner && Exists(owner)
            ? MetaData(owner).EntityName : string.Empty;
        _hudResearch.Clear();
        _hudResearched.Clear();
        _hudCharges.Clear();
        ProtoId<AlertLevelPrototype>? alertLevel = null;
        if (data.Connected)
        {
            if (data.Network.Owner is { } stationUid)
                _hudAlerts.TryGetLevel(stationUid, out alertLevel);

            foreach (var (id, state) in data.Projects)
            {
                var definition = Catalog[id];
                if (state.Researched)
                {
                    _hudResearched.Add(id);
                    if (definition.Recharge > 0)
                        _hudCharges.Add(id, Battery(data, id).Charges);
                    continue;
                }
                if (state.Allocation <= 0)
                    continue;
                _hudResearch.Add(GetProjectView(data, id, state));
            }
        }

        var resources = data.Connected ? GetResources(data) : (AiProjectResources?) null;
        if (data.LastHud is { } previous && previous.Station == station && previous.Resources == resources &&
            previous.AlertLevel == alertLevel && previous.Research.SequenceEqual(_hudResearch) &&
            previous.Researched.SequenceEqual(_hudResearched) && SameHudCharges(previous.Charges))
            return;

        var update = new StationAiHudUpdateEvent(GetNetEntity(brain), station, resources,
            [.. _hudResearch], alertLevel, [.. _hudResearched], new Dictionary<AiProjectId, int>(_hudCharges));
        data.LastHud = update;
        RaiseNetworkEvent(update, actor.PlayerSession);
    }

    private bool SameHudCharges(Dictionary<AiProjectId, int> previous)
    {
        if (previous.Count != _hudCharges.Count)
            return false;
        foreach (var (id, count) in previous)
        {
            if (!_hudCharges.TryGetValue(id, out var current) || current != count)
                return false;
        }
        return true;
    }
}
