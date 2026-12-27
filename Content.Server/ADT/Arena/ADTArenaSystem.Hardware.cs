using Content.Shared.ADT.Arena;
using Content.Shared.ADT.Arena.Components;
using Content.Shared.ADT.InconnuOS;
using Content.Shared.ADT.InconnuOS.Components;
using Content.Shared.Examine;
using Content.Shared.Hands;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Power;
using Content.Shared.Verbs;
using Robust.Shared.Containers;

namespace Content.Server.ADT.Arena;

public sealed partial class ADTArenaSystem
{
    private void InitializeHardware()
    {
        SubscribeLocalEvent<ADTArenaConsoleComponent, ActivateInWorldEvent>(OnConsoleActivate);
        SubscribeLocalEvent<ADTArenaConsoleComponent, InteractUsingEvent>(OnConsoleInteractUsing);
        SubscribeLocalEvent<ADTArenaConsoleComponent, ExaminedEvent>(OnConsoleExamined);
        SubscribeLocalEvent<ADTArenaConsoleComponent, EntInsertedIntoContainerMessage>(OnConsoleInserted);
        SubscribeLocalEvent<ADTArenaConsoleComponent, EntRemovedFromContainerMessage>(OnConsoleRemoved);
        SubscribeLocalEvent<ADTArenaConsoleComponent, ADTOsPowerChangedEvent>(OnConsolePowerChanged);
        SubscribeLocalEvent<ADTArenaConsoleComponent, MoveEvent>(OnConsoleMove);
        SubscribeLocalEvent<ADTArenaConsoleComponent, ComponentShutdown>(OnConsoleShutdown);

        SubscribeLocalEvent<ADTArenaGamepadComponent, UseInHandEvent>(OnPadUseInHand);
        SubscribeLocalEvent<ADTArenaGamepadComponent, GetVerbsEvent<AlternativeVerb>>(OnPadVerbs);
        SubscribeLocalEvent<ADTArenaGamepadComponent, ExaminedEvent>(OnPadExamined);
        SubscribeLocalEvent<ADTArenaGamepadComponent, GotEquippedHandEvent>(OnPadEquipped);
        SubscribeLocalEvent<ADTArenaGamepadComponent, GotUnequippedHandEvent>(OnPadUnequipped);
        SubscribeLocalEvent<ADTArenaGamepadComponent, ComponentShutdown>(OnPadShutdown);

        SubscribeLocalEvent<ADTArenaHdmiCableComponent, AfterInteractEvent>(OnCableAfterInteract);
        SubscribeLocalEvent<ADTArenaHdmiCableComponent, GotUnequippedHandEvent>(OnCableUnequipped);
        SubscribeLocalEvent<ADTArenaCableHolderComponent, MoveEvent>(OnCableHolderMove);

        SubscribeLocalEvent<ADTArenaTvComponent, ActivateInWorldEvent>(OnTvActivate);
        SubscribeLocalEvent<ADTArenaTvComponent, GetVerbsEvent<AlternativeVerb>>(OnTvVerbs);
        SubscribeLocalEvent<ADTArenaTvComponent, PowerChangedEvent>(OnTvPowerChanged);
        SubscribeLocalEvent<ADTArenaTvComponent, MoveEvent>(OnTvMove);
        SubscribeLocalEvent<ADTArenaTvComponent, EntRemovedFromContainerMessage>(OnTvCableRemoved);
        SubscribeLocalEvent<ADTArenaTvComponent, ComponentShutdown>(OnTvShutdown);
    }

    private void OnConsoleActivate(Entity<ADTArenaConsoleComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled || !args.Complex || !TryComp<ADTOperatingSystemComponent>(ent, out var os))
            return;

        args.Handled = true;

        var now = _timing.CurTime;

        if (now < ent.Comp.NextPower || (!os.Running && !_power.IsPowered(ent.Owner)))
            return;

