using System.Linq;
using Content.Goobstation.Shared.LightDetection.Components;
using Content.Server.ADT.Hallucinations.Systems;
using Content.Server.Atmos.Components;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Shuttles.Systems;
using Content.Shared.ADT.Cult;
using Content.Shared.ADT.Grab;
using Content.Shared.Atmos.Components;
using Content.Shared.Chat;
using Content.Shared.EntityEffects.Effects.StatusEffects;
using Content.Shared.Humanoid;
using Content.Shared.Interaction;
using Content.Shared.Light.Components;
using Content.Shared.Mobs.Components;
using Content.Shared.Physics;
using Content.Shared.Popups;
using Robust.Shared.Audio;
using Robust.Shared.EntitySerialization;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics.Events;
using Robust.Shared.Player;
using Robust.Shared.Random;

namespace Content.Server.ADT.Cult;

public sealed partial class ADTCultSystem
{
    [Dependency] private AtmosphereSystem _atmosphere = default!;
    [Dependency] private MapLoaderSystem _mapLoader = default!;
    [Dependency] private SchizophreniaSystem _schizophrenia = default!;
    [Dependency] private ShuttleSystem _shuttle = default!;

    private const int GodPhraseCount = 12;

    private void InitializeHeaven()
    {
        SubscribeLocalEvent<ADTCultStationPortalComponent, StartCollideEvent>(OnStationPortalCollide);
        SubscribeLocalEvent<ADTCultAnomalyComponent, ActivateInWorldEvent>(OnAnomalyActivate);
    }

    public void EnsureHeaven(Entity<ADTCultRuleComponent> cult)
    {
        if (cult.Comp.Heaven != null)
            return;

        var options = new DeserializationOptions
        {
            InitializeMaps = true,
        };

        if (!_mapLoader.TryLoadMap(cult.Comp.HeavenMap, out var map, out var grids, options) || grids.Count == 0)
        {
            Log.Error($"Failed to load the cult heaven from {cult.Comp.HeavenMap}");
            return;
        }

        _map.SetPaused(map.Value.Comp.MapId, false);
        var heaven = grids.First();
        cult.Comp.Heaven = heaven;
        RemComp<ImplicitRoofComponent>(heaven);
        _shuttle.Disable(heaven);
        _transform.SetLocalRotation(heaven, Angle.Zero);

        var atmosphere = EnsureComp<GridAtmosphereComponent>(heaven);
        EnsureComp<GasTileOverlayComponent>(heaven);
        _atmosphere.RebuildGridAtmosphere((heaven, atmosphere, heaven.Comp));
        CreateAnomalies(cult);
    }

    private EntityCoordinates? GetHeavenDestination(Entity<ADTCultRuleComponent> cult)
    {
        return cult.Comp.Heaven is { } heaven ? GetFreeTile(heaven) : null;
    }

    public EntityCoordinates? GetFreeTile(EntityUid gridUid)
    {
        if (!TryComp<MapGridComponent>(gridUid, out var grid))
            return null;

        var tiles = _map.GetAllTiles(gridUid, grid).Where(tile => !_turf.IsSpace(tile)).ToList();
        for (var i = 0; i < 100 && tiles.Count > 0; i++)
        {
            var tile = _random.PickAndTake(tiles);
            if (!_turf.IsTileBlocked(tile, CollisionGroup.MobMask))
                return _turf.GetTileCenter(tile);
        }

        return null;
    }

    public EntityCoordinates? GetStationDestination()
    {
        var stations = _station.GetStations();
        if (stations.Count == 0 || _station.GetLargestGrid(_random.Pick(stations)) is not { } grid)
            return null;

        return GetFreeTile(grid);
    }

    public void CreateAnomalies(Entity<ADTCultRuleComponent> cult)
    {
        if (cult.Comp.Heaven == null)
            return;

        var existing = EntityQuery<ADTCultAnomalyComponent>().Count();
        for (var i = 0; i < cult.Comp.MaxAnomalies && existing + i < cult.Comp.AnomalyLimit; i++)
        {
            if (GetHeavenDestination(cult) is { } coordinates)
                Spawn(_random.Pick(cult.Comp.Anomalies), coordinates);
        }
    }

    private void OnAnomalyActivate(Entity<ADTCultAnomalyComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled || !IsCultist(args.User) || !TryGetCult(out var cult))
            return;

        if (HasComp<ADTCultEminenceComponent>(args.User))
        {
            args.Handled = true;

            foreach (var anomaly in _lookup.GetEntitiesInRange<ADTCultAnomalyComponent>(Transform(ent).Coordinates, 1.5f))
            {
                DestroyAnomaly(anomaly, cult);
            }

            return;
        }

        if (!HasComp<ADTCultConstructComponent>(args.User))
            return;

