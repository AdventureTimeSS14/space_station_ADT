using System.Numerics;
using Content.Server.Destructible;
using Content.Shared.ADT.ImpactShield;
using Content.Shared.Buckle.Components;
using Content.Shared.Camera;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Item;
using Content.Shared.Mobs.Components;
using Content.Shared.NPC.Systems;
using Content.Shared.Throwing;
using Content.Shared.Wall;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.SpaceWhale;

public sealed partial class ADTSpaceWhaleSystem
{
    [Dependency] private ADTImpactShieldSystem _shield = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private DestructibleSystem _destructible = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private NpcFactionSystem _faction = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedCameraRecoilSystem _recoil = default!;
    [Dependency] private ThrowingSystem _throwing = default!;

    private static readonly ProtoId<DamageTypePrototype> StructureDamageType = "Blunt";

    private readonly HashSet<Entity<MobStateComponent>> _mobs = new();
    private readonly HashSet<Entity<DamageableComponent>> _structures = new();
    private readonly HashSet<Entity<CameraRecoilComponent>> _cameras = new();

    private void StartBreach(Entity<ADTSpaceWhaleComponent> ent, EntityUid grid, MapCoordinates nose)
    {
        var whale = ent.Comp;

        var matrix = _transform.GetInvWorldMatrix(grid);
        var start = Vector2.Transform(nose.Position - whale.Direction * whale.HeadReach, matrix);
        var end = Vector2.Transform(nose.Position + whale.Direction * whale.BreachDistance, matrix);

        OpenSurface(whale, grid, start, end);
        whale.BreachStart = whale.Travelled;
        whale.Struck.Clear();

        _audio.PlayPvs(whale.BreachSound, ent);

        if (whale.DustPrototype is { } dust)
            Spawn(dust, nose);

        Shake(_transform.ToCoordinates(nose), whale.ShakeRange, whale.Direction * whale.ShakeStrength);
    }

    private void Shake(EntityCoordinates coordinates, float range, Vector2 kick)
    {
        _cameras.Clear();
        _lookup.GetEntitiesInRange(coordinates, range, _cameras);

        foreach (var camera in _cameras)
        {
            _recoil.KickCamera(camera, kick, camera.Comp);
        }
    }

    private void Strike(Entity<ADTSpaceWhaleComponent> ent, TransformComponent xform, bool onSurface)
    {
        var whale = ent.Comp;
        var position = new MapCoordinates(xform.LocalPosition, xform.MapID);

        StrikeMobs(ent, position, whale.StrikeRadius);

        if (!onSurface)
            return;

        var factor = whale.Attack == ADTSpaceWhaleAttack.Emerge ? whale.EmergeDamageFactor : 1f;

        DamageStructures(
            ent,
            position,
            whale.StrikeRadius,
            (whale.Passing ? whale.BiteWallFraction : whale.WallDamageFraction) * factor,
            (whale.Passing ? whale.BiteStructureFraction : whale.StructureDamageFraction) * factor,
            whale.Struck);
    }

    private void StrikeMobs(Entity<ADTSpaceWhaleComponent> ent, MapCoordinates position, float radius)
    {
        _mobs.Clear();
        _lookup.GetEntitiesInRange(position, radius, _mobs, LookupFlags.Uncontained);

        var emerging = ent.Comp.Attack == ADTSpaceWhaleAttack.Emerge;
        var approach = position.Offset(-ent.Comp.Direction * ent.Comp.BreachDistance);

        foreach (var mob in _mobs)
        {
            if (!CanHurt(ent, mob) || !ent.Comp.Struck.Add(mob))
                continue;

            if (!emerging && _shield.IsShielded(mob, approach))
                continue;

            _damageable.TryChangeDamage(mob.Owner, ent.Comp.BiteDamage, origin: ent.Owner);
            _audio.PlayPvs(ent.Comp.BiteSound, ent);

            if (emerging)
                ThrowAside(ent, mob, position.Position);
        }
    }

    private void ThrowAside(Entity<ADTSpaceWhaleComponent> ent, EntityUid mob, Vector2 position)
    {
        if (TerminatingOrDeleted(mob) || TryComp<BuckleComponent>(mob, out var buckle) && buckle.Buckled)
            return;

        var offset = _transform.GetMapCoordinates(mob).Position - position;
        var side = Vector2Helpers.Cross(ent.Comp.Direction, offset) >= 0f ? 1f : -1f;
        var direction = new Vector2(-ent.Comp.Direction.Y, ent.Comp.Direction.X) * side;

        _throwing.TryThrow(mob, direction * ent.Comp.EmergeThrowDistance, ent.Comp.EmergeThrowSpeed, ent.Owner);
    }

    public bool CanHurt(EntityUid whale, EntityUid mob)
    {
        return mob != whale && !_mobState.IsDead(mob) && !_faction.IsEntityFriendly(whale, mob);
    }

    public void DamageStructures(
        EntityUid origin,
        MapCoordinates position,
        float radius,
        float wallFraction,
        float structureFraction,
        HashSet<EntityUid>? struck = null)
    {
        _structures.Clear();
        _lookup.GetEntitiesInRange(position, radius, _structures, LookupFlags.Static | LookupFlags.Dynamic);

        foreach (var structure in _structures)
        {
            if (HasComp<ItemComponent>(structure) || HasComp<MobStateComponent>(structure))
                continue;

            var destroyedAt = _destructible.DestroyedAt(structure);

            if (destroyedAt == FixedPoint2.MaxValue || struck != null && !struck.Add(structure))
                continue;

            var fraction = HasComp<WallComponent>(structure) ? wallFraction : structureFraction;

            if (TryComp<ADTImpactShieldComponent>(structure, out var shield))
                fraction = wallFraction * shield.DamageFactor;

            var damage = new DamageSpecifier();
            damage.DamageDict.Add(StructureDamageType, destroyedAt * fraction);

            _damageable.TryChangeDamage(
                structure.Owner,
                damage,
                ignoreResistances: true,
                origin: origin,
                ignoreGlobalModifiers: true);
        }
    }
}
