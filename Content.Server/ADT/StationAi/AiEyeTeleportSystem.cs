using Content.Server.Chat.Managers;
using Content.Server.ADT.Medical.CrewMonitoring;
using Content.Shared.ADT.StationAi;
using Content.Shared.Chat;
using Content.Shared.ADT.Medical.CrewMonitoring;
using Content.Shared.ADT.Medical.SuitSensors;
using Content.Shared.ADT.Medical.SuitSensors;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Content.Shared.Silicons.StationAi;
using Content.Shared.Speech;
using Content.Shared.StationAi;
using Robust.Shared.GameObjects;
using Robust.Shared.Map.Components;
using Robust.Shared.Network;
using Robust.Shared.Physics;
using Robust.Shared.Player;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Server.ADT.StationAi;

public sealed class AiEyeTeleportSystem : EntitySystem
{
    [Dependency] private SharedStationAiSystem _stationAi = default!;
    [Dependency] private StationAiVisionSystem _vision = default!;
    [Dependency] private ADTSharedSuitSensorSystem _suitSensors = default!;
    [Dependency] private SharedMapSystem _maps = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _xforms = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private ISharedPlayerManager _player = default!;
    [Dependency] private IChatManager _chat = default!;
    [Dependency] private IGameTiming _timing = default!;

    private EntityQuery<BroadphaseComponent> _broadphaseQuery = default!;
    private EntityQuery<MapGridComponent> _gridQuery = default!;

    public override void Initialize()
    {
        base.Initialize();
        _broadphaseQuery = GetEntityQuery<BroadphaseComponent>();
        _gridQuery = GetEntityQuery<MapGridComponent>();
        _net.RegisterNetMessage<MsgAiEyeTeleport>(OnAiEyeTeleport);

        Subs.BuiEvents<ADTCrewMonitoringConsoleComponent>(ADTCrewMonitoringUIKey.Key, subs =>
        {
            subs.Event<ADTCrewMonitoringAiEyeTeleportMessage>(OnCrewMonitorAiEyeTeleport);
        });
    }

    private void OnCrewMonitorAiEyeTeleport(Entity<ADTCrewMonitoringConsoleComponent> ent, ref ADTCrewMonitoringAiEyeTeleportMessage msg)
    {
        if (TryComp<ActorComponent>(msg.Actor, out _))
            TryTeleportAndNotify(msg.Actor, msg.Target, requireCamera: true);
    }

    private void OnAiEyeTeleport(MsgAiEyeTeleport msg)
    {
        var session = _player.GetSessionByChannel(msg.MsgChannel);
        if (session.AttachedEntity is not { } playerEntity)
            return;

        TryTeleportAndNotify(playerEntity, msg.Target, requireCamera: true);
    }

    private void TryTeleportAndNotify(EntityUid aiUid, NetEntity target, bool requireCamera)
    {
        var targetEntity = GetEntity(target);
        if (!targetEntity.IsValid())
            return;

        if (TryTeleportEye(aiUid, targetEntity, requireCamera, out var failReason))
            return;

        if (failReason == null)
            return;

        SendChatToAi(aiUid, failReason);
    }

    private void SendChatToAi(EntityUid aiUid, string message)
    {
        if (!TryComp<ActorComponent>(aiUid, out var actor))
            return;

        var wrappedMessage = $"[font size=20][color=red]{FormattedMessage.EscapeText(message)}[/color][/font]";
        _chat.ChatMessageToOne(ChatChannel.Server, message, wrappedMessage, aiUid, false, actor.PlayerSession.Channel);
    }

    private bool TryTeleportEye(EntityUid aiUid, EntityUid target, bool requireCamera, out string? failReason)
    {
        failReason = null;

        if (!TryGetEye(aiUid, out var core))
            return false;

        var cooldown = EnsureComp<AiEyeTeleportComponent>(core.Owner);
        if (_timing.CurTime < cooldown.NextTeleportAt)
        {
            failReason = Loc.GetString("ai-eye-teleport-cooldown");
            return false;
        }

        if (requireCamera)
        {
            if (!IsValidTarget(core.Owner, target, out failReason))
                return false;
        }
        else if (!HasCoordinatesSensors(target))
        {
            failReason = Loc.GetString("ai-eye-teleport-no-sensors");
            return false;
        }

        TeleportEye(aiUid, core, target);
        cooldown.NextTeleportAt = _timing.CurTime + TimeSpan.FromSeconds(cooldown.Cooldown);
        return true;
    }

