using Content.Server.Chat.Systems;
using Content.Shared.ADT.Heretic.Components;
using Content.Shared.ADT.Heretic.Systems;
using Content.Shared.Body;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Examine;
using Content.Shared.Eye.Blinding.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Components;
using Content.Shared.Nutrition;
using Content.Shared.StatusEffectNew;
using Content.Shared.Stunnable;
using Content.Shared.Weapons.Melee.Events;
using Content.Shared.Whitelist;
using Robust.Shared.Map;

namespace Content.Server.ADT.Heretic.Systems;

public sealed partial class FleshWormSystem : SharedFleshWormSystem
{
    [Dependency] private SharedHereticSystem _heretic = default!;
    [Dependency] private MobThresholdSystem _threshold = default!;
    [Dependency] private DamageableSystem _dmg = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private ExamineSystemShared _examine = default!;
    [Dependency] private StatusEffectsSystem _status = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private EntityWhitelistSystem _whitelist = default!;

    private readonly HashSet<Entity<MobStateComponent>> _lookMobs = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<FleshWormComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<FleshWormComponent, ComponentShutdown>(OnComponentShutdown);
        SubscribeLocalEvent<FleshWormComponent, EntParentChangedMessage>(OnParentChanged);
        SubscribeLocalEvent<FleshWormComponent, DamageChangedEvent>(OnDamageChanged);
        SubscribeLocalEvent<FleshWormComponent, MeleeHitEvent>(OnMeleeHit);
        SubscribeLocalEvent<FleshWormComponent, IngestingEvent>(OnIngesting);

