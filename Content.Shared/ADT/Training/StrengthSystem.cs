using System.Diagnostics.CodeAnalysis;
using Content.Shared.ADT.Grab;
using Content.Shared.ADT.Nutrition;
using Content.Shared.ADT.Weapons.Melee;
using Content.Shared.Cloning.Events;
using Content.Shared.Cuffs.Components;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Events;
using Content.Shared.Damage.Systems;
using Content.Shared.Examine;
using Content.Shared.Humanoid;
using Content.Shared.IdentityManagement;
using Content.Shared.Inventory;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Popups;
using Content.Shared.StatusEffectNew;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Shared.ADT.Training;

public sealed partial class StrengthSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private SatiationSystem _satiation = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedStaminaSystem _stamina = default!;
    [Dependency] private StatusEffectsSystem _statusEffects = default!;

    private static readonly TimeSpan StarvationCheckInterval = TimeSpan.FromSeconds(1);

    private TimeSpan _nextStarvationCheck;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<StrengthComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<StartingStrengthComponent, MapInitEvent>(OnStartingStrengthMapInit);
        SubscribeLocalEvent<StrengthComponent, SexChangedEvent>(OnSexChanged);
        SubscribeLocalEvent<StrengthComponent, CloningEvent>(OnCloning);
        SubscribeLocalEvent<StrengthComponent, GetUserMeleeDamageEvent>(OnGetUserMeleeDamage);
        SubscribeLocalEvent<StrengthComponent, ModifyUncuffDurationEvent>(OnModifyUncuffDuration);
        SubscribeLocalEvent<StrengthComponent, RefreshStaminaCritThresholdEvent>(OnRefreshStaminaCritThreshold);
        SubscribeLocalEvent<StrengthComponent, ADTSatiationRateModifyEvent>(OnSatiationRateModify);
        SubscribeLocalEvent<StrengthComponent, GrabModifierEvent>(OnGrabModifier);
        SubscribeLocalEvent<StrengthComponent, ExaminedEvent>(OnExamined);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_net.IsClient)
            return;

        var now = _timing.CurTime;
        if (now < _nextStarvationCheck)
            return;

        _nextStarvationCheck = now + StarvationCheckInterval;

        var query = EntityQueryEnumerator<StrengthComponent, SatiationComponent>();
        while (query.MoveNext(out var uid, out var strength, out var satiation))
        {
            if (!strength.CanTrain
                || !_satiation.IsValueInRange((uid, satiation), SatiationSystem.Hunger, below: strength.StarvationThreshold)
                || !_proto.TryIndex(strength.Level, out var level)
                || level.Previous is not { } previous
                || !_proto.TryIndex(strength.StarvationMinLevel, out var minLevel)
                || level.Level <= minLevel.Level)
            {
                strength.NextStarvationLoss = null;
                continue;
            }

            if (strength.NextStarvationLoss == null)
            {
                strength.NextStarvationLoss = now + strength.StarvationLevelLossTime;
                continue;
            }

            if (now < strength.NextStarvationLoss)
                continue;

            strength.NextStarvationLoss = now + strength.StarvationLevelLossTime;
            SetLevel((uid, strength), previous);
        }
    }

    public bool TryGetLevel(EntityUid uid, [NotNullWhen(true)] out StrengthLevelPrototype? level)
    {
        level = null;
        if (!TryComp<StrengthComponent>(uid, out var strength) || !_proto.TryIndex(strength.Level, out level))
            return false;

        foreach (var id in strength.Modifiers)
        {
            if (_proto.TryIndex(id, out var modifier)
                && modifier.MinLevel is { } minId
                && _proto.TryIndex(minId, out var min)
                && min.Level > level.Level)
                level = min;
        }

        return true;
    }

    public StrengthLevelPrototype GetMaxLevel(StrengthComponent comp)
    {
        var max = _proto.Index(comp.MaxLevel);
        foreach (var id in comp.Modifiers)
        {
            if (_proto.TryIndex(id, out var modifier)
                && modifier.MaxLevel is { } maxId
                && _proto.TryIndex(maxId, out var modifierMax)
                && modifierMax.Level > max.Level)
                max = modifierMax;
        }

        return max;
    }

    public bool TryExercise(EntityUid user, Entity<TrainingEquipmentComponent?> equipment)
    {
        if (!Resolve(equipment, ref equipment.Comp, false) || !TryComp<StrengthComponent>(user, out var strength))
            return false;

        TryComp<SatiationComponent>(user, out var satiation);
        if (satiation != null
            && _satiation.IsValueInRange((user, satiation), SatiationSystem.Hunger, below: strength.StarvationThreshold))
        {
            _popup.PopupEntity(Loc.GetString(strength.TooHungryPopup), user, user, PopupType.SmallCaution);
            return false;
        }

        if (equipment.Comp.StaminaCost > 0f && TryComp<StaminaComponent>(user, out var stamina))
        {
            if (_stamina.GetStaminaDamage(user, stamina) + equipment.Comp.StaminaCost >= stamina.CritThreshold)
            {
                _popup.PopupEntity(Loc.GetString(strength.TooTiredPopup), user, user, PopupType.SmallCaution);
                return false;
            }

            _stamina.TakeStaminaDamage(user, equipment.Comp.StaminaCost, stamina, visual: false);
        }

        if (satiation != null && equipment.Comp.HungerCost > 0f)
            _satiation.ModifyValue((user, satiation), SatiationSystem.Hunger, -equipment.Comp.HungerCost);

        if (strength.CanTrain)
            AddPoints((user, strength), equipment.Comp.Points * GetTrainingMultiplier(user));

        return true;
    }

    public void AddPoints(Entity<StrengthComponent> ent, float points)
    {
        var max = GetMaxLevel(ent.Comp);
        var level = _proto.Index(ent.Comp.Level);
        var leveledUp = false;

        ent.Comp.Points += points;

        while (level.PointsToNext > 0f
               && ent.Comp.Points >= level.PointsToNext
               && level.Next is { } nextId
               && _proto.TryIndex(nextId, out var next)
               && next.Level <= max.Level)
        {
            ent.Comp.Points -= level.PointsToNext;
            ent.Comp.Level = nextId;
            level = next;
            leveledUp = true;
        }

        if (level.Level >= max.Level || level.Next == null)
            ent.Comp.Points = 0f;

        Dirty(ent);

        if (!leveledUp)
            return;

        _popup.PopupEntity(Loc.GetString(ent.Comp.LevelUpPopup), ent, ent, PopupType.Medium);
        RefreshEffects(ent);
    }

    public void SetLevel(Entity<StrengthComponent?> ent, ProtoId<StrengthLevelPrototype> id, bool popup = true)
    {
        if (!Resolve(ent, ref ent.Comp, false) || !_proto.TryIndex(id, out var level))
            return;

        var max = GetMaxLevel(ent.Comp);
        if (level.Level > max.Level)
            level = max;

        var oldLevel = _proto.Index(ent.Comp.Level);

        ent.Comp.Level = level.ID;
        ent.Comp.Points = 0f;
        Dirty(ent);

        if (level.Level == oldLevel.Level)
            return;

        if (popup)
        {
            var message = level.Level > oldLevel.Level ? ent.Comp.LevelUpPopup : ent.Comp.LevelDownPopup;
            _popup.PopupEntity(Loc.GetString(message), ent, ent, PopupType.Medium);
        }

        RefreshEffects((ent, ent.Comp));
    }

    public void AddModifier(Entity<StrengthComponent?> ent, ProtoId<StrengthModifierPrototype> id)
    {
        if (!Resolve(ent, ref ent.Comp, false)
            || ent.Comp.Modifiers.Contains(id)
            || !_proto.TryIndex(id, out var modifier))
            return;

        ent.Comp.Modifiers.Add(id);
        Dirty(ent);

        if (modifier.GrantLevel is { } grantId
            && _proto.TryIndex(grantId, out var grant)
            && grant.Level > _proto.Index(ent.Comp.Level).Level)
        {
            SetLevel(ent, grantId);
            return;
        }

        RefreshEffects((ent, ent.Comp));
    }

    public void RemoveModifier(Entity<StrengthComponent?> ent, ProtoId<StrengthModifierPrototype> id)
    {
        if (!Resolve(ent, ref ent.Comp, false) || !ent.Comp.Modifiers.Remove(id))
            return;

        Dirty(ent);

        var max = GetMaxLevel(ent.Comp);
        if (_proto.Index(ent.Comp.Level).Level > max.Level)
        {
            SetLevel(ent, max.ID);
            return;
        }

        RefreshEffects((ent, ent.Comp));
    }

    private void OnStartingStrengthMapInit(Entity<StartingStrengthComponent> ent, ref MapInitEvent args)
    {
        SetLevel(ent.Owner, ent.Comp.Level, false);
    }

    private void OnMapInit(Entity<StrengthComponent> ent, ref MapInitEvent args)
    {
        if (HasComp<StartingStrengthComponent>(ent))
            return;

        var sex = TryComp<HumanoidProfileComponent>(ent, out var profile) ? profile.Sex : Sex.Male;
        SetLevel(ent.AsNullable(), GetBaseLevel(ent.Comp, sex), false);
    }

    private void OnSexChanged(Entity<StrengthComponent> ent, ref SexChangedEvent args)
    {
        if (ent.Comp.Points != 0f || ent.Comp.Level != GetBaseLevel(ent.Comp, args.OldSex))
            return;

        SetLevel(ent.AsNullable(), GetBaseLevel(ent.Comp, args.NewSex), false);
    }

    private void OnCloning(Entity<StrengthComponent> ent, ref CloningEvent args)
    {
        SetLevel(args.CloneUid, ent.Comp.CloneLevel, false);
    }

    private void OnGetUserMeleeDamage(Entity<StrengthComponent> ent, ref GetUserMeleeDamageEvent args)
    {
        if (TryGetLevel(ent, out var level) && level.MeleeDamage != null)
            args.Modifiers.Add(level.MeleeDamage);
    }

    private void OnModifyUncuffDuration(Entity<StrengthComponent> ent, ref ModifyUncuffDurationEvent args)
    {
        if (args.User == args.Target && TryGetLevel(ent, out var level))
            args.Duration *= level.BreakoutTimeMultiplier;
    }

    private void OnRefreshStaminaCritThreshold(Entity<StrengthComponent> ent, ref RefreshStaminaCritThresholdEvent args)
    {
        if (TryGetLevel(ent, out var level))
            args.ThresholdValue *= level.StaminaThresholdMultiplier;
    }

    private void OnSatiationRateModify(Entity<StrengthComponent> ent, ref ADTSatiationRateModifyEvent args)
    {
        if (args.Type == SatiationSystem.Hunger && TryGetLevel(ent, out var level))
            args.Multiplier *= level.HungerMultiplier;
    }

    private void OnGrabModifier(Entity<StrengthComponent> ent, ref GrabModifierEvent args)
    {
        if (TryGetLevel(ent, out var level))
            args.Multiplier *= level.GrabEscapeMultiplier;
    }

    private void OnExamined(Entity<StrengthComponent> ent, ref ExaminedEvent args)
    {
        if (!TryGetLevel(ent, out var level) || level.Examine is not { } examine)
            return;

        var slots = _inventory.GetSlotEnumerator(ent.Owner, ent.Comp.ExamineBlockingSlots);
        if (slots.NextItem(out _))
            return;

        args.PushMarkup(Loc.GetString(examine, ("target", Identity.Entity(ent, EntityManager))));
    }

    private static ProtoId<StrengthLevelPrototype> GetBaseLevel(StrengthComponent comp, Sex sex)
    {
        return sex == Sex.Female && comp.FemaleBaseLevel is { } female ? female : comp.BaseLevel;
    }

    private float GetTrainingMultiplier(EntityUid uid)
    {
        if (!_statusEffects.TryEffectsWithComp<TrainingBoostStatusEffectComponent>(uid, out var effects))
            return 1f;

        var multiplier = 1f;
        foreach (var effect in effects)
        {
            multiplier *= effect.Comp1.Multiplier;
        }

        return multiplier;
    }

    private void RefreshEffects(Entity<StrengthComponent> ent)
    {
        if (TryComp<StaminaComponent>(ent, out var stamina))
        {
            _stamina.RefreshStaminaCritThreshold((ent, stamina));
            Dirty(ent, stamina);
        }

        if (TryComp<SatiationComponent>(ent, out var satiation))
            _satiation.ModifyValue((ent, satiation), SatiationSystem.Hunger, 0f);

        var ev = new StrengthChangedEvent();
        RaiseLocalEvent(ent, ref ev);
    }
}
