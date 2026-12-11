using System.Linq;
using Content.Server.Audio;
using Content.Shared.Power;
using Content.Shared.ADT.Language;
using Content.Shared.ADT.Telecommunications;
using Content.Server.Power.Components;
using Robust.Server.GameObjects;
using Robust.Shared.Map;

namespace Content.Server.ADT.Telecommunications;

public sealed partial class TelecomCoreSystem
{
    [Dependency] private UserInterfaceSystem _ui = default!;
    [Dependency] private AmbientSoundSystem _ambient = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    private float _uiAccumulator;
    private readonly Dictionary<EntityUid, string> _feedback = new();

    private void InitializeUi()
    {
        SubscribeLocalEvent<TelecomCoreComponent, BoundUIOpenedEvent>(OnCoreOpened);
        SubscribeLocalEvent<TelecomCoreComponent, PowerChangedEvent>(OnCorePowerChanged);
        SubscribeLocalEvent<TelecomRelayComponent, BoundUIOpenedEvent>(OnRelayOpened);
        SubscribeLocalEvent<TelecomCoreComponent, TelecomActionMessage>(OnCoreAction);
        SubscribeLocalEvent<TelecomRelayComponent, TelecomActionMessage>(OnRelayAction);
        SubscribeLocalEvent<TelecomRelayComponent, ComponentShutdown>(OnRelayShutdown);
    }

    private void OnCorePowerChanged(Entity<TelecomCoreComponent> ent, ref PowerChangedEvent args) =>
        _ambient.SetAmbience(ent, IsOnline(ent, ent.Comp.Enabled));

