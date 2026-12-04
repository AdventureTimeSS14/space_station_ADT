using System.Diagnostics.CodeAnalysis;
using Content.Server.ADT.Silicons.Borgs.Components;
using Content.Server.Administration.Logs;
using Content.Server.Silicons.Laws;
using Content.Shared.ADT.Silicons.Borgs;
using Content.Shared.ADT.Silicons.Borgs.Components;
using Content.Shared.CCVar;
using Content.Shared.Database;
using Content.Shared.Power.EntitySystems;
using Content.Shared.PowerCell;
using Content.Shared.Radio.Components;
using Robust.Shared.Configuration;
using Content.Shared.Actions;
using Content.Shared.Mind;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Silicons.Borgs;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.Silicons.Laws.Components;
using Content.Shared.Silicons.StationAi;
using Content.Shared.StationAi;
using Content.Shared.Verbs;
using Content.Shared.Destructible;
using Robust.Server.GameObjects;
using Robust.Shared.Player;
using Content.Shared.Damage.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;
using Content.Shared.Mobs.Systems;
using Content.Shared.NameIdentifier;
using Content.Shared.Popups;
using Robust.Shared.Containers;
using Content.Shared.Emag.Systems;
using Content.Shared.Ghost.Components;
using Content.Shared.NPC.Components;
using Content.Shared.NPC.Prototypes;
using Content.Shared.NPC.Systems;
using Robust.Server.Player;
using Robust.Shared.Enums;

namespace Content.Server.ADT.Silicons.Borgs;

public sealed class AiRemoteControlSystem : SharedAiRemoteControlSystem
{
    private static readonly ProtoId<NpcFactionPrototype> StationBorgFaction = "NanoTrasen";

    private static readonly TimeSpan DeviceListInterval = TimeSpan.FromSeconds(1);

    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SiliconLawSystem _lawSystem = default!;
    [Dependency] private SharedBorgSystem _borg = default!;
    [Dependency] private SharedStationAiSystem _stationAiSystem = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private UserInterfaceSystem _userInterface = default!;
    [Dependency] private SharedTransformSystem _xformSystem = default!;
    [Dependency] private MetaDataSystem _metaData = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private SharedContainerSystem _containers = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private PowerCellSystem _powerCell = default!;
    [Dependency] private SharedBatterySystem _battery = default!;
    [Dependency] private EmagSystem _emag = default!;
    [Dependency] private NpcFactionSystem _npcFaction = default!;
    [Dependency] private IPlayerManager _players = default!;

    private TimeSpan _deviceListClock;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<AiRemoteControllerComponent, ReturnMindIntoAiEvent>(OnReturnMindIntoAi);
        SubscribeLocalEvent<AiRemoteControllerComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<AiRemoteControllerComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<AiRemoteControllerComponent, GetVerbsEvent<AlternativeVerb>>(OnGetVerbs);
        SubscribeLocalEvent<AiRemoteControllerComponent, DestructionEventArgs>(OnBorgDestroyed);
        SubscribeLocalEvent<AiRemoteControllerComponent, MobStateChangedEvent>(OnBorgMobStateChanged);
        SubscribeLocalEvent<AiRemoteControllerComponent, ContainerIsRemovingAttemptEvent>(OnBrainRemoving);
        SubscribeLocalEvent<AiRemoteBrainReserveComponent, PlayerAttachedEvent>(OnReservedOwnerAttached);
        SubscribeLocalEvent<StationAiBrainComponent, MobStateChangedEvent>(OnAiMobStateChanged);
        SubscribeLocalEvent<StationAiHeldComponent, RemoteDeviceActionMessage>(OnUiRemoteAction);
        SubscribeLocalEvent<StationAiHeldComponent, ToggleRemoteDevicesScreenEvent>(OnToggleRemoteDevicesScreen);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        _deviceListClock += TimeSpan.FromSeconds(frameTime);
        if (_deviceListClock < DeviceListInterval)
            return;

        _deviceListClock = TimeSpan.Zero;

        var holders = EntityQueryEnumerator<StationAiHeldComponent>();

