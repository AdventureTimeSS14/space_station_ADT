using System.Diagnostics.CodeAnalysis;
using Content.Server.ADT.Holopad;
using Content.Server.Chat.Systems;
using Content.Server.Power.EntitySystems;
using Content.Shared.ADT.Holograms;
using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Content.Shared.Chat;
using Content.Shared.Examine;
using Content.Shared.Holopad;
using Content.Shared.Silicons.StationAi;
using Content.Shared.StationAi;
using Content.Shared.Telephone;
using Robust.Shared.Map.Components;
using Robust.Shared.Player;

namespace Content.Server.Holopad;

public sealed partial class HolopadSystem
{
    [Dependency] private ExamineSystemShared _examine = default!;
    [Dependency] private SharedMapSystem _map = default!;

    private readonly List<EntityUid> _anchored = new();

    private void InitializeRoaming()
    {
        SubscribeLocalEvent<ADTHologramEyeComponent, MoveEvent>(OnHologramEyeMove);
        SubscribeLocalEvent<ExpandICChatRecipientsEvent>(OnExpandHologramRecipients);
        SubscribeLocalEvent<ADTRoamingHologramComponent, ComponentShutdown>(OnRoamingHologramShutdown);
    }

    private void OnHologramEyeMove(Entity<ADTHologramEyeComponent> ent, ref MoveEvent args)
    {
        if (args.OnlyRotation)
            return;

        if (!IsRoaming(ent))
        {
            RemCompDeferred<ADTHologramEyeComponent>(ent);
            return;
        }

        var xform = args.Component;
        var tile = (xform.GridUid, _xformSystem.GetGridOrMapTilePosition(ent, xform));
        var outOfRange = !IsInProjectionRange(ent.Comp.Holopad, (ent.Owner, xform));

        if (ent.Comp.LastTile != tile || outOfRange)
        {
            ent.Comp.LastTile = tile;
            ent.Comp.Blocked = outOfRange || !CanProject(ent.Comp.Holopad, (ent.Owner, xform));

            if (ent.Comp.Blocked && !TryTransferHologram(ent, xform))
            {
                if (outOfRange)
                    EndRoaming(ent);

                return;
            }

            if (TryComp<TelephoneComponent>(ent.Comp.Core, out var telephone))
                _telephoneSystem.RefreshIdleTimer((ent.Comp.Core, telephone));
        }

        if (!ent.Comp.Blocked)
            _xformSystem.SetCoordinates(ent.Comp.Hologram, xform.Coordinates);
    }

    private void OnExpandHologramRecipients(ExpandICChatRecipientsEvent ev)
    {
        if (!TryComp(ev.Source, out TransformComponent? sourceXform))
            return;

        var whisper = Math.Abs(ev.VoiceRange - SharedChatSystem.WhisperMuffledRange) < 0.01f;

        var query = EntityQueryEnumerator<ADTHologramEyeComponent>();
        while (query.MoveNext(out var uid, out var eye))
        {
            if (!IsRoaming((uid, eye)) || !TryComp<ActorComponent>(eye.User, out var actor))
                continue;

            if (!sourceXform.Coordinates.TryDistance(EntityManager, Transform(eye.Hologram).Coordinates, out var distance) || distance >= ev.VoiceRange)
                continue;

            var muffled = whisper && distance >= SharedChatSystem.WhisperClearRange;
            ev.Recipients.TryAdd(actor.PlayerSession, new ChatSystem.ICChatRecipientData(distance, false, Muffled: muffled));
        }
    }

    private void OnRoamingHologramShutdown(Entity<ADTRoamingHologramComponent> ent, ref ComponentShutdown args)
    {
        var holopad = ent.Comp.Holopad;
        if (TerminatingOrDeleted(holopad) || !TryComp<ADTHolopadRoamingComponent>(holopad, out var roaming) || roaming.PreviousVisionRange is not { } range)
            return;

        if (TryComp<HolopadComponent>(holopad, out var holopadComp) && holopadComp.Hologram is { } current && current != ent.Owner && HasComp<ADTRoamingHologramComponent>(current))
            return;

        roaming.PreviousVisionRange = null;

        if (TryComp<StationAiVisionComponent>(holopad, out var vision))
            _stationAiSystem.SetVisionRange((holopad, vision), range);
    }

    private void StartRoaming(Entity<HolopadComponent> holopad, Entity<StationAiCoreComponent?> core, EntityUid user)
    {
        if (HasComp<ADTHolopadRoamingComponent>(holopad))
            _stationAiSystem.SwitchRemoteEntityMode(core, true);

        if (core.Comp?.RemoteEntity is not { } eye || !TryProjectRoaming(holopad, core, eye, user))
            _stationAiSystem.SwitchRemoteEntityMode(core, false);
    }

    private bool TryProjectRoaming(Entity<HolopadComponent> holopad, EntityUid core, EntityUid eye, EntityUid user)
    {
        if (!TryComp<ADTHolopadRoamingComponent>(holopad, out var roaming) || holopad.Comp.Hologram is not { } hologram)
            return false;

        _xformSystem.Unanchor(hologram);
        EntityManager.AddComponents(hologram, roaming.HologramComponents);

        if (TryComp<ADTHoloBeamComponent>(hologram, out var beam))
        {
            beam.Source = holopad;
            Dirty(hologram, beam);
        }

        if (!HasComp<ADTRoamingHologramComponent>(hologram) && TryComp<StationAiVisionComponent>(holopad, out var vision))
        {
            AddComp<ADTRoamingHologramComponent>(hologram).Holopad = holopad.Owner;
            roaming.PreviousVisionRange ??= vision.Range;
            _stationAiSystem.SetVisionRange((holopad.Owner, vision), roaming.Range);
        }

        var comp = EnsureComp<ADTHologramEyeComponent>(eye);
        comp.Core = core;
        comp.User = user;
        comp.Holopad = holopad;
        comp.Hologram = hologram;
        comp.LastTile = null;
        comp.Blocked = false;
        return true;
    }

