using Content.Server.ADT.Language;
using Content.Server.Chat.Systems;
using Content.Server.Destructible;
using Content.Shared.ActionBlocker;
using Content.Shared.ADT.Language;
using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Content.Shared.Database;
using Content.Shared.Holopad;
using Content.Shared.Power;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Silicons.StationAi;
using Content.Shared.Telephone;
using Robust.Shared.Spawners;

namespace Content.Server.ADT.Silicons.StationAiOverhaul;

[RegisterComponent]
public sealed partial class StationAiProjectionComponent : Component
{
    public EntityUid Pad;
}

public sealed partial class StationAiEffectsSystem
{
    [Dependency] private SharedPowerStateSystem _powerState = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;
    [Dependency] private SharedHolopadSystem _holopads = default!;
    [Dependency] private SharedTelephoneSystem _telephone = default!;
    [Dependency] private SharedPowerReceiverSystem _power = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private SharedLanguageSystem _languages = default!;
    [Dependency] private ActionBlockerSystem _blocker = default!;

    private void InitializeSensors()
    {
        SubscribeLocalEvent<StationAiBrainComponent, StationAiBroadcastEvent>(OnBroadcast);
        SubscribeLocalEvent<StationAiBrainComponent, StationAiProgramInputMessage>(OnInput);
        SubscribeLocalEvent<StationAiBroadcastComponent, TelephoneStateChangeEvent>(OnTelephoneStateChange);
        SubscribeLocalEvent<StationAiBroadcastComponent, PowerChangedEvent>(OnBroadcastPower);
        SubscribeLocalEvent<StationAiBroadcastComponent, AnchorStateChangedEvent>(OnBroadcastAnchor);
        SubscribeLocalEvent<StationAiBroadcastComponent, ComponentShutdown>(OnBroadcastShutdown);
        SubscribeLocalEvent<StationAiProjectionComponent, EntityTerminatingEvent>(OnProjectionTerminating);
    }

    private void OnBroadcast(Entity<StationAiBrainComponent> ent, ref StationAiBroadcastEvent args)
    {
        if (!args.Handled && _projects.CanUseAbility(ent, AiProjectId.HoloBroadcast))
            args.Handled = _ui.TryOpenUi(ent.Owner, StationAiProgramUiKey.Broadcast, ent.Owner);
    }

    private void OnInput(Entity<StationAiBrainComponent> ent, ref StationAiProgramInputMessage msg)
    {
        if (msg.Actor != ent.Owner || msg.UiKey is not StationAiProgramUiKey.Broadcast ||
            !_ui.IsUiOpen(ent.Owner, StationAiProgramUiKey.Broadcast, ent.Owner) ||
            string.IsNullOrWhiteSpace(msg.Text) || !StationAiProgramInputMessage.IsValidInput(msg.Text))
            return;

        _ui.CloseUi(ent.Owner, StationAiProgramUiKey.Broadcast, ent.Owner);
        Broadcast(ent, msg.Text.Trim());
    }

    private void OnTelephoneStateChange(Entity<StationAiBroadcastComponent> ent, ref TelephoneStateChangeEvent args)
    {
        if (args.NewState != TelephoneState.Idle)
            RemComp<StationAiBroadcastComponent>(ent);
    }

    private void OnBroadcastPower(Entity<StationAiBroadcastComponent> ent, ref PowerChangedEvent args)
    {
        if (!args.Powered)
            RemComp<StationAiBroadcastComponent>(ent);
    }

    private void OnBroadcastAnchor(Entity<StationAiBroadcastComponent> ent, ref AnchorStateChangedEvent args)
    {
        if (!args.Anchored)
            RemComp<StationAiBroadcastComponent>(ent);
    }

    private void OnBroadcastShutdown(Entity<StationAiBroadcastComponent> ent, ref ComponentShutdown args)
    {
        if (!TerminatingOrDeleted(ent.Comp.Projection))
            QueueDel(ent.Comp.Projection);
        if (!TerminatingOrDeleted(ent) && TryComp<HolopadComponent>(ent, out var pad) && pad.Hologram == null)
            _powerState.TrySetWorkingState(ent.Owner, false);
    }