        args.Handled = true;
        DestroyAnomaly(ent, cult);
    }

    private void DestroyAnomaly(Entity<ADTCultAnomalyComponent> ent, Entity<ADTCultRuleComponent> cult)
    {
        AdjustFavor(cult, _random.Next(ent.Comp.MinFavor, ent.Comp.MaxFavor + 1));
        cult.Comp.AnomaliesDestroyed++;
        SpawnSparks(Transform(ent).Coordinates);
        QueueDel(ent);
    }

    private void OnStationPortalCollide(Entity<ADTCultStationPortalComponent> ent, ref StartCollideEvent args)
    {
        var other = args.OtherEntity;
        if (!HasComp<MobStateComponent>(other) || GetStationDestination() is not { } target)
            return;

        CultTeleport(other, target, GrabStage.Soft, out var companion);

        if (HasComp<HumanoidProfileComponent>(other))
            ParalyzeByPortal(other, ent.Comp.Paralyze);

        if (companion is { } mob)
            ParalyzeByPortal(mob, ent.Comp.Paralyze);
    }

    private void ParalyzeByPortal(EntityUid uid, TimeSpan duration)
    {
        if (IsCultist(uid))
        {
            Stun.TryKnockdown(uid, duration, drop: false);
            return;
        }

        Stun.TryUpdateParalyzeDuration(uid, duration);
    }

    public void UpdatePassiveFavor(Entity<ADTCultRuleComponent> cult)
    {
        var gain = (float) cult.Comp.Territory.Count;

        foreach (var (id, power) in cult.Comp.Aspects)
        {
            var kind = ProtoMan.Index(id).LightGain;
            if (kind == ADTCultLightGain.None)
                continue;

            var scale = 1.4f * MathF.Sqrt(power) + power / 4f;
            var query = EntityQueryEnumerator<ADTCultHolyTileComponent, LightDetectionComponent>();
            while (query.MoveNext(out _, out _, out var light))
            {
                var level = Math.Clamp(light.CurrentLightLevel, 0f, 1f);
                gain += kind == ADTCultLightGain.Dark
                    ? (0.6f - level) * 0.05f * scale
                    : (level - 0.4f) * 0.03f * scale;
            }
        }

        cult.Comp.PassiveGain = gain;

        if (gain != 0)
            AdjustFavor(cult, gain);
    }

    public void UpdateHeaven(Entity<ADTCultRuleComponent> cult)
    {
        if (cult.Comp.Heaven is not { } heaven)
            return;

        if (_timing.CurTime >= cult.Comp.NextAnomalies)
        {
            cult.Comp.NextAnomalies = _timing.CurTime + cult.Comp.AnomalyDelay;
            CreateAnomalies(cult);
        }

        if (_timing.CurTime < cult.Comp.NextSpook)
            return;

        cult.Comp.NextSpook = _timing.CurTime + cult.Comp.SpookDelay;

        var map = Transform(heaven).MapUid;
        var visitors = _player.Sessions
            .Where(session => session.AttachedEntity is { } player && HasComp<HumanoidProfileComponent>(player) && Transform(player).MapUid == map)
            .ToList();

        if (visitors.Count > 0)
            Spook(cult, _random.Pick(visitors));
    }

    private void Spook(Entity<ADTCultRuleComponent> cult, ICommonSession session)
    {
        if (session.AttachedEntity is not { } victim || _mobState.IsDead(victim))
            return;

        var strength = (float) Math.Clamp(Math.Cbrt(_ticker.RoundDuration().TotalSeconds * 10), 1, 30) * cult.Comp.SpookDamageScale;

        if (IsCultist(victim) && _random.Prob(0.8f))
        {
            cult.Comp.NextSpook = _timing.CurTime;

            if (_random.Prob(0.15f))
                Damage(victim, -_random.NextFloat(0, strength), -_random.NextFloat(0, strength), ignoreResistances: true);

            return;
        }

        if (_random.Prob(0.2f))
        {
            _audio.PlayPvs(_random.Pick(cult.Comp.SpookSounds), victim);
        }
        else if (_random.Prob(0.2f))
        {
            var phrase = Loc.GetString($"adt-cult-god-phrase-{_random.Next(1, GodPhraseCount + 1)}");
            Popup.PopupEntity(phrase, victim, victim, PopupType.LargeCaution);
            _chat.ChatMessageToOne(ChatChannel.Server, phrase, $"[font size=22][bold]{phrase}[/bold][/font]", default, false, session.Channel, Color.Red);
        }
        else if (_random.Prob(0.2f))
        {
            Damage(victim, _random.NextFloat(-3, strength), _random.NextFloat(-3, strength), ignoreResistances: true);
        }
        else if (_random.Prob(0.15f))
        {
            Damage(victim, _random.NextFloat(-strength, 3), _random.NextFloat(-strength, 3), ignoreResistances: true);
        }
        else if (_random.Prob(0.05f))
        {
            _schizophrenia.AddOrAdjustHallucinations(victim, cult.Comp.Hallucinations, cult.Comp.HallucinationsTime, StatusEffectMetabolismType.Update);
        }
        else if (_random.Prob(0.01f))
        {
            var phrase = Loc.GetString($"adt-cult-human-phrase-{_random.Next(1, cult.Comp.HumanPhrases + 1)}");
            _chatSystem.TrySendInGameICMessage(victim, phrase, InGameICChatType.Speak, false);
        }
    }
}
