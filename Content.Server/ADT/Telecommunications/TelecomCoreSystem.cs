using Content.Server.Power.Components;
using Content.Shared.ADT.CCVar;
using Content.Shared.ADT.Telecommunications;
using Content.Shared.Examine;
using Content.Shared.Emag.Systems;
using Content.Shared.Radio.Components;
using Robust.Shared.Configuration;
using Robust.Shared.Map;

namespace Content.Server.ADT.Telecommunications;

/// <summary>Core coverage uses existing MapId values only; no vertical-level machinery.</summary>
public sealed partial class TelecomCoreSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _config = default!;

    public bool InfrastructureRequired => _config.GetCVar(TelecomCCVars.InfrastructureRequired);

    public override void Initialize()
    {
        base.Initialize();
        InitializeUi();
        SubscribeLocalEvent<TelecomCoreComponent, GotEmaggedEvent>(OnCoreEmagged);
        SubscribeLocalEvent<TelecomCoreComponent, ExaminedEvent>(OnCoreExamined);
        SubscribeLocalEvent<TelecomRelayComponent, ExaminedEvent>(OnRelayExamined);
        SubscribeLocalEvent<TelecomCoreComponent, ComponentShutdown>(OnCoreShutdown);
    }

    private void OnCoreShutdown(Entity<TelecomCoreComponent> ent, ref ComponentShutdown args)
    {
        _feedback.Remove(ent);
        var relays = EntityQueryEnumerator<TelecomRelayComponent>();
        while (relays.MoveNext(out var relay))
        {
            if (relay.LinkedCore == ent.Owner)
            {
                relay.LinkedCore = null;
                relay.HiddenLink = false;
                relay.AutolinkId = null;
            }
        }
    }

    private void OnCoreExamined(Entity<TelecomCoreComponent> ent, ref ExaminedEvent args)
    {
        args.PushText(Loc.GetString("adt-telecom-network", ("network", ent.Comp.NetworkId)));
        args.PushText(Loc.GetString(IsOnline(ent, ent.Comp.Enabled) ? "adt-telecom-online" : "adt-telecom-offline"));
    }

    private void OnRelayExamined(Entity<TelecomRelayComponent> ent, ref ExaminedEvent args)
    {
        args.PushText(Loc.GetString("adt-telecom-network", ("network", ent.Comp.NetworkId)));
        args.PushText(Loc.GetString(IsOnline(ent, ent.Comp.Enabled) ? "adt-telecom-online" : "adt-telecom-offline"));
    }

    public bool IsOnline(EntityUid uid, bool enabled) => enabled && !TerminatingOrDeleted(uid) &&
        Transform(uid).Anchored && TryComp<ApcPowerReceiverComponent>(uid, out var power) && power.Powered;

    public HashSet<MapId> GetCoverage(EntityUid uid, TelecomCoreComponent core)
    {
        var maps = new HashSet<MapId>();
        if (!IsOnline(uid, core.Enabled) || Transform(uid).MapID == MapId.Nullspace)
            return maps;

        maps.Add(Transform(uid).MapID);
        var relays = EntityQueryEnumerator<TelecomRelayComponent, TransformComponent>();
        while (relays.MoveNext(out var relayUid, out var relay, out var transform))
        {
            if (relay.LinkedCore == uid && IsOnline(relayUid, relay.Enabled) && transform.MapID != MapId.Nullspace)
                maps.Add(transform.MapID);
        }
        return maps;
    }

    public HashSet<MapId> GetReachableMaps(MapId sourceMap, string channelId, string senderName) =>
        GetRoute(sourceMap, channelId, senderName, out _);

    public bool CanReachMaps(MapId from, MapId to)
    {
        if (from == MapId.Nullspace || to == MapId.Nullspace)
            return false;
        if (from == to)
            return true;

        var cores = EntityQueryEnumerator<TelecomCoreComponent>();
        while (cores.MoveNext(out var uid, out var core))
        {
            var maps = GetCoverage(uid, core);
            if (maps.Contains(from) && maps.Contains(to))
                return true;
        }
        return false;
    }

    /// <summary>Select one eligible core once per transmission: no duplicate fanout or mixed NTTC settings.</summary>
    public HashSet<MapId> GetRoute(MapId sourceMap, string channelId, string senderName, out TelecomSettings? settings,
        string? originalName = null)
    {
        settings = null;
        if (sourceMap == MapId.Nullspace)
            return new();
        if (!InfrastructureRequired)
            return HasActiveServer(sourceMap, channelId) ? new() { sourceMap } : new();

        var cores = EntityQueryEnumerator<TelecomCoreComponent, TransformComponent>();
        while (cores.MoveNext(out var uid, out var core, out var transform))
        {
            if (!IsOnline(uid, core.Enabled) || !HasActiveServer(transform.MapID, channelId))
                continue;
            var coverage = GetCoverage(uid, core);
            if (!coverage.Contains(sourceMap))
                continue;

            if (IsBlockedSender(core, senderName, originalName))
                return new();

            settings = EffectiveSettings(uid, core);
            return coverage;
        }
        return new();
    }

    private static bool IsBlockedSender(TelecomCoreComponent core, string senderName, string? originalName)
    {
        var voice = senderName.AsSpan().Trim();
        var name = originalName.AsSpan().Trim();
        foreach (var blockedSender in core.BlockedSenders)
        {
            var blocked = blockedSender.AsSpan().Trim();
            if (blocked.Equals(voice, StringComparison.OrdinalIgnoreCase) ||
                (!name.IsEmpty && blocked.Equals(name, StringComparison.OrdinalIgnoreCase)))
                return true;
        }

        return false;
    }

    public bool TryLinkRelay(EntityUid relayUid, EntityUid coreUid, string password)
    {
        if (!TryComp<TelecomRelayComponent>(relayUid, out var relay) ||
            !TryComp<TelecomCoreComponent>(coreUid, out var core) || TerminatingOrDeleted(coreUid) ||
            relay.LinkedCore != null || password.Length > 64 ||
            !string.Equals(password, core.LinkPassword, StringComparison.Ordinal))
            return false;
        relay.LinkedCore = coreUid;
        relay.AutolinkId = null;
        relay.HiddenLink = false;
        return true;
    }

    public void UnlinkRelay(EntityUid uid)
    {
        if (!TryComp<TelecomRelayComponent>(uid, out var relay))
            return;
        relay.LinkedCore = null;
        relay.AutolinkId = null;
        relay.HiddenLink = false;
    }

    private bool HasActiveServer(MapId mapId, string channelId)
    {
        var servers = EntityQueryEnumerator<TelecomServerComponent, EncryptionKeyHolderComponent,
            ApcPowerReceiverComponent, TransformComponent>();
        while (servers.MoveNext(out _, out var keys, out var power, out var transform))
        {
            if (transform.MapID == mapId && power.Powered && keys.Channels.Contains(channelId))
                return true;
        }
        return false;
    }
}
