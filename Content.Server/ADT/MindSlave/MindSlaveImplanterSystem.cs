using Content.Server.Administration.Logs;
using Content.Server.Chat.Managers;
using Content.Server.Mind;
using Content.Server.Popups;
using Content.Server.Roles;
using Content.Shared.ADT.Heretic.Systems;
using Content.Shared.ADT.MindSlave;
using Content.Shared.ADT.MindSlave.Components;
using Content.Shared.Chat;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.Forensics.Systems;
using Content.Shared.IdentityManagement;
using Content.Shared.Implants;
using Content.Shared.Implants.Components;
using Content.Shared.Interaction;
using Content.Shared.Mind;
using Content.Shared.Mindshield;
using Content.Shared.Mindshield.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Player;

namespace Content.Server.ADT.MindSlave;

/// <summary>
/// Handles the MindSlave implanter item — interaction, do-after, implanting, and visual state.
/// </summary>
public sealed class MindSlaveImplanterSystem : EntitySystem
{
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IChatManager _chat = default!;
    [Dependency] private MindSystem _mindSystem = default!;
    [Dependency] private MindShieldSystem _mindShield = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private RoleSystem _roleSystem = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private ISharedPlayerManager _player = default!;
    [Dependency] private SharedSubdermalImplantSystem _subdermalImplant = default!;
    [Dependency] private SharedHereticSystem _hereticSystem = default!;
    [Dependency] private ForensicsSystem _forensics = default!;

    /// <summary>
    /// Subscribes to <see cref="AfterInteractEvent"/> and <see cref="MindSlaveImplantDoAfterEvent"/>.
    /// </summary>
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MindSlaveImplanterComponent, AfterInteractEvent>(OnAfterInteract);
        SubscribeLocalEvent<MindSlaveImplanterComponent, MindSlaveImplantDoAfterEvent>(OnDoAfter);
    }

    private void OnAfterInteract(EntityUid uid, MindSlaveImplanterComponent component, AfterInteractEvent args)
    {
        if (args.Target == null || !args.CanReach || args.Handled)
            return;

        var target = args.Target.Value;
        var user = args.User;

        if (target == user)
        {
            _popup.PopupEntity(Loc.GetString("mindslave-self-use-fail"), target, user, PopupType.LargeCaution);
            args.Handled = true;
            return;
        }

        if (HasComp<MindSlaveComponent>(target))
        {
            _popup.PopupEntity(Loc.GetString("mindslave-already-enslaved"), target, user, PopupType.MediumCaution);
            args.Handled = true;
            return;
        }

        if (IsMindShielded(target))
        {
            _popup.PopupEntity(Loc.GetString("mindslave-mindshield-block"), target, user, PopupType.MediumCaution);
            args.Handled = true;
            return;
        }
        // ADT-Tweak-start
        if (_hereticSystem.TryGetHereticComponent(target, out _, out _))
        {
            _popup.PopupEntity(Loc.GetString("mindslave-heretic-block"), target, user, PopupType.MediumCaution);
            args.Handled = true;
            return;
        }
        // ADT-Tweak-end

        if (_mobState.IsDead(target))
        {
            args.Handled = true;
            return;
        }

        var doAfterArgs = new DoAfterArgs(EntityManager, user, 5f, new MindSlaveImplantDoAfterEvent(), uid, target: target, used: uid)
        {
            BreakOnDamage = true,
            BreakOnMove = true,
            NeedHand = true,
        };

        if (!_doAfter.TryStartDoAfter(doAfterArgs))
            return;

        _popup.PopupClient(Loc.GetString("injector-component-needle-injecting-user"), target, user);
        var userName = Identity.Entity(user, EntityManager);
        _popup.PopupEntity(Loc.GetString("implanter-component-implanting-target", ("user", userName)), user, target, PopupType.LargeCaution);

        args.Handled = true;
    }

    private void OnDoAfter(EntityUid uid, MindSlaveImplanterComponent component, MindSlaveImplantDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Target == null || args.Used == null)
            return;

        var target = args.Target.Value;
        var user = args.User;

        if (HasComp<MindSlaveComponent>(target) || IsMindShielded(target) || _mobState.IsDead(target))
            return;

       // ADT-Tweak-start
        if (_hereticSystem.TryGetHereticComponent(target, out _, out _))
            return;
       // ADT-Tweak-end
        
        var implant = Spawn("MindSlaveImplant", Transform(target).Coordinates);

        if (!TryComp<SubdermalImplantComponent>(implant, out var implantComp))
        {
            Log.Warning(Loc.GetString("mindslave-implant-spawn-fail"));
            Del(implant);
            return;
        }

        _subdermalImplant.ForceImplant(target, (implant, implantComp));
        _forensics.TransferDna(uid, target);

        var masterName = Identity.Name(user, EntityManager);

        var mindSlave = AddComp<MindSlaveComponent>(target);
        mindSlave.Master = user;
        mindSlave.MasterName = masterName;
        Dirty(target, mindSlave);

        EnsureComp<MindSlaveMasterComponent>(user);

        if (TryComp<ImplantedComponent>(target, out var implantedComp))
        {
            foreach (var implantEntity in implantedComp.ImplantContainer.ContainedEntities)
            {
                if (HasComp<MindShieldImplantComponent>(implantEntity))
                {
                    _container.Remove(implantEntity, implantedComp.ImplantContainer);
                    QueueDel(implantEntity);
                    break;
                }
            }
        }
        RemComp<MindShieldComponent>(target);
        _mindShield.RefreshMindshieldStatus(target);

        var filter = Filter.Pvs(target, entityManager: EntityManager);
        _audio.PlayGlobal("/Audio/ADT/MindSlave/alarm4.ogg", filter, true);

        _popup.PopupEntity(Loc.GetString("mindslave-implant-success", ("master", masterName)), target, target, PopupType.Large);

        _appearance.SetData(uid, ImplanterVisuals.Full, false);
        _appearance.SetData(uid, ImplanterImplantOnlyVisuals.ImplantOnly, true);
        RemComp<MindSlaveImplanterComponent>(uid);

        if (_mindSystem.TryGetMind(target, out var mindId, out var mind))
        {
            _roleSystem.MindAddRole(mindId, "MindSlaveRole", mind);

            if (mind.UserId != null && _player.TryGetSessionById(mind.UserId.Value, out var session))
            {
                var message = Loc.GetString("mindslave-implant-success-chat", ("master", masterName));
                var wrappedMessage = Loc.GetString("chat-manager-server-wrap-message", ("message", message));
                _chat.ChatMessageToOne(ChatChannel.Server, message, wrappedMessage, default, false, session.Channel);
            }

            mind.AddMemory(new Memory("MindSlave", Loc.GetString("mindslave-memory", ("master", masterName))));
        }

        _adminLog.Add(LogType.Mind, LogImpact.Extreme,
            $"{ToPrettyString(target)} was mindslaved by {ToPrettyString(user)}");
        _chat.SendAdminAlert(Loc.GetString("mindslave-implant-success-log", ("target", ToPrettyString(target)), ("user", ToPrettyString(user))));

        args.Handled = true;
    }

    private bool IsMindShielded(EntityUid target)
    {
        _mindShield.GetMindshieldStatus(target, out var isMindshielded, out _);
        return isMindshielded;
    }
}