    private void OnRelayShutdown(Entity<TelecomRelayComponent> ent, ref ComponentShutdown args) => _feedback.Remove(ent);
    private void OnCoreOpened(Entity<TelecomCoreComponent> ent, ref BoundUIOpenedEvent args) => UpdateUi(ent);
    private void OnRelayOpened(Entity<TelecomRelayComponent> ent, ref BoundUIOpenedEvent args) => UpdateUi(ent);

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        _uiAccumulator += frameTime;
        if (_uiAccumulator < 1f) return;
        _uiAccumulator = 0;
        var relays = EntityQueryEnumerator<TelecomRelayComponent>();
        while (relays.MoveNext(out var uid, out var relay))
        {
            if (relay.LinkedCore is { } linked && !HasComp<TelecomCoreComponent>(linked)) UnlinkRelay(uid);
            if (relay.AutolinkId != null && relay.LinkedCore == null)
            {
                var cores = EntityQueryEnumerator<TelecomCoreComponent>();
                while (cores.MoveNext(out var coreUid, out var core))
                {
                    if (core.NetworkId != relay.AutolinkId) continue;
                    relay.LinkedCore = coreUid;
                    relay.AutolinkId = null;
                    break;
                }
            }
            _appearance.SetData(uid, TelecomVisuals.Online, IsOnline(uid, relay.Enabled));
            if (_ui.IsUiOpen(uid, TelecomUiKey.Key)) UpdateUi(uid);
        }
        var query = EntityQueryEnumerator<TelecomCoreComponent>();
        while (query.MoveNext(out var uid, out var core))
        {
            var online = IsOnline(uid, core.Enabled);
            _appearance.SetData(uid, TelecomVisuals.Online, online);
            _ambient.SetAmbience(uid, online);
            if (_ui.IsUiOpen(uid, TelecomUiKey.Key)) UpdateUi(uid);
        }
    }

    private bool CanConfigure(EntityUid uid, TelecomActionMessage msg) =>
        msg.UiKey.Equals(TelecomUiKey.Key) && _ui.IsUiOpen(uid, TelecomUiKey.Key, msg.Actor) &&
        TryComp<ApcPowerReceiverComponent>(uid, out var power) && power.Powered;

    private static bool ValidText(string text, int limit) => !string.IsNullOrWhiteSpace(text) &&
        text.Length <= limit && !text.Any(char.IsControl);

    private void OnCoreAction(Entity<TelecomCoreComponent> ent, ref TelecomActionMessage msg)
    {
        if (!CanConfigure(ent, msg)) return;
        var core = ent.Comp;
        var settings = core.Settings;
        var accepted = true;
        switch (msg.Action)
        {
            case TelecomAction.Power when bool.TryParse(msg.Value, out var power): core.Enabled = power; break;
            case TelecomAction.Rename when ValidText(msg.Value, 64): core.NetworkId = msg.Value.Trim(); break;
            case TelecomAction.Password when ValidText(msg.Value, 64): core.LinkPassword = msg.Value; break;
            case TelecomAction.ShowJobIcons when bool.TryParse(msg.Value, out var icons): settings.ShowJobIcons = icons; break;
            case TelecomAction.NameColor when bool.TryParse(msg.Value, out var nc): settings.NameColor = nc; break;
            case TelecomAction.CommandBold when bool.TryParse(msg.Value, out var cb): settings.CommandBold = cb; break;
            case TelecomAction.JobIconAtEnd when bool.TryParse(msg.Value, out var atEnd): settings.JobIconAtEnd = atEnd; break;
            case TelecomAction.Language when IsConversionLanguage(ent, msg.Value == "" ? null : msg.Value):
                settings.Language = msg.Value == "" ? null : msg.Value; break;
            case TelecomAction.Import: accepted = TryImportSettings(ent, msg.Value); break;
            case TelecomAction.AddFilter when ValidText(msg.Value, 128) && core.BlockedSenders.Count < 64:
                core.BlockedSenders.Add(msg.Value.Trim()); break;
            case TelecomAction.RemoveFilter: core.BlockedSenders.Remove(msg.Value); break;
            case TelecomAction.Unlink:
                var relayUid = GetEntity(msg.Target);
                if (TryComp<TelecomRelayComponent>(relayUid, out var relay) && relay.LinkedCore == ent.Owner && !relay.HiddenLink)
                    UnlinkRelay(relayUid);
                else accepted = false;
                break;
            default: accepted = false; break;
        }
        _feedback[ent] = Loc.GetString(accepted ? "adt-telecom-saved" : "adt-telecom-invalid");
        UpdateUi(ent);
    }

    private void OnRelayAction(Entity<TelecomRelayComponent> ent, ref TelecomActionMessage msg)
    {
        if (!CanConfigure(ent, msg)) return;
        var accepted = true;
        switch (msg.Action)
        {
            case TelecomAction.Power when bool.TryParse(msg.Value, out var power): ent.Comp.Enabled = power; break;
            case TelecomAction.Rename when ValidText(msg.Value, 64): ent.Comp.NetworkId = msg.Value.Trim(); break;
            case TelecomAction.HideLink when ent.Comp.LinkedCore != null && bool.TryParse(msg.Value, out var hidden):
                ent.Comp.HiddenLink = hidden; break;
            case TelecomAction.Link: accepted = TryLinkRelay(ent, GetEntity(msg.Target), msg.Value); break;
            case TelecomAction.Unlink: UnlinkRelay(ent); break;
            default: accepted = false; break;
        }
        _feedback[ent] = Loc.GetString(accepted ? "adt-telecom-saved" : "adt-telecom-invalid");
        UpdateUi(ent);
    }

    public TelecomUiState BuildUiState(EntityUid uid)
    {
        var state = new TelecomUiState { Address = GetNetEntity(uid).ToString(), Feedback = _feedback.GetValueOrDefault(uid, "") };
        if (TryComp<TelecomCoreComponent>(uid, out var core))
        {
            state.IsCore = true;
            state.NetworkId = core.NetworkId;
            state.Enabled = core.Enabled;
            state.Online = IsOnline(uid, core.Enabled);
            state.Settings = EffectiveSettings(uid, core);
            state.UnrestrictedLanguages = core.AllLanguagesUnlocked;
            state.LinkPassword = core.LinkPassword;
            state.Maps = GetCoverage(uid, core).Select(m => m.GetHashCode()).OrderBy(m => m).ToList();
            state.ExportedSettings = ExportSettings(state.Settings);
            state.BlockedSenders = core.BlockedSenders.OrderBy(n => n, StringComparer.Ordinal).ToList();
            var basicLanguages = core.AllLanguagesUnlocked ? null : BasicLanguages();
            state.Languages = _prototypes.EnumeratePrototypes<LanguagePrototype>()
                .Where(l => IsSupportedConversionLanguage(l) && (basicLanguages == null || basicLanguages.Contains(l.ID)))
                .OrderBy(l => l.ID, StringComparer.Ordinal)
                .Select(l => new TelecomLanguageEntry(l.ID, l.LocalizedName)).ToList();
            var relays = EntityQueryEnumerator<TelecomRelayComponent, TransformComponent>();
            while (relays.MoveNext(out var relayUid, out var relay, out var transform))
                if (relay.LinkedCore == uid && !relay.HiddenLink)
                    state.Devices.Add(new(GetNetEntity(relayUid), relay.NetworkId, transform.MapID.GetHashCode(), IsOnline(relayUid, relay.Enabled)));
        }
        else if (TryComp<TelecomRelayComponent>(uid, out var relay))
        {
            state.NetworkId = relay.NetworkId;
            state.Enabled = relay.Enabled;
            state.Online = IsOnline(uid, relay.Enabled);
            state.HiddenLink = relay.HiddenLink;
            if (relay.LinkedCore is { } coreUid && TryComp<TelecomCoreComponent>(coreUid, out var linked))
            {
                state.LinkedCore = GetNetEntity(coreUid);
                state.CoreNetworkId = linked.NetworkId;
            }
            else
            {
                var cores = EntityQueryEnumerator<TelecomCoreComponent, TransformComponent>();
                while (cores.MoveNext(out var availableUid, out var available, out var transform))
                    state.Devices.Add(new(GetNetEntity(availableUid), available.NetworkId, transform.MapID.GetHashCode(), IsOnline(availableUid, available.Enabled)));
            }
        }
        return state;
    }

    private void UpdateUi(EntityUid uid)
    {
        var state = BuildUiState(uid);
        _appearance.SetData(uid, TelecomVisuals.Online, state.Online);
        if (state.IsCore) _ambient.SetAmbience(uid, state.Online);
        _ui.SetUiState(uid, TelecomUiKey.Key, state);
    }
}