    private void OnProjectionTerminating(Entity<StationAiProjectionComponent> ent, ref EntityTerminatingEvent args)
    {
        var pad = ent.Comp.Pad;
        if (!TerminatingOrDeleted(pad) && TryComp<StationAiBroadcastComponent>(pad, out var broadcast) && broadcast.Projection == ent.Owner)
            RemComp<StationAiBroadcastComponent>(pad);
    }

    internal LanguagePrototype? BroadcastLanguage(EntityUid brain)
    {
        var current = _languages.GetCurrentLanguage(brain);
        if (current.Vocal && current.LanguageType is Generic)
            return current;

        if (_languages.GetLanguagesKnowledged(brain, LanguageKnowledge.Speak, out var known, out _))
        {
            foreach (var id in known.Keys)
            {
                var language = _languages.GetLanguage(id);
                if (language.Vocal && language.LanguageType is Generic)
                    return language;
            }
        }
        return null;
    }

    private void Broadcast(EntityUid brain, string text)
    {
        if (!_projects.CanUseAbility(brain, AiProjectId.HoloBroadcast) || !_blocker.CanSpeak(brain))
            return;

        if (BroadcastLanguage(brain) is not { } language)
        {
            _popup.PopupEntity(Loc.GetString("adt-ai-broadcast-no-language"), brain, brain);
            return;
        }

        var name = Loc.GetString("holopad-hologram-name", ("name", brain));
        var duration = AiProjects.BroadcastSeconds + _projects.Modifier(brain, AiModifier.BroadcastDuration);
        var broadcast = new ChatSystem.VoiceBroadcast(_chat, text, name, language, persistent: true);
        var count = 0;
        var grid = Transform(brain).GridUid;
        var query = EntityQueryEnumerator<HolopadComponent, TelephoneComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var pad, out var phone, out var xform))
        {
            if (xform.GridUid != grid || !xform.Anchored || pad.HologramProtoId == null || pad.User != null ||
                pad.Hologram != null || HasComp<StationAiCoreComponent>(uid) || !_power.IsPowered(uid) ||
                HasComp<StationAiBroadcastComponent>(uid) ||
                _telephone.IsTelephoneEngaged((uid, phone)) || _holopads.IsHolopadControlLocked((uid, pad)) ||
                _holopads.IsHolopadBroadcastOnCoolDown((uid, pad)) ||
                TryComp<DestructibleComponent>(uid, out var structure) && structure.IsBroken)
                continue;

            var projection = SpawnAttachedTo(pad.HologramProtoId, xform.Coordinates);
            var marker = EnsureComp<StationAiBroadcastComponent>(uid);
            marker.Projection = projection;
            Dirty(uid, marker);
            EnsureComp<StationAiProjectionComponent>(projection).Pad = uid;
            _powerState.TrySetWorkingState(uid, true);
            var hologram = Comp<HolopadHologramComponent>(projection);
            hologram.LinkedEntity = brain;
            Dirty(projection, hologram);
            EnsureComp<TimedDespawnComponent>(projection).Lifetime = duration;
            broadcast.Speak(projection, uid);
            count++;
        }

        if (count == 0)
        {
            _popup.PopupEntity(Loc.GetString("adt-ai-broadcast-failed"), brain, brain);
            return;
        }

        broadcast.Flush();
        _projects.TryConsumeCharge(brain, AiProjectId.HoloBroadcast);
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(brain):user} broadcast to {count} holopads: {text}");
        var confirmation = _projects.Modifier(brain, AiModifier.DeliveryReceipt) > 0
            ? Loc.GetString("adt-ai-delivered", ("count", count))
            : Loc.GetString("adt-ai-broadcast-sent");
        _popup.PopupEntity(confirmation, brain, brain);
    }
}
