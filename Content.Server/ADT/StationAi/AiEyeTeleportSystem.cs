using Content.Server.Chat.Managers;
using Content.Server.ADT.Medical.CrewMonitoring;
using Content.Shared.ADT.StationAi;
using Content.Shared.Chat;
using Content.Shared.ADT.Medical.CrewMonitoring;
using Content.Shared.ADT.Medical.SuitSensors;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Content.Shared.Silicons.StationAi;
using Content.Shared.Radio;
using Content.Shared.StationAi;
using Robust.Shared.GameObjects;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Server.ADT.StationAi;

public sealed partial class AiEyeTeleportSystem : EntitySystem
{
    [Dependency] private SharedStationAiSystem _stationAi = default!;
    [Dependency] private ADTSharedSuitSensorSystem _suitSensors = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _xforms = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private ISharedPlayerManager _player = default!;
    [Dependency] private IChatManager _chat = default!;
    [Dependency] private IGameTiming _timing = default!;

    public override void Initialize()
    {
        base.Initialize();
        _net.RegisterNetMessage<MsgAiEyeTeleport>(OnAiEyeTeleport);

        Subs.BuiEvents<ADTCrewMonitoringConsoleComponent>(ADTCrewMonitoringUIKey.Key, subs =>
        {
            subs.Event<ADTCrewMonitoringAiEyeTeleportMessage>(OnCrewMonitorAiEyeTeleport);
        });
    }

    private void OnCrewMonitorAiEyeTeleport(Entity<ADTCrewMonitoringConsoleComponent> ent, ref ADTCrewMonitoringAiEyeTeleportMessage msg)
    {
        if (TryComp<ActorComponent>(msg.Actor, out _))
            TryTeleportAndNotify(msg.Actor, msg.Target);
    }

    private void OnAiEyeTeleport(MsgAiEyeTeleport msg)
    {
        var session = _player.GetSessionByChannel(msg.MsgChannel);
        if (session.AttachedEntity is not { } playerEntity)
            return;

        TryTeleportAndNotify(playerEntity, msg.Target);
    }

    private void TryTeleportAndNotify(EntityUid aiUid, NetEntity target)
    {
        var targetEntity = GetEntity(target);
        if (!targetEntity.IsValid())
            return;

        if (TryTeleportEye(aiUid, targetEntity, out var failReason))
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

    private bool TryTeleportEye(EntityUid aiUid, EntityUid target, out string? failReason)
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

        if (!IsValidTarget(aiUid, target, out failReason))
            return false;

        TeleportEye(aiUid, core, target);
        var ev = new GetAiEyeTeleportCooldownEvent();
        RaiseLocalEvent(aiUid, ref ev);
        cooldown.NextTeleportAt = _timing.CurTime + TimeSpan.FromSeconds(cooldown.Cooldown * Math.Max(0f, ev.Multiplier));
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

    public MsgChatMessage? TryAddRadioEyeLink(EntityUid receiver, MsgChatMessage chatMsg, in RadioReceiveEvent radio)
    {
        if (radio.Speaker is not { } speaker || string.IsNullOrEmpty(speaker.Name) || !HasComp<StationAiHeldComponent>(receiver))
            return null;

        var wrapped = chatMsg.Message.WrappedMessage;
        var start = wrapped.IndexOf(speaker.Formatted, StringComparison.Ordinal);
        if (start < 0)
            return null;

        var escapedName = FormattedMessage.EscapeText(speaker.Name);
        var offset = speaker.Formatted.LastIndexOf(escapedName, StringComparison.Ordinal);
        if (offset < 0)
            return null;

        var index = start + offset;
        var link = $"[aieyelink=\"{FormattedMessage.EscapeStringParameter(speaker.Name)}\" entity=\"{GetNetEntity(radio.MessageSource)}\" title=\"{FormattedMessage.EscapeStringParameter(Loc.GetString("ai-eye-teleport-hover"))}\"/]";
        var message = new ChatMessage(chatMsg.Message)
        {
            WrappedMessage = string.Concat(wrapped.AsSpan(0, index), link, wrapped.AsSpan(index + escapedName.Length)),
        };
        return new MsgChatMessage { Message = message };
    }

    private bool IsValidTarget(EntityUid ai, EntityUid target, out string? failReason)
    {
        failReason = null;

        if (HasComp<StationAiVisionComponent>(target) &&
            (HasComp<MobStateComponent>(target) || Transform(target).MapID == Transform(ai).MapID))
            return true;

        if (!_suitSensors.HasCoordinatesSensor(target))
        {
            failReason = Loc.GetString("ai-eye-teleport-no-sensors");
            return false;
        }

        if (!_stationAi.IsOnCamera(ai, target))
        {
            failReason = Loc.GetString("ai-eye-teleport-not-on-camera");
            return false;
        }

        return true;
    }
}
