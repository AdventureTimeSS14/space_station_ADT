using System.Numerics;
using Content.Shared.ADT.Cult;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.Silicons.StationAi;
using Robust.Client.GameObjects;
using Robust.Client.Player;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Spawners;
using Robust.Shared.Utility;

namespace Content.Client.ADT.Cult;

public sealed class ADTCultSystem : SharedADTCultSystem
{
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    private enum HaloLayer : byte
    {
        Halo,
        Aura,
        Pedestal,
        Disguise,
    }

    private static readonly ResPath HaloPath = new("ADT/Cult/halo.rsi");
    private static readonly ResPath EffectsPath = new("ADT/Cult/effects.rsi");
    private const float FutureLifetime = 60f;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTCultHaloComponent, AfterAutoHandleStateEvent>(OnHaloState);
        SubscribeLocalEvent<ADTCultHaloComponent, ComponentShutdown>(OnHaloShutdown);
        SubscribeLocalEvent<ADTCultAuraComponent, AfterAutoHandleStateEvent>(OnAuraState);
        SubscribeLocalEvent<ADTCultAuraComponent, ComponentShutdown>(OnAuraShutdown);
        SubscribeLocalEvent<ADTCultPedestalDisplayComponent, AfterAutoHandleStateEvent>(OnPedestalState);
        SubscribeLocalEvent<ADTCultRuneDisguiseComponent, ComponentStartup>(OnDisguiseStartup);
        SubscribeLocalEvent<LocalPlayerAttachedEvent>(OnPlayerAttached);
        SubscribeNetworkEvent<ADTCultFutureEvent>(OnFuture);
    }

    private void OnHaloState(Entity<ADTCultHaloComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        if (!TryComp<SpriteComponent>(ent, out var sprite))
            return;

        var layer = _sprite.LayerMapReserve((ent, sprite), HaloLayer.Halo);
        _sprite.LayerSetRsi((ent, sprite), layer, HaloPath, ent.Comp.State);
        _sprite.LayerSetOffset((ent, sprite), layer, new Vector2(0f, 0.5f));
        sprite.LayerSetShader(layer, "unshaded");
    }

    private void OnHaloShutdown(Entity<ADTCultHaloComponent> ent, ref ComponentShutdown args)
    {
        RemoveLayer(ent, HaloLayer.Halo);
    }

    private void RemoveLayer(EntityUid uid, HaloLayer key)
    {
        if (TryComp<SpriteComponent>(uid, out var sprite) && _sprite.LayerMapTryGet((uid, sprite), key, out var layer, false))
            _sprite.RemoveLayer((uid, sprite), layer);
    }

    private void OnAuraState(Entity<ADTCultAuraComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        if (!TryComp<SpriteComponent>(ent, out var sprite))
            return;

        var layer = _sprite.LayerMapReserve((ent, sprite), HaloLayer.Aura);
        _sprite.LayerSetRsi((ent, sprite), layer, EffectsPath, "shield-cult");
        _sprite.LayerSetVisible((ent, sprite), layer, ent.Comp.Active && ent.Comp.Visible);
        sprite.LayerSetShader(layer, "unshaded");
    }

    private void OnAuraShutdown(Entity<ADTCultAuraComponent> ent, ref ComponentShutdown args)
    {
        RemoveLayer(ent, HaloLayer.Aura);
    }

    private void OnPedestalState(Entity<ADTCultPedestalDisplayComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        if (!TryComp<SpriteComponent>(ent, out var sprite))
            return;

        var visible = ent.Comp.Icon != null
            && _player.LocalEntity is { } player
            && (IsCultist(player) || HasComp<Content.Shared.Ghost.Components.GhostComponent>(player));

        var layer = _sprite.LayerMapReserve((ent, sprite), HaloLayer.Pedestal);
        _sprite.LayerSetVisible((ent, sprite), layer, visible);

        if (!visible)
            return;

        _sprite.LayerSetTexture((ent, sprite), layer, _sprite.Frame0(ent.Comp.Icon!));
        _sprite.LayerSetOffset((ent, sprite), layer, new Vector2(0f, 0.5f));
        _sprite.LayerSetColor((ent, sprite), layer, Color.FromHex("#ff5555aa"));
        sprite.LayerSetShader(layer, "unshaded");
    }

    private void OnDisguiseStartup(Entity<ADTCultRuneDisguiseComponent> ent, ref ComponentStartup args)
    {
        UpdateDisguise(ent);
    }

    private void OnPlayerAttached(LocalPlayerAttachedEvent args)
    {
        var query = AllEntityQuery<ADTCultRuneDisguiseComponent>();
        while (query.MoveNext(out var uid, out var disguise))
        {
            UpdateDisguise((uid, disguise));
        }
    }

    private void UpdateDisguise(Entity<ADTCultRuneDisguiseComponent> ent)
    {
        if (!TryComp<SpriteComponent>(ent, out var sprite))
            return;

        var silicon = _player.LocalEntity is { } player && (HasComp<BorgChassisComponent>(player) || HasComp<StationAiHeldComponent>(player));
        var layer = _sprite.LayerMapReserve((ent, sprite), HaloLayer.Disguise);
        _sprite.LayerSetRsi((ent, sprite), layer, ent.Comp.Blood.RsiPath, ent.Comp.Blood.RsiState);
        _sprite.LayerSetColor((ent, sprite), layer, ent.Comp.Color);

        for (var i = 0; i < layer; i++)
        {
            _sprite.LayerSetVisible((ent, sprite), i, !silicon);
        }

        _sprite.LayerSetVisible((ent, sprite), layer, silicon);
    }

    private void OnFuture(ADTCultFutureEvent ev)
    {
        SpawnIllusions(ev.Walls, "ADTEffectCultFutureWall");
        SpawnIllusions(ev.Floors, "ADTEffectCultFutureFloor");
    }

    private void SpawnIllusions(List<NetCoordinates> coordinates, string prototype)
    {
        foreach (var netCoordinates in coordinates)
        {
            var uid = Spawn(prototype, GetCoordinates(netCoordinates));
            EnsureComp<TimedDespawnComponent>(uid).Lifetime = FutureLifetime;
        }
    }
}
