using System.Linq;
using Content.Server.GameTicking;
using Content.Shared.ADT.Telecommunications;
using Content.Shared.Radio;
using Robust.Server.GameObjects;
using Robust.Shared.Map;

namespace Content.Server.ADT.Telecommunications;

[RegisterComponent]
public sealed partial class HeadsetLogServerComponent : Component
{
    [DataField] public int MaxEntries = 200;
    public readonly Queue<HeadsetLogEntry> Entries = new();
    public int Revision;
}

[RegisterComponent]
public sealed partial class HeadsetLogConsoleComponent : Component
{
    public EntityUid? Selected;
    public HeadsetLogUiState? LastState;
    public int LastRevision;
}

public sealed partial class HeadsetLogSystem : EntitySystem
{
    [Dependency] private GameTicker _ticker = default!;
    [Dependency] private TelecomCoreSystem _telecom = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;
    private float _refresh;

    public override void Initialize()
    {
        SubscribeLocalEvent<HeadsetLogConsoleComponent, BoundUIOpenedEvent>(OnOpened);
        SubscribeLocalEvent<HeadsetLogConsoleComponent, HeadsetLogSelectMessage>(OnSelected);
    }

    /// <summary>Store one copy per online log server on the route, not one per recipient.</summary>
    public void Record(IReadOnlySet<MapId> route, RadioChannelPrototype channel, string speaker, string text)
    {
        if (!_telecom.InfrastructureRequired)
            return;

        HeadsetLogEntry? entry = null;
        var servers = EntityQueryEnumerator<HeadsetLogServerComponent, TransformComponent>();
        while (servers.MoveNext(out var uid, out var server, out var xform))
        {
            if (!route.Contains(xform.MapID) || !_telecom.IsOnline(uid, true))
                continue;

            var limit = Math.Clamp(server.MaxEntries, 1, 2000);
            while (server.Entries.Count >= limit)
                server.Entries.Dequeue();
            entry ??= new HeadsetLogEntry(_ticker.RoundDuration(), channel.LocalizedName, channel.Color,
                speaker[..Math.Min(speaker.Length, 128)], text[..Math.Min(text.Length, 512)]);
            server.Entries.Enqueue(entry.Value);
            server.Revision++;
        }
    }

    private void OnOpened(Entity<HeadsetLogConsoleComponent> ent, ref BoundUIOpenedEvent args)
    {
        if (args.UiKey.Equals(HeadsetLogUiKey.Key))
            Refresh(ent, force: true);
    }

    private void OnSelected(Entity<HeadsetLogConsoleComponent> ent, ref HeadsetLogSelectMessage args)
    {
        if (!args.UiKey.Equals(HeadsetLogUiKey.Key) || !_ui.IsUiOpen(ent.Owner, HeadsetLogUiKey.Key, args.Actor))
            return;

        var selected = args.Server == NetEntity.Invalid ? (EntityUid?) null : GetEntity(args.Server);
        if (args.Server != NetEntity.Invalid && (selected is not { } target || !CanSelect(ent, target)))
            return;

        ent.Comp.Selected = selected;
        Refresh(ent, force: true);
    }

    public bool CanSelect(EntityUid console, EntityUid server) =>
        HasComp<HeadsetLogConsoleComponent>(console) && HasComp<HeadsetLogServerComponent>(server) &&
        _telecom.IsOnline(console, true) && _telecom.IsOnline(server, true) &&
        _telecom.CanReachMaps(Transform(console).MapID, Transform(server).MapID);

    public override void Update(float frameTime)
    {
        _refresh -= frameTime;
        if (_refresh > 0)
            return;
        _refresh = 1;

        var consoles = EntityQueryEnumerator<HeadsetLogConsoleComponent>();
        while (consoles.MoveNext(out var uid, out var comp))
            if (_ui.IsUiOpen(uid, HeadsetLogUiKey.Key))
                Refresh((uid, comp));
    }

    private void Refresh(Entity<HeadsetLogConsoleComponent> ent, bool force = false)
    {
        if (ent.Comp.Selected is { } target && !HasComp<HeadsetLogServerComponent>(target))
            ent.Comp.Selected = null;

        var servers = new List<HeadsetLogServerEntry>();
        var query = EntityQueryEnumerator<HeadsetLogServerComponent>();
        HeadsetLogServerComponent? current = null;
        while (query.MoveNext(out var uid, out var comp))
        {
            if (!CanSelect(ent, uid))
                continue;
            servers.Add(new HeadsetLogServerEntry(GetNetEntity(uid), Name(uid)));
            if (ent.Comp.Selected == uid)
                current = comp;
        }
        var ordered = servers.OrderBy(s => s.Name, StringComparer.Ordinal).ThenBy(s => s.Address.ToString(), StringComparer.Ordinal).ToArray();
        var connected = current != null;
        var selected = GetNetEntity(ent.Comp.Selected) ?? NetEntity.Invalid;
        var revision = current?.Revision ?? 0;
        if (!force && ent.Comp.LastState is { } last && last.Selected == selected &&
            last.Connected == connected && ent.Comp.LastRevision == revision && ordered.SequenceEqual(last.Servers))
            return;

        var state = new HeadsetLogUiState(ordered, selected, connected, current?.Entries.Reverse().ToArray() ?? []);
        ent.Comp.LastRevision = revision;
        ent.Comp.LastState = state;
        _ui.SetUiState(ent.Owner, HeadsetLogUiKey.Key, state);
    }
}