        while (holders.MoveNext(out var ai, out _))
        {
            if (_userInterface.IsUiOpen(ai, RemoteDevicesUiKey.Key))
                PushDeviceList(ai);
        }
    }

    private void OnMapInit(Entity<AiRemoteControllerComponent> entity, ref MapInitEvent args)
    {
        EnsureComp<StationAiVisionComponent>(entity.Owner);
        EntityUid? actionEnt = null;

        _actions.AddAction(entity.Owner, ref actionEnt, entity.Comp.BackToAiAction);

        if (actionEnt != null)
            entity.Comp.BackToAiActionEntity = actionEnt.Value;
    }

    private void OnShutdown(Entity<AiRemoteControllerComponent> entity, ref ComponentShutdown args)
    {
        _actions.RemoveAction(entity.Owner, entity.Comp.BackToAiActionEntity);

        if (TryComp(entity, out IntrinsicRadioTransmitterComponent? transmitter) && entity.Comp.PreviouslyTransmitterChannels != null)
            transmitter.Channels = [.. entity.Comp.PreviouslyTransmitterChannels, ];

        if (TryComp(entity, out ActiveRadioComponent? activeRadio) && entity.Comp.PreviouslyActiveRadioChannels != null)
            activeRadio.Channels = [.. entity.Comp.PreviouslyActiveRadioChannels, ];

        var returnEvent = new ReturnMindIntoAiEvent { Key = RemoteDevicesUiKey.Key };
        RaiseLocalEvent(entity.Owner, returnEvent, true);
    }

    private void OnGetVerbs(Entity<AiRemoteControllerComponent> entity, ref GetVerbsEvent<AlternativeVerb> args)
    {
        var user = args.User;

        if (!HasComp<StationAiHeldComponent>(user))
            return;

        if (entity.Comp.AiHolder != null)
            return;

        var verb = new AlternativeVerb
        {
            Text = Loc.GetString("ai-remote-control"),
            Act = () =>
            {
                TryTakeControl(user, entity);
            }
        };
        args.Verbs.Add(verb);
    }

    private void OnReturnMindIntoAi(Entity<AiRemoteControllerComponent> entity, ref ReturnMindIntoAiEvent args)
    {
        if (entity.Comp.AiHolder.HasValue && !entity.Comp.Transient)
            RewriteLaws(entity.Owner, entity.Comp.AiHolder.Value);

        ReturnMindIntoAi(entity.Owner);
    }

    public bool TryTakeControl(EntityUid ai, EntityUid device)
    {
        if (!CanTakeControl(ai, device))
            return false;

        DoTakeControl(ai, device);
        return true;
    }

    public bool CanTakeControl(EntityUid ai, EntityUid device, bool quiet = false)
    {
        if (!HasComp<StationAiHeldComponent>(ai))
            return false;

        if (!IsStationBorg(device) && !HasComp<AiRemoteControllerComponent>(device))
            return false;

        var status = GetDeviceStatus(device, CompOrNull<AiRemoteControllerComponent>(device));

        if (status != RemoteDeviceStatus.Ready)
        {
            if (!quiet)
                _popup.PopupEntity(GetStatusPopup(status), ai, ai, PopupType.MediumCaution);
            return false;
        }

        return TryGetAiMind(ai, out _, out _);
    }

    public RemoteDeviceStatus GetDeviceStatus(EntityUid device, AiRemoteControllerComponent? controller)
    {
        Resolve(device, ref controller, false);

        if (controller?.AiHolder != null)
            return RemoteDeviceStatus.Occupied;

        if (TryComp(device, out ADTBorgAiLinkComponent? link) && !link.AiLinkEnabled)
            return RemoteDeviceStatus.LinkSevered;

        if (_mobState.IsIncapacitated(device))
            return RemoteDeviceStatus.Incapacitated;

        if (IsHacked(device))
            return RemoteDeviceStatus.Hacked;

        if (!TryComp(device, out BorgChassisComponent? chassis))
            return controller != null ? RemoteDeviceStatus.Ready : RemoteDeviceStatus.NotControllable;

        if (chassis.BrainEntity is not { } brain || TerminatingOrDeleted(brain))
            return RemoteDeviceStatus.NoBrain;

        return HasPresentOwner(device) ? RemoteDeviceStatus.BrainOccupied : RemoteDeviceStatus.Ready;
    }

    private string GetStatusPopup(RemoteDeviceStatus status) => status switch
    {
        RemoteDeviceStatus.Occupied => Loc.GetString("ai-remote-control-occupied"),
        RemoteDeviceStatus.LinkSevered => Loc.GetString("ai-remote-control-link-severed"),
        RemoteDeviceStatus.BrainOccupied => Loc.GetString("ai-remote-control-brain-occupied"),
        RemoteDeviceStatus.Hacked => Loc.GetString("ai-remote-control-no-connection"),
        RemoteDeviceStatus.NoBrain => Loc.GetString("ai-remote-control-no-brain"),
        _ => Loc.GetString("ai-remote-control-incapacitated"),
    };

    private bool IsStationBorg(EntityUid device)
    {
        return HasComp<BorgChassisComponent>(device)
            && _npcFaction.IsMember(device, StationBorgFaction.Id);
    }

    private bool IsHacked(EntityUid device)
    {
        if (_emag.CheckFlag(device, EmagType.Interaction))
            return true;

        if (!_borg.TryGetBorgBrain(device, out var brain))
            return false;

        return _emag.CheckFlag(brain, EmagType.Interaction)
            || (TryComp<SiliconLawProviderComponent>(brain, out var provider) && provider.Subverted);
    }

    private bool HasPresentOwner(EntityUid device)
    {
        if (!_mind.TryGetMind(device, out _, out var owner))
            return false;

        if (owner.VisitingEntity is { } visiting)
            return !TryComp<GhostComponent>(visiting, out var ghost) || ghost.CanReturnToBody;

        return IsOnline(owner);
    }

    private bool TryGetAbsentOwner(EntityUid device, [NotNullWhen(true)] out MindComponent? owner)
    {
        return _mind.TryGetMind(device, out _, out owner)
            && owner.VisitingEntity == null
            && !IsOnline(owner);
    }

    private bool IsOnline(MindComponent mind)
    {
        return mind.UserId is { } user
            && _players.TryGetSessionById(user, out var session)
            && session.Status is not (SessionStatus.Disconnected or SessionStatus.Zombie);
    }

    private bool TryGetAiMind(EntityUid ai, [NotNullWhen(true)] out EntityUid? brain, [NotNullWhen(true)] out EntityUid? mind)
    {
        (brain, mind) = (null, null);

        if (_stationAiSystem.TryGetCore(ai, out var core)
            && _stationAiSystem.TryGetHeld(core, out var held)
            && held is { } holder
            && _mind.TryGetMind(holder, out var mindId, out _))
        {
            brain = holder;
            mind = mindId;
            return true;
        }

        return false;
    }

    private void DoTakeControl(EntityUid ai, EntityUid device)
    {
        if (!TryGetAiMind(ai, out var brain, out var mind))
            return;

        if (!TryComp<AiRemoteControllerComponent>(device, out var controller))
        {
            controller = EnsureComp<AiRemoteControllerComponent>(device);
            controller.Transient = true;
        }

        ParkAbsentOwner(device);

        InheritRadioChannels(device, brain.Value, controller);

        if (controller.BackToAiActionEntity == null)
        {
            EntityUid? action = null;
            _actions.AddAction(device, ref action, controller.BackToAiAction);
            controller.BackToAiActionEntity = action;
        }

        _mind.ControlMob(brain.Value, device);
        controller.AiHolder = brain;
        controller.LinkedMind = mind;

        Comp<StationAiHeldComponent>(ai).CurrentConnectedEntity = device;

        if (_stationAiSystem.TryGetCore(ai, out var core))
            _stationAiSystem.SwitchRemoteEntityMode(core, false);

        if (!controller.Transient)
            RewriteLaws(brain.Value, device);
    }

    private void ParkAbsentOwner(EntityUid device)
    {
        if (!_borg.TryGetBorgBrain(device, out var brain)
            || !_mind.TryGetMind(device, out var mindId, out var owner)
            || owner.VisitingEntity != null
            || IsOnline(owner))
            return;

        EnsureComp<AiRemoteBrainReserveComponent>(brain).MindId = mindId;

        _mind.TransferTo(mindId, brain, mind: owner);

        _adminLog.Add(LogType.Action, LogImpact.Medium,
            $"{owner.UserId} left the game in {ToPrettyString(device)}: their mind waits on {ToPrettyString(brain)} while the station AI pilots the cyborg");
    }

    protected override void OnRemoteControlEnded(EntityUid device)
    {
        var controller = Comp<AiRemoteControllerComponent>(device);

        if (_borg.TryGetBorgBrain(device, out var brain)
            && TryComp<AiRemoteBrainReserveComponent>(brain, out _)
            && _borg.TryGetHostBorgChassis(brain, out var chassis)
            && chassis == device)
        {
            ReclaimUnit(device, brain);
        }

        if (controller.Transient)
            RemCompDeferred<AiRemoteControllerComponent>(device);
    }

    private void ReclaimUnit(EntityUid device, EntityUid brain)
    {
        var reserve = Comp<AiRemoteBrainReserveComponent>(brain);
        RemComp<AiRemoteBrainReserveComponent>(brain);

        if (TerminatingOrDeleted(device) || _mind.TryGetMind(device, out _, out _))
            return;

        if (!TryComp(reserve.MindId, out MindComponent? owner) || owner.OwnedEntity != brain)
            return;

        _mind.TransferTo(reserve.MindId, device, mind: owner);
    }

    private void OnReservedOwnerAttached(Entity<AiRemoteBrainReserveComponent> ent, ref PlayerAttachedEvent args)
    {
        var brain = ent.Owner;

        if (!_borg.TryGetHostBorgChassis(brain, out var chassis))
            return;

        if (CompOrNull<AiRemoteControllerComponent>(chassis)?.AiHolder is { } ai)
        {
            _popup.PopupEntity(Loc.GetString("ai-remote-control-owner-returned"), chassis, PopupType.MediumCaution);

            _adminLog.Add(LogType.Action, LogImpact.Medium,
                $"{args.Player.Name} returned to the game and takes {ToPrettyString(chassis)} back from {ToPrettyString(ai):player}");

            ReturnMindIntoAi(chassis);
            return;
        }

        ReclaimUnit(chassis, brain);
    }

    private void OnBrainRemoving(Entity<AiRemoteControllerComponent> ent, ref ContainerIsRemovingAttemptEvent args)
    {
        if (args.Cancelled
            || ent.Comp.AiHolder == null
            || !TryComp<BorgChassisComponent>(ent, out var chassis)
            || args.Container != chassis.BrainContainer)
            return;

        ReturnMindIntoAi(ent.Owner);
    }

    private void InheritRadioChannels(EntityUid device, EntityUid brain, AiRemoteControllerComponent controller)
    {
        if (TryComp(device, out IntrinsicRadioTransmitterComponent? transmitter))
            controller.PreviouslyTransmitterChannels = [.. transmitter.Channels];

        if (TryComp(device, out ActiveRadioComponent? activeRadio))
            controller.PreviouslyActiveRadioChannels = [.. activeRadio.Channels];

        if (TryComp(brain, out IntrinsicRadioTransmitterComponent? brainTransmitter) && transmitter != null)
            transmitter.Channels = [.. brainTransmitter.Channels];

        if (TryComp(brain, out ActiveRadioComponent? brainRadio) && activeRadio != null)
            activeRadio.Channels = [.. brainRadio.Channels];
    }

    private void OnBorgDestroyed(Entity<AiRemoteControllerComponent> entity, ref DestructionEventArgs args)
    {
        if (entity.Comp.AiHolder.HasValue)
        {
            var returnEvent = new ReturnMindIntoAiEvent { Key = RemoteDevicesUiKey.Key };
            RaiseLocalEvent(entity.Owner, returnEvent, true);
        }
    }

    private void OnBorgMobStateChanged(Entity<AiRemoteControllerComponent> entity, ref MobStateChangedEvent args)
    {
        if (entity.Comp.AiHolder.HasValue && _mobState.IsIncapacitated(entity.Owner, args.Component))
        {
            var returnEvent = new ReturnMindIntoAiEvent { Key = RemoteDevicesUiKey.Key };
            RaiseLocalEvent(entity.Owner, returnEvent, true);
        }
    }

    private void OnAiMobStateChanged(Entity<StationAiBrainComponent> ai, ref MobStateChangedEvent args)
    {
        if (!_mobState.IsIncapacitated(ai.Owner, args.Component))
            return;

        if (!TryComp<StationAiHeldComponent>(ai.Owner, out var heldComp) || heldComp.CurrentConnectedEntity == null)
            return;

        var borg = heldComp.CurrentConnectedEntity.Value;
        if (!TryComp<AiRemoteControllerComponent>(borg, out _))
            return;

        RaiseLocalEvent(borg, new ReturnMindIntoAiEvent { Key = RemoteDevicesUiKey.Key }, true);
    }

    private void OnToggleRemoteDevicesScreen(EntityUid uid, StationAiHeldComponent component, ToggleRemoteDevicesScreenEvent args)
    {
        if (args.Handled || !TryComp<ActorComponent>(uid, out var actor))
            return;
        args.Handled = true;

        _userInterface.TryToggleUi(uid, RemoteDevicesUiKey.Key, actor.PlayerSession);

        if (_userInterface.IsUiOpen(uid, RemoteDevicesUiKey.Key))
            PushDeviceList(uid);
    }

    private void OnUiRemoteAction(EntityUid uid, StationAiHeldComponent component, RemoteDeviceActionMessage msg)
    {
        var device = GetEntity(msg.Target);

        if (!IsStationBorg(device) && !HasComp<AiRemoteControllerComponent>(device))
            return;

        switch (msg.ActionType)
        {
            case RemoteDeviceActionType.MoveToDevice:
                TryMoveEyeToDevice(uid, device);
                break;
            case RemoteDeviceActionType.TakeControl:
                TryTakeControl(uid, device);
                break;
            case RemoteDeviceActionType.Rename:
                if (TryRenameDevice(uid, device, msg.Name))
                    PushDeviceList(uid);
                break;
        }
    }

    private bool TryMoveEyeToDevice(EntityUid ai, EntityUid device)
    {
        if (!_stationAiSystem.TryGetCore(ai, out var core) || core.Comp?.RemoteEntity == null)
            return false;

        _xformSystem.SetCoordinates(core.Comp.RemoteEntity.Value, Transform(device).Coordinates);
        return true;
    }

    private bool TryRenameDevice(EntityUid ai, EntityUid device, string? rawName)
    {
        if (rawName == null || !CanRenameDevice(device, rawName))
            return false;

        DoRenameDevice(ai, device, rawName.Trim());
        return true;
    }

    private bool CanRenameDevice(EntityUid device, string rawName)
    {
        var name = rawName.Trim();

        return CanBeRenamed(device)
            && name.Length != 0
            && name.Length <= _cfg.GetCVar(CCVars.MaxNameLength)
            && !Name(device).Equals(name, StringComparison.InvariantCulture);
    }

    private void DoRenameDevice(EntityUid ai, EntityUid device, string name)
    {
        _adminLog.Add(LogType.Action, LogImpact.High,
            $"{ToPrettyString(ai):player} set the name of remote device {ToPrettyString(device):target} to: {name}");

        RemComp<NameIdentifierComponent>(device);

        _metaData.SetEntityName(device, name);
    }

    private void PushDeviceList(EntityUid ai)
    {
        var devices = new List<RemoteDevicesData>();
        var listed = new HashSet<EntityUid>();

        var chassis = EntityQueryEnumerator<BorgChassisComponent>();

        while (chassis.MoveNext(out var uid, out _))
        {
            if (IsStationBorg(uid) && listed.Add(uid))
                AddDevice(devices, uid);
        }

        var controllers = EntityQueryEnumerator<AiRemoteControllerComponent>();

        while (controllers.MoveNext(out var uid, out _))
        {
            if (listed.Add(uid))
                AddDevice(devices, uid);
        }

        devices.Sort(static (a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));

        _userInterface.SetUiState(ai, RemoteDevicesUiKey.Key, new RemoteDevicesBuiState(devices));
    }

    private void AddDevice(List<RemoteDevicesData> devices, EntityUid device)
    {
        var hasBattery = TryGetChargeRatio(device, out var charge);
        string? awayOwner = TryGetAbsentOwner(device, out var owner) ? owner.CharacterName : null;

        devices.Add(new RemoteDevicesData(
            GetNetEntity(device),
            Name(device),
            GetDeviceSprite(device),
            GetDeviceStatus(device, CompOrNull<AiRemoteControllerComponent>(device)),
            hasBattery,
            charge,
            CanBeRenamed(device),
            awayOwner));
    }

    private bool HasRemoteBrain(EntityUid device)
    {
        return _borg.TryGetBorgBrain(device, out var brain) && HasComp<AiRemoteBrainComponent>(brain);
    }

    private bool CanBeRenamed(EntityUid device)
    {
        return HasRemoteBrain(device)
            || (TryComp<AiRemoteControllerComponent>(device, out var controller) && !controller.Transient);
    }

    private SpriteSpecifier? GetDeviceSprite(EntityUid device)
    {
        if (TryComp<BorgTransponderComponent>(device, out var transponder))
            return transponder.Sprite;

        return new SpriteSpecifier.EntityPrototype(Comp<MetaDataComponent>(device).EntityPrototype?.ID ?? "BorgChassisGeneric");
    }

    private bool TryGetChargeRatio(EntityUid device, out float ratio)
    {
        ratio = 0f;

        if (!_powerCell.TryGetBatteryFromSlot(device, out var battery) || battery is not { } cell)
            return false;

        if (cell.Comp.MaxCharge > 0f)
            ratio = Math.Clamp(_battery.GetCharge(cell.Owner) / cell.Comp.MaxCharge, 0f, 1f);

        return true;
    }

    public void RewriteLaws(EntityUid from, EntityUid to)
    {
        var fromSource = _borg.TryGetBorgBrain(from, out var fromBrain) ? fromBrain : from;
        var toSource = _borg.TryGetBorgBrain(to, out var toBrain) ? toBrain : to;

        if (!TryComp<SiliconLawProviderComponent>(fromSource, out var fromLawsComp))
            return;

        if (!HasComp<SiliconLawProviderComponent>(toSource))
            return;

        if (fromLawsComp.Lawset == null)
            return;

        var fromLaws = _lawSystem.GetLaws(fromSource);

        _lawSystem.SetLawsSilent(fromLaws.Laws, toSource);
    }
}
