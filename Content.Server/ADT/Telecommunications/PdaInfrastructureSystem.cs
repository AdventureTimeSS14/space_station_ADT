using System.Linq;
using Content.Server.Audio;
using Content.Shared.ADT.Telecommunications;
using Content.Shared.PDA;
using Content.Shared.Power;
using Content.Shared.Trigger.Systems;
using Robust.Server.GameObjects;

namespace Content.Server.ADT.Telecommunications;

/// <summary>One message server provides both PDA and NanoMax services; coverage uses existing MapId values.</summary>
public sealed class PdaInfrastructureSystem : EntitySystem
{
    [Dependency] private TelecomCoreSystem _telecom = default!;
    [Dependency] private AmbientSoundSystem _ambient = default!;
    [Dependency] private TriggerSystem _trigger = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    private float _accumulator;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<PdaServiceAvailabilityEvent>(OnAvailability);
        SubscribeLocalEvent<MessageServerComponent, PowerChangedEvent>(OnMessagePower);
        SubscribeLocalEvent<MessageServerComponent, BoundUIOpenedEvent>(OnOpened);
    }

    private void OnAvailability(ref PdaServiceAvailabilityEvent args)
    {
        if (HasComp<PdaComponent>(args.Device))
            args.Available = HasPdaService(args.Device);
    }

    public bool HasPdaService(EntityUid device) => TryGetPdaService(device, out _);

    /// <summary>A successful result with no server uses the legacy messaging route without archiving.</summary>
    public bool TryGetPdaService(EntityUid device, out EntityUid? server)
    {
        server = null;
        if (!_telecom.InfrastructureRequired)
            return true;

        var query = EntityQueryEnumerator<MessageServerComponent>();
        while (query.MoveNext(out var uid, out _))
        {
            if (!Covers(uid, device)) continue;
            server = uid;
            return true;
        }
        return false;
    }

    public bool CanReceive(EntityUid? server, EntityUid device) =>
        server is not { } uid || HasComp<MessageServerComponent>(uid) && Covers(uid, device);

    private bool Covers(EntityUid server, EntityUid device)
    {
        if (!_telecom.IsOnline(server, true) || TerminatingOrDeleted(device)) return false;
        return _telecom.CanReachMaps(Transform(server).MapID, Transform(device).MapID);
    }

    public void Record(EntityUid server, PdaMessageLogEntry entry)
    {
        if (!TryComp<MessageServerComponent>(server, out var comp)) return;
        comp.Messages.Add(entry);
        comp.Revision++;
        var limit = Math.Clamp(comp.MaxMessages, 1, 10000);
        if (comp.Messages.Count > limit) comp.Messages.RemoveRange(0, comp.Messages.Count - limit);
        // The periodic UI refresh batches new records into one snapshot.
    }

    private void OnOpened(Entity<MessageServerComponent> ent, ref BoundUIOpenedEvent args)
    {
        if (args.UiKey.Equals(MessageServerUiKey.Key)) UpdateUi(ent, ent.Comp);
    }

    private void UpdateUi(EntityUid uid, MessageServerComponent comp)
    {
        if (!_ui.HasUi(uid, MessageServerUiKey.Key)) return;
        var online = _telecom.IsOnline(uid, true);
        comp.LastUiOnline = online;
        comp.LastUiRevision = comp.Revision;
        _ui.SetUiState(uid, MessageServerUiKey.Key,
            new MessageServerUiState(online, comp.Revision, online ? comp.Messages.ToList() : new()));
    }

    private bool UpdateMachine(EntityUid uid)
    {
        var online = _telecom.IsOnline(uid, true);
        _ambient.SetAmbience(uid, online);
        _appearance.SetData(uid, TelecomVisuals.Online, online);
        return online;
    }

    private void OnMessagePower(Entity<MessageServerComponent> ent, ref PowerChangedEvent args)
    {
        UpdateMachine(ent);
        UpdateUi(ent, ent.Comp);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        _accumulator += frameTime;
        if (_accumulator < 1f) return;
        _accumulator = 0;
        var servers = EntityQueryEnumerator<MessageServerComponent>();
        while (servers.MoveNext(out var uid, out var comp))
        {
            var online = UpdateMachine(uid);
            if (online)
                _trigger.Trigger(uid, key: "adt-pda-ambience", predicted: false);
            if (_ui.IsUiOpen(uid, MessageServerUiKey.Key) &&
                (comp.LastUiOnline != online || comp.LastUiRevision != comp.Revision))
                UpdateUi(uid, comp);
        }
        var refresh = new PdaServicesRefreshEvent();
        RaiseLocalEvent(ref refresh);
    }

}