    private bool TryTransferHologram(Entity<ADTHologramEyeComponent> ent, TransformComponent xform)
    {
        if (!TryComp<TelephoneComponent>(ent.Comp.Core, out var coreTelephone) || !TryComp<HolopadComponent>(ent.Comp.Core, out var coreHolopad))
            return false;

        var core = new Entity<TelephoneComponent>(ent.Comp.Core, coreTelephone);
        if (coreTelephone.LinkedTelephones.Count != 1 || !TryFindHolopad(ent, core, xform, out var target))
            return false;

        var user = ent.Comp.User;
        var previous = ent.Comp.Holopad;
        var uiOpen = _userInterfaceSystem.IsUiOpen(previous, HolopadUiKey.InteractionWindow, user);
        _userInterfaceSystem.CloseUi(previous, HolopadUiKey.InteractionWindow, user);

        _telephoneSystem.TerminateTelephoneCalls(core);
        _telephoneSystem.CallTelephone(core, (target.Value, target.Value.Comp2), user, new TelephoneCallOptions
        {
            ForceConnect = true,
            MuteReceiver = true,
        });

        if (!_telephoneSystem.IsSourceConnectedToReceiver(core, (target.Value, target.Value.Comp2)))
            return false;

        LinkHolopadToUser((ent.Comp.Core, coreHolopad), user);

        if (!TryProjectRoaming((target.Value, target.Value.Comp1), ent.Comp.Core, ent, user))
            return false;

        ent.Comp.LastTile = (xform.GridUid, _xformSystem.GetGridOrMapTilePosition(ent, xform));

        if (uiOpen)
            _userInterfaceSystem.OpenUi(target.Value.Owner, HolopadUiKey.InteractionWindow, user);

        return true;
    }

    private bool TryFindHolopad(
        Entity<ADTHologramEyeComponent> ent,
        Entity<TelephoneComponent> core,
        TransformComponent xform,
        [NotNullWhen(true)] out Entity<HolopadComponent, TelephoneComponent>? target)
    {
        target = null;

        var query = EntityQueryEnumerator<ADTHolopadRoamingComponent, HolopadComponent, TelephoneComponent>();
        while (query.MoveNext(out var uid, out _, out var holopad, out var telephone))
        {
            if (uid == ent.Comp.Holopad || HasComp<StationAiCoreComponent>(uid) || HasComp<StationAiBroadcastComponent>(uid))
                continue;

            if (_telephoneSystem.IsTelephoneEngaged((uid, telephone)) || IsHolopadControlLocked((uid, holopad), ent.Comp.User))
                continue;

            if (!_telephoneSystem.IsSourceAbleToReachReceiver(core, (uid, telephone)) || !CanProject(uid, (ent.Owner, xform)))
                continue;

            target = new Entity<HolopadComponent, TelephoneComponent>(uid, holopad, telephone);
            return true;
        }

        return false;
    }

    private void EndRoaming(Entity<ADTHologramEyeComponent> ent)
    {
        _popupSystem.PopupEntity(Loc.GetString("adt-holopad-hologram-lost"), ent, ent.Comp.User);

        if (TryComp<TelephoneComponent>(ent.Comp.Core, out var telephone))
            _telephoneSystem.EndTelephoneCalls((ent.Comp.Core, telephone));
    }

    private bool IsRoaming(Entity<ADTHologramEyeComponent> ent)
    {
        return !TerminatingOrDeleted(ent.Comp.Hologram)
               && TryComp<HolopadComponent>(ent.Comp.Holopad, out var holopad)
               && holopad.Hologram == ent.Comp.Hologram;
    }

    private bool IsInProjectionRange(EntityUid holopad, Entity<TransformComponent> eye)
    {
        return TryComp<ADTHolopadRoamingComponent>(holopad, out var roaming)
               && _xformSystem.GetMapCoordinates(holopad).InRange(_xformSystem.GetMapCoordinates(eye.Owner, eye.Comp), roaming.Range);
    }

    private bool CanProject(EntityUid holopad, Entity<TransformComponent> eye)
    {
        var xform = Transform(holopad);

        if (!xform.Anchored || xform.GridUid is not { } grid || grid != eye.Comp.GridUid || !this.IsPowered(holopad, EntityManager))
            return false;

        if (!TryComp<ADTHolopadRoamingComponent>(holopad, out var roaming) || !TryComp<MapGridComponent>(grid, out var gridComp))
            return false;

        if (!_examine.InRangeUnOccluded(_xformSystem.GetMapCoordinates(holopad, xform), _xformSystem.GetMapCoordinates(eye.Owner, eye.Comp), roaming.Range, null))
            return false;

        _anchored.Clear();
        _map.GetAnchoredEntities((grid, gridComp), _xformSystem.GetGridOrMapTilePosition(eye, eye.Comp), _anchored);

        foreach (var anchored in _anchored)
        {
            if (TryComp<OccluderComponent>(anchored, out var occluder) && occluder.Enabled)
                return false;
        }

        return true;
    }
}