        SubscribeLocalEvent<FleshWormSegmentComponent, ComponentShutdown>(OnSegmentShutdown);
        SubscribeLocalEvent<FleshWormSegmentComponent, DamageChangedEvent>(OnSegmentDamageChanged);
    }

    private void OnMapInit(Entity<FleshWormComponent> ent, ref MapInitEvent args)
    {
        var count = GetSegmentCount((ent.Owner, null, ent.Comp));
        ent.Comp.PreventSegmentCollide = true;
        AddSegments(ent, count);
        UpdateNoRotateOnMove(ent);

        _lookMobs.Clear();
        _lookup.GetEntitiesInRange(Transform(ent).Coordinates, ent.Comp.MadnessRange, _lookMobs);
        foreach (var (uid, mob) in _lookMobs)
        {
            if (mob.CurrentState != MobState.Alive)
                continue;

            if (_heretic.IsHereticOrGhoul(uid))
                continue;

            if (!_examine.InRangeUnOccluded(uid, ent, ent.Comp.MadnessRange))
                continue;

            _status.TryAddStatusEffectDuration(uid, BlindnessSystem.BlindingStatusEffect, ent.Comp.MadnessBlindDuration);
            _stun.TryUpdateParalyzeDuration(uid, ent.Comp.MadnessParalyzeDuration);
            _chat.TryEmoteWithChat(uid, "Scream", ignoreActionBlocker: true);
        }
    }

    private void OnComponentShutdown(Entity<FleshWormComponent> ent, ref ComponentShutdown args)
    {
        foreach (var netSeg in ent.Comp.TailSegments)
        {
            if (TryGetEntity(netSeg, out var segment) && !TerminatingOrDeleted(segment))
                QueueDel(segment);
        }
    }

    private void OnParentChanged(Entity<FleshWormComponent> ent, ref EntParentChangedMessage args)
    {
        if (TerminatingOrDeleted(ent.Owner))
            return;

        var xform = args.Transform;
        if (args.OldMapId == xform.MapUid ||
            xform.MapID == MapId.Nullspace ||
            xform.MapUid == null ||
            TerminatingOrDeleted(xform.MapUid.Value) ||
            !xform.Coordinates.IsValid(EntityManager))
            return;

        ent.Comp.PreventSegmentCollide = true;
        var netCoords = GetNetCoordinates(xform.Coordinates);
        foreach (var netSeg in ent.Comp.TailSegments)
        {
            if (!TryGetEntity(netSeg, out var seg) ||
                TerminatingOrDeleted(seg.Value) ||
                !SegmentQuery.TryComp(seg.Value, out var segComp))
                continue;

            segComp.Coords = netCoords;
            TransformSystem.SetCoordinates(seg.Value, xform.Coordinates);
            TransformSystem.AttachToGridOrMap(seg.Value);
            Dirty(seg.Value, segComp);
        }

        ent.Comp.LastPos = null;
        Dirty(ent);
    }

    private void OnSegmentShutdown(Entity<FleshWormSegmentComponent> ent, ref ComponentShutdown args)
    {
        if (TerminatingOrDeleted(ent.Comp.Head) || !TryComp<FleshWormComponent>(ent.Comp.Head, out var comp))
            return;

        var head = ent.Comp.Head.Value;
        var headXform = Transform(head);
        if (headXform.MapID == MapId.Nullspace ||
            headXform.MapUid == null ||
            TerminatingOrDeleted(headXform.MapUid.Value))
            return;

        var netEnt = GetNetEntity(ent);
        var index = comp.TailSegments.IndexOf(netEnt);
        if (index < 0)
            return;

        comp.TailSegments.RemoveAt(index);

        for (var i = 0; i < comp.TailSegments.Count; i++)
        {
            if (!TryGetEntity(comp.TailSegments[i], out var seg) ||
                TerminatingOrDeleted(seg.Value) ||
                !SegmentQuery.TryComp(seg.Value, out var segComp))
                continue;

            segComp.Order = i;
            segComp.SegmentCount = comp.TailSegments.Count;
            Dirty(seg.Value, segComp);
        }

        Dirty(head, comp);
        UpdateNoRotateOnMove((head, comp));
        UpdateTailPositions((head, comp, headXform));
    }

    private void OnDamageChanged(Entity<FleshWormComponent> ent, ref DamageChangedEvent args)
    {
        if (TerminatingOrDeleted(ent.Owner))
            return;

        var targetCount = GetSegmentCount((ent.Owner, args.Damageable, ent.Comp));
        var diff = targetCount - ent.Comp.TailSegments.Count;

        if (diff > 0)
            AddSegments(ent, diff);
        else if (diff < 0)
            RemoveSegments(ent, -diff);
    }

    private void OnSegmentDamageChanged(Entity<FleshWormSegmentComponent> ent, ref DamageChangedEvent args)
    {
        if (args.DamageDelta is not { } dmg || !args.DamageIncreased || dmg.GetTotal() <= FixedPoint2.Zero)
            return;

        if (!Exists(ent.Comp.Head) || !HasComp<FleshWormComponent>(ent.Comp.Head.Value))
            return;

        _dmg.TryChangeDamage(ent.Comp.Head.Value, dmg, ignoreResistances: true, interruptsDoAfters: false, origin: args.Origin);
    }

    private void OnMeleeHit(Entity<FleshWormComponent> ent, ref MeleeHitEvent args)
    {
        if (!args.IsHit || args.HitEntities.Count == 0)
            return;

        foreach (var hit in args.HitEntities)
        {
            if (!HasComp<MobStateComponent>(hit) || _heretic.IsHereticOrGhoul(hit))
                continue;

            HealProportional(ent.Owner, ent.Comp.HealOnHit);
            break;
        }
    }

    private void OnIngesting(Entity<FleshWormComponent> ent, ref IngestingEvent args)
    {
        if (!HasComp<OrganComponent>(args.Food) && !_whitelist.IsWhitelistPass(ent.Comp.EatHealWhitelist, args.Food))
            return;

        args.Split.RemoveReagent("UncookedAnimalProteins", args.Split.GetTotalPrototypeQuantity("UncookedAnimalProteins"));
        args.Split.RemoveReagent("GreyMatter", args.Split.GetTotalPrototypeQuantity("GreyMatter"));
        args.Split.RemoveReagent("Toxin", args.Split.GetTotalPrototypeQuantity("Toxin"));
        args.Split.RemoveReagent("Poison", args.Split.GetTotalPrototypeQuantity("Poison"));

        var scale = Math.Clamp(args.Split.Volume.Float() / 10f, 0.25f, 1f);
        HealProportional(ent.Owner, ent.Comp.HealOnEat * scale);
    }

    private int GetSegmentCount(Entity<DamageableComponent?, FleshWormComponent> ent)
    {
        if (!_threshold.TryGetDeadThreshold(ent.Owner, out var threshold))
            return 0;

        var total = _dmg.GetTotalDamage((ent.Owner, ent.Comp1));
        var health = FixedPoint2.Max(FixedPoint2.Zero, threshold.Value - total);
        return Math.Max(0, (int) MathF.Floor(health.Float() / ent.Comp2.HealthPerSegment) - 1);
    }

    private void AddSegments(Entity<FleshWormComponent> ent, int count)
    {
        if (count < 1 || TerminatingOrDeleted(ent.Owner))
            return;

        var xform = Transform(ent);
        if (xform.MapID == MapId.Nullspace ||
            xform.MapUid == null ||
            TerminatingOrDeleted(xform.MapUid.Value) ||
            !xform.Coordinates.IsValid(EntityManager))
            return;

        var spawnCoords = xform.Coordinates;
        var netCoords = GetNetCoordinates(spawnCoords);
        var oldCount = ent.Comp.TailSegments.Count;
        var newTotal = oldCount + count;

        for (var i = 0; i < oldCount; i++)
        {
            if (!TryGetEntity(ent.Comp.TailSegments[i], out var existing) ||
                !SegmentQuery.TryComp(existing.Value, out var existingComp))
                continue;

            existingComp.SegmentCount = newTotal;
            Dirty(existing.Value, existingComp);
        }

        for (var i = 0; i < count; i++)
        {
            var seg = Spawn(ent.Comp.Prototype, spawnCoords);
            TransformSystem.AttachToGridOrMap(seg);
            var netSeg = GetNetEntity(seg);
            ent.Comp.TailSegments.Add(netSeg);

            var segComp = EnsureComp<FleshWormSegmentComponent>(seg);
            segComp.Head = ent.Owner;
            segComp.Order = oldCount + i;
            segComp.SegmentCount = newTotal;
            segComp.Coords = netCoords;
            Dirty(seg, segComp);
        }

        Dirty(ent);
        UpdateNoRotateOnMove(ent);
        UpdateTailPositions((ent.Owner, ent.Comp, xform));
    }

    private void RemoveSegments(Entity<FleshWormComponent> ent, int count)
    {
        if (count < 1)
            return;

        var min = Math.Min(count, ent.Comp.TailSegments.Count);
        for (var i = 0; i < min; i++)
        {
            var netSeg = ent.Comp.TailSegments[^(i + 1)];
            if (TryGetEntity(netSeg, out var seg))
                QueueDel(seg);
        }
    }

    private void UpdateNoRotateOnMove(Entity<FleshWormComponent> ent)
    {
        if (ent.Comp.TailSegments.Count == 0)
            RemCompDeferred<NoRotateOnMoveComponent>(ent);
        else
            EnsureComp<NoRotateOnMoveComponent>(ent);
    }

    private void HealProportional(EntityUid target, float amount)
    {
        if (amount <= 0f || !TryComp<DamageableComponent>(target, out var damageable))
            return;

        var healable = FixedPoint2.Zero;
        foreach (var (_, dmg) in damageable.Damage.DamageDict)
        {
            if (dmg > FixedPoint2.Zero)
                healable += dmg;
        }

        if (healable <= FixedPoint2.Zero)
            return;

        var scale = Math.Min(1f, amount / healable.Float());
        var heal = new DamageSpecifier();
        foreach (var (type, dmg) in damageable.Damage.DamageDict)
        {
            if (dmg > FixedPoint2.Zero)
                heal.DamageDict[type] = dmg * -scale;
        }

        _dmg.TryChangeDamage(target, heal, true);
    }
}