    private bool TryGetEye(EntityUid aiUid, out Entity<StationAiCoreComponent?> core)
    {
        core = default;
        return HasComp<StationAiHeldComponent>(aiUid) &&
               _stationAi.TryGetCore(aiUid, out core) &&
               core.Comp?.RemoteEntity != null;
    }

    private void TeleportEye(EntityUid aiUid, Entity<StationAiCoreComponent?> core, EntityUid target)
    {
        var eye = core.Comp!.RemoteEntity!.Value;
        _xforms.SetMapCoordinates(eye, _xforms.GetMapCoordinates(target));
        _popup.PopupEntity(Loc.GetString("ai-eye-teleport-success", ("name", Name(target))), eye, aiUid);
    }

    public MsgChatMessage? TryAddRadioEyeLink(EntityUid receiver, MsgChatMessage chatMsg, EntityUid messageSource)
    {
        if (!HasComp<StationAiHeldComponent>(receiver))
            return null;

        var nameEv = new TransformSpeakerNameEvent(messageSource, Name(messageSource));
        RaiseLocalEvent(messageSource, nameEv);

        var voiceName = nameEv.VoiceName;
        if (string.IsNullOrEmpty(voiceName))
            return null;

        var link = $"[aieyelink=\"{FormattedMessage.EscapeStringParameter(voiceName)}\" entity=\"{GetNetEntity(messageSource)}\" title=\"{FormattedMessage.EscapeStringParameter(Loc.GetString("ai-eye-teleport-hover"))}\"/]";
        var escapedName = FormattedMessage.EscapeText(voiceName);
        var wrappedMessage = chatMsg.Message.WrappedMessage;

        foreach (var suffix in new[] { "[/Name][/bold]", "[/bold]", "[/Name]" })
        {
            var nameWithSuffix = $"{escapedName}{suffix}";
            if (!wrappedMessage.Contains(nameWithSuffix))
                continue;

            wrappedMessage = wrappedMessage.Replace(nameWithSuffix, $"{link}{suffix}");
            break;
        }

        var message = new ChatMessage(chatMsg.Message.Channel, chatMsg.Message.Message, chatMsg.Message.WrappedMessage, chatMsg.Message.SenderEntity, chatMsg.Message.SenderKey, chatMsg.Message.HideChat, chatMsg.Message.MessageColorOverride, chatMsg.Message.AudioPath, chatMsg.Message.AudioVolume)
        {
            WrappedMessage = wrappedMessage,
        };

        return new MsgChatMessage { Message = message };
    }

    private bool IsValidTarget(EntityUid core, EntityUid target, out string? failReason)
    {
        failReason = null;

        if (HasComp<StationAiVisionComponent>(target) &&
            (HasComp<MobStateComponent>(target) || Transform(target).MapID == Transform(core).MapID))
            return true;

        if (!HasCoordinatesSensors(target))
        {
            failReason = Loc.GetString("ai-eye-teleport-no-sensors");
            return false;
        }

        if (!IsOnCamera(target))
        {
            failReason = Loc.GetString("ai-eye-teleport-not-on-camera");
            return false;
        }

        return true;
    }

    private bool HasCoordinatesSensors(EntityUid target)
    {
        var targetNetEnt = GetNetEntity(target);
        var query = EntityQueryEnumerator<ADTSuitSensorComponent, TransformComponent>();

        while (query.MoveNext(out var sensorUid, out var sensor, out var sensorXform))
        {
            var status = _suitSensors.GetSensorState((sensorUid, sensor, sensorXform));
            if (status == null ||
                status.Mode != ADTSuitSensorMode.SensorCords ||
                status.Coordinates == null)
            {
                continue;
            }

            if (status.OwnerUid == targetNetEnt)
                return true;
        }

        return false;
    }

    private bool IsOnCamera(EntityUid target)
    {
        var xform = Transform(target);
        if (xform.GridUid == null)
            return false;

        if (!_gridQuery.TryComp(xform.GridUid.Value, out var grid) ||
            !_broadphaseQuery.TryComp(xform.GridUid.Value, out var broadphase))
        {
            return false;
        }

        var tile = _maps.LocalToTile(xform.GridUid.Value, grid, xform.Coordinates);

        lock (_vision)
        {
            return _vision.IsAccessible((xform.GridUid.Value, broadphase, grid), tile);
        }
    }
}