        ent.Comp.NextPower = now + ent.Comp.PowerDelay;
        _audio.PlayPvs(ent.Comp.PowerSound, ent);

        if (os.Running)
            _os.PowerOff((ent.Owner, os));
        else
            _os.PowerOn((ent.Owner, os));
    }

    private void OnConsoleInteractUsing(Entity<ADTArenaConsoleComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || !TryComp<ADTArenaGamepadComponent>(args.Used, out var pad))
            return;

        args.Handled = true;
        Pair(ent, (args.Used, pad), args.User);
    }

    private void Pair(Entity<ADTArenaConsoleComponent> console, Entity<ADTArenaGamepadComponent> pad, EntityUid user)
    {
        if (pad.Comp.Console == console.Owner)
        {
            _popup.PopupEntity(Loc.GetString("adt-arena-pad-already-paired"), console, user);
            return;
        }

        Unpair(pad);

        if (console.Comp.Pads.TryGetValue(pad.Comp.Team, out var old) && TryComp<ADTArenaGamepadComponent>(old, out var oldPad))
            Unpair((old, oldPad));

        console.Comp.Pads[pad.Comp.Team] = pad;
        pad.Comp.Console = console;
        Dirty(pad);

        _audio.PlayPvs(console.Comp.PairSound, console);
        _popup.PopupEntity(Loc.GetString("adt-arena-pad-paired"), console, user);
        SyncConsole(console);
    }

    private void Unpair(Entity<ADTArenaGamepadComponent> pad)
    {
        if (pad.Comp.Console is not { } consoleUid)
            return;

        pad.Comp.Console = null;
        Dirty(pad);

        if (!TryComp<ADTArenaConsoleComponent>(consoleUid, out var console))
            return;

        if (console.Pads.TryGetValue(pad.Comp.Team, out var current) && current == pad.Owner)
            console.Pads.Remove(pad.Comp.Team);

        SyncConsole((consoleUid, console));
    }

    private void OnConsoleExamined(Entity<ADTArenaConsoleComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        if (ent.Comp.Disc is { } game && _prototypes.TryIndex(game, out var proto))
            args.PushMarkup(Loc.GetString("adt-arena-console-examine-disc", ("game", Loc.GetString(proto.Name))));

        args.PushMarkup(Loc.GetString("adt-arena-console-examine-pads", ("count", ent.Comp.Pads.Count)));
    }

    private void OnConsoleInserted(Entity<ADTArenaConsoleComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        if (args.Container.ID != ent.Comp.DiscSlot)
            return;

        _appearance.SetData(ent, ADTArenaConsoleVisuals.Disc, true);
        ent.Comp.Disc = CompOrNull<ADTArenaDiscComponent>(args.Entity)?.Game;
        TryStartInstall(ent);
        SyncConsole(ent);
    }

    private void OnConsoleRemoved(Entity<ADTArenaConsoleComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (args.Container.ID != ent.Comp.DiscSlot)
            return;

        _appearance.SetData(ent, ADTArenaConsoleVisuals.Disc, false);
        ent.Comp.Disc = null;
        ent.Comp.Installing = null;
        SyncConsole(ent);
    }

    private void OnConsolePowerChanged(Entity<ADTArenaConsoleComponent> ent, ref ADTOsPowerChangedEvent args)
    {
        _light.SetEnabled(ent, args.Running);

        if (args.Running)
        {
            TryStartInstall(ent);
        }
        else
        {
            ent.Comp.Installing = null;
            EndSession(ent);
        }

        SyncConsole(ent);

        if (ent.Comp.Tv is { } tv)
            UpdateTv(tv);
    }

    private void TryStartInstall(Entity<ADTArenaConsoleComponent> console)
    {
        if (!TryComp<ADTOperatingSystemComponent>(console, out var os) || !os.Running)
            return;

        if (console.Comp.Disc is not { } gameId || !_prototypes.TryIndex(gameId, out var game))
            return;

        if (console.Comp.Installed.Contains(gameId) || console.Comp.Installing != null)
            return;

        console.Comp.Installing = gameId;
        console.Comp.InstallStart = _timing.CurTime;
        console.Comp.InstallEnd = console.Comp.InstallStart + game.InstallTime;
        Dirty(console);
    }

    private void FinishInstall(Entity<ADTArenaConsoleComponent> console)
    {
        if (console.Comp.Installing is not { } game)
            return;

        console.Comp.Installing = null;

        if (!console.Comp.Installed.Contains(game))
            console.Comp.Installed.Add(game);

        _audio.PlayPvs(console.Comp.InstalledSound, console);
        Dirty(console);
    }

    private void OnConsoleMove(Entity<ADTArenaConsoleComponent> ent, ref MoveEvent args)
    {
        if (ent.Comp.Tv is { } tv && TryComp<ADTArenaTvComponent>(tv, out var tvComp))
        {
            if (!_transform.InRange(ent.Owner, tv, tvComp.CableLength))
                Disconnect((tv, tvComp), null);

            return;
        }

        var holders = EntityQueryEnumerator<ADTArenaCableHolderComponent>();
        while (holders.MoveNext(out var holder, out var holderComp))
        {
            if (holderComp.Cable is not { } cableUid || !TryComp<ADTArenaHdmiCableComponent>(cableUid, out var cable))
                continue;

            if (cable.Console != ent.Owner || cable.Tv != null || _transform.InRange(ent.Owner, holder, cable.Length))
                continue;

            _popup.PopupEntity(Loc.GetString("adt-arena-cable-slips"), holder, holder);
            UnplugEnd((cableUid, cable));
        }
    }

    private void OnConsoleShutdown(Entity<ADTArenaConsoleComponent> ent, ref ComponentShutdown args)
    {
        EndSession(ent);

        foreach (var pad in ent.Comp.Pads.Values)
        {
            if (!TryComp<ADTArenaGamepadComponent>(pad, out var padComp))
                continue;

            padComp.Console = null;
            Dirty(pad, padComp);
        }

        if (ent.Comp.Tv is { } tv && TryComp<ADTArenaTvComponent>(tv, out var tvComp) && !TerminatingOrDeleted(tv))
            Disconnect((tv, tvComp), null);
    }

    private void OnPadUseInHand(Entity<ADTArenaGamepadComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        var user = args.User;

        if (ent.Comp.Console is not { } consoleUid || !TryComp<ADTArenaConsoleComponent>(consoleUid, out var console))
        {
            _popup.PopupEntity(Loc.GetString("adt-arena-pad-not-paired"), user, user);
            return;
        }

        if (!CheckPicture((consoleUid, console), user))
            return;

        JoinRunning(ent, user);

        if (HasComp<ADTArenaPlayerComponent>(user))
            return;

        _ui.OpenUi(consoleUid, ADTComputerUiKey.Key, user);
    }

    private bool CheckPicture(Entity<ADTArenaConsoleComponent> console, EntityUid user)
    {
        if (!_transform.InRange(console.Owner, user, console.Comp.PadRange))
        {
            _popup.PopupEntity(Loc.GetString("adt-arena-pad-out-of-range"), user, user);
            return false;
        }

        if (!TryComp<ADTOperatingSystemComponent>(console, out var os) || !os.Running || os.Crashed)
        {
            _popup.PopupEntity(Loc.GetString("adt-arena-pad-console-off"), user, user);
            return false;
        }

        if (!HasPicture(console))
        {
            _popup.PopupEntity(Loc.GetString("adt-arena-pad-no-picture"), user, user);
            return false;
        }

        return true;
    }

    private bool HasPicture(Entity<ADTArenaConsoleComponent> console)
    {
        return console.Comp.Tv is { } tv
            && TryComp<ADTArenaTvComponent>(tv, out var tvComp)
            && tvComp.Enabled
            && _power.IsPowered(tv);
    }

    private void OnPadVerbs(Entity<ADTArenaGamepadComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || ent.Comp.Console == null)
            return;

        var user = args.User;

        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("adt-arena-verb-unpair"),
            Act = () =>
            {
                Unpair(ent);
                _popup.PopupEntity(Loc.GetString("adt-arena-pad-unpaired"), ent, user);
            },
        });
    }

    private void OnPadExamined(Entity<ADTArenaGamepadComponent> ent, ref ExaminedEvent args)
    {
        if (ent.Comp.Console == null)
            args.PushMarkup(Loc.GetString("adt-arena-pad-examine-unpaired"));
    }

    private void OnPadEquipped(Entity<ADTArenaGamepadComponent> ent, ref GotEquippedHandEvent args)
    {
        JoinRunning(ent, args.User);
    }

    private void OnPadUnequipped(Entity<ADTArenaGamepadComponent> ent, ref GotUnequippedHandEvent args)
    {
        if (TryComp<ADTArenaPlayerComponent>(args.User, out var player) && player.Pad == ent.Owner)
            Detach(args.User);
    }

    private void OnPadShutdown(Entity<ADTArenaGamepadComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Comp.Console is not { } consoleUid || !TryComp<ADTArenaConsoleComponent>(consoleUid, out var console))
            return;

        if (console.Pads.TryGetValue(ent.Comp.Team, out var current) && current == ent.Owner)
        {
            console.Pads.Remove(ent.Comp.Team);
            Dirty(consoleUid, console);
        }
    }

    private void OnCableAfterInteract(Entity<ADTArenaHdmiCableComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target)
            return;

        if (TryComp<ADTArenaConsoleComponent>(target, out var console))
        {
            args.Handled = true;
            PlugIntoConsole(ent, (target, console), args.User);
            return;
        }

        if (TryComp<ADTArenaTvComponent>(target, out var tv))
        {
            args.Handled = true;
            PlugIntoTv(ent, (target, tv), args.User);
        }
    }

    private void PlugIntoConsole(Entity<ADTArenaHdmiCableComponent> cable, Entity<ADTArenaConsoleComponent> console, EntityUid user)
    {
        if (console.Comp.Tv != null)
        {
            _popup.PopupEntity(Loc.GetString("adt-arena-cable-console-busy"), console, user);
            return;
        }

        if (cable.Comp.Console == console.Owner)
        {
            UnplugEnd(cable);
            return;
        }

        var holder = EnsureComp<ADTArenaCableHolderComponent>(user);

        if (holder.Cable is { } old && old != cable.Owner && TryComp<ADTArenaHdmiCableComponent>(old, out var oldCable) && oldCable.Tv == null)
        {
            oldCable.Console = null;
            Dirty(old, oldCable);
        }

        cable.Comp.Console = console;
        Dirty(cable);

        holder.Cable = cable;

        _audio.PlayPvs(console.Comp.PlugSound, console);
    }

    private void PlugIntoTv(Entity<ADTArenaHdmiCableComponent> cable, Entity<ADTArenaTvComponent> tv, EntityUid user)
    {
        if (tv.Comp.Console != null)
        {
            _popup.PopupEntity(Loc.GetString("adt-arena-cable-tv-busy"), tv, user);
            return;
        }

        if (cable.Comp.Console is not { } consoleUid || !TryComp<ADTArenaConsoleComponent>(consoleUid, out var console))
        {
            _popup.PopupEntity(Loc.GetString("adt-arena-cable-plug-console-first"), tv, user);
            return;
        }

        if (console.Tv != null)
        {
            _popup.PopupEntity(Loc.GetString("adt-arena-cable-console-busy"), tv, user);
            return;
        }

        if (!_transform.InRange(consoleUid, tv.Owner, tv.Comp.CableLength))
        {
            _popup.PopupEntity(Loc.GetString("adt-arena-cable-too-far"), tv, user);
            return;
        }

        var slot = _container.EnsureContainer<ContainerSlot>(tv, tv.Comp.CableSlot);
        UnplugEnd(cable);

        if (!_container.Insert(cable.Owner, slot))
            return;

        cable.Comp.Console = consoleUid;
        cable.Comp.Tv = tv;
        Dirty(cable);

        console.Tv = tv;

        tv.Comp.Console = consoleUid;
        Dirty(tv);

        _audio.PlayPvs(tv.Comp.PlugSound, tv);

        UpdateTv(tv);
    }

    private void UnplugEnd(Entity<ADTArenaHdmiCableComponent> cable)
    {
        if (cable.Comp.Tv != null)
            return;

        cable.Comp.Console = null;
        Dirty(cable);

        var holder = Transform(cable).ParentUid;
        if (TryComp<ADTArenaCableHolderComponent>(holder, out var holderComp) && holderComp.Cable == cable.Owner)
            RemCompDeferred<ADTArenaCableHolderComponent>(holder);
    }

    private void Disconnect(Entity<ADTArenaTvComponent> tv, EntityUid? user)
    {
        var consoleUid = tv.Comp.Console;

        tv.Comp.Console = null;
        Dirty(tv);

        if (consoleUid is { } c && TryComp<ADTArenaConsoleComponent>(c, out var console) && console.Tv == tv.Owner)
        {
            EndSession(c);

            console.Tv = null;
            SyncConsole((c, console));
            _audio.PlayPvs(tv.Comp.UnplugSound, tv);
        }

        if (_container.TryGetContainer(tv, tv.Comp.CableSlot, out var slot))
        {
            foreach (var cableUid in _container.EmptyContainer(slot))
            {
                if (TryComp<ADTArenaHdmiCableComponent>(cableUid, out var cable))
                {
                    cable.Console = null;
                    cable.Tv = null;
                    Dirty(cableUid, cable);
                }

                if (user != null)
                    _hands.TryPickupAnyHand(user.Value, cableUid);
            }
        }

        if (!TerminatingOrDeleted(tv))
            UpdateTv(tv);
    }

    private void OnCableUnequipped(Entity<ADTArenaHdmiCableComponent> ent, ref GotUnequippedHandEvent args)
    {
        if (ent.Comp.Tv != null || ent.Comp.Console == null)
            return;

        if (TryComp<ADTArenaCableHolderComponent>(args.User, out var holder) && holder.Cable == ent.Owner)
            RemCompDeferred<ADTArenaCableHolderComponent>(args.User);

        ent.Comp.Console = null;
        Dirty(ent);
    }

    private void OnCableHolderMove(Entity<ADTArenaCableHolderComponent> ent, ref MoveEvent args)
    {
        if (ent.Comp.Cable is not { } cableUid || !TryComp<ADTArenaHdmiCableComponent>(cableUid, out var cable))
            return;

        if (cable.Console is not { } console || cable.Tv != null)
            return;

        if (_transform.InRange(console, ent.Owner, cable.Length))
            return;

        _popup.PopupEntity(Loc.GetString("adt-arena-cable-slips"), ent, ent);
        UnplugEnd((cableUid, cable));
    }

    private void OnTvActivate(Entity<ADTArenaTvComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled || !args.Complex)
            return;

        args.Handled = true;

        if (ent.Comp.Console is { } console && TryComp<ADTArenaConsoleComponent>(console, out var consoleComp) && FindHeldPad(console, args.User) != null)
        {
            if (CheckPicture((console, consoleComp), args.User))
                _ui.OpenUi(console, ADTComputerUiKey.Key, args.User);

            return;
        }

        if (ent.Comp.Screen == ADTArenaTvScreen.Live)
            _ui.OpenUi(ent.Owner, ADTArenaTvUiKey.Key, args.User);
    }

    private void ToggleTv(Entity<ADTArenaTvComponent> ent)
    {
        var now = _timing.CurTime;

        if (now < ent.Comp.NextPower || !_power.IsPowered(ent.Owner))
            return;

        ent.Comp.NextPower = now + ent.Comp.PowerDelay;
        ent.Comp.Enabled = !ent.Comp.Enabled;
        Dirty(ent);

        _audio.PlayPvs(ent.Comp.ToggleSound, ent);

        if (ent.Comp.Console is not { } console)
        {
            UpdateTv(ent);
            return;
        }

        if (!ent.Comp.Enabled)
            EndSession(console);

        UpdateTv(ent);
    }

    private void OnTvVerbs(Entity<ADTArenaTvComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract)
            return;

        var user = args.User;

        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString(ent.Comp.Enabled ? "adt-arena-verb-tv-off" : "adt-arena-verb-tv-on"),
            Act = () => ToggleTv(ent),
            Priority = 2,
        });

        if (ent.Comp.Console == null)
            return;

        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("adt-arena-verb-unplug"),
            Act = () => Disconnect(ent, user),
        });
    }

    private void OnTvPowerChanged(Entity<ADTArenaTvComponent> ent, ref PowerChangedEvent args)
    {
        if (!args.Powered && ent.Comp.Console is { } console)
            EndSession(console);

        UpdateTv(ent);
    }

    private void OnTvMove(Entity<ADTArenaTvComponent> ent, ref MoveEvent args)
    {
        if (ent.Comp.Console is not { } console)
            return;

        if (!_transform.InRange(ent.Owner, console, ent.Comp.CableLength))
            Disconnect(ent, null);
    }

    private void OnTvCableRemoved(Entity<ADTArenaTvComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (args.Container.ID != ent.Comp.CableSlot || !TryComp<ADTArenaHdmiCableComponent>(args.Entity, out var cable))
            return;

        if (cable.Tv == ent.Owner)
        {
            cable.Console = null;
            cable.Tv = null;
            Dirty(args.Entity, cable);
        }

        if (ent.Comp.Console != null && !TerminatingOrDeleted(ent))
            Disconnect(ent, null);
    }

    private void OnTvShutdown(Entity<ADTArenaTvComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Comp.Console is not { } consoleUid || !TryComp<ADTArenaConsoleComponent>(consoleUid, out var console) || console.Tv != ent.Owner)
            return;

        EndSession(consoleUid);
        console.Tv = null;
        SyncConsole((consoleUid, console));
    }

    public void UpdateTv(EntityUid uid)
    {
        if (!TryComp<ADTArenaTvComponent>(uid, out var tv))
            return;

        var screen = ADTArenaTvScreen.Off;
        EntityUid? camera = null;

        if (tv.Enabled && _power.IsPowered(uid))
        {
            screen = ADTArenaTvScreen.NoSignal;

            if (tv.Console is { } console && TryComp<ADTOperatingSystemComponent>(console, out var os) && os.Running)
            {
                screen = ADTArenaTvScreen.Menu;

                if (TryComp<ADTArenaSessionComponent>(console, out var session))
                {
                    screen = ADTArenaTvScreen.Live;

                    if (session.Camera is { } cam && !TerminatingOrDeleted(cam))
                        camera = cam;

                    if (_prototypes.TryIndex(session.Game, out var game))
                        tv.CameraView = game.ViewSize;
                }
            }
        }

        tv.Screen = screen;
        tv.Camera = camera;
        Dirty(uid, tv);

        _appearance.SetData(uid, ADTArenaTvVisuals.Screen, screen);
        _light.SetEnabled(uid, screen != ADTArenaTvScreen.Off);

        if (tv.Console is { } owner && TryComp<ADTArenaConsoleComponent>(owner, out var ownerComp))
            SyncConsole((owner, ownerComp));

        if (screen != ADTArenaTvScreen.Live)
            _ui.CloseUi(uid, ADTArenaTvUiKey.Key);
    }
}
