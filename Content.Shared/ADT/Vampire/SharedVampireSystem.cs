// SPDX-FileCopyrightText: 2021-2026 Corvax
// SPDX-FileCopyrightText: 2024-2026 Wega Team
// SPDX-FileCopyrightText: 2026 Adventure Time SS14 contributors
//
// SPDX-License-Identifier: GPL-3.0-only
//
// Ported from Wega (https://github.com/wega-team/ss14-wega).
// Modified by Adventure Time SS14 in 2026

using System.Numerics;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.Actions.Events;
using Content.Shared.ADT.Chaplain.Systems;
using Content.Shared.ADT.Damage.Systems;
using Content.Shared.ADT.NightVision;
using Content.Shared.ADT.Language;
using Content.Shared.ADT.Vampire.Components;
using Content.Shared.ADT.Vampire.Prototypes;
using Content.Shared.Administration.Logs;
using Content.Shared.Alert;
using Content.Shared.Body;
using Content.Shared.Body.Systems;
using Content.Shared.Chat;
using Content.Shared.Coordinates;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.FixedPoint;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Maps;
using Content.Shared.Metabolism;
using Content.Shared.Mind;
using Content.Shared.Mindshield;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Popups;
using Content.Shared.Stunnable;
using Content.Shared.Throwing;
using Content.Shared.Weapons.Ranged.Events;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;
using StatusEffectsSystem = Content.Shared.StatusEffectNew.StatusEffectsSystem;

namespace Content.Shared.ADT.Vampire;

public abstract partial class SharedVampireSystem : EntitySystem
{
    [Dependency] protected IGameTiming Timing = default!;
    [Dependency] protected INetManager Net = default!;
    [Dependency] protected SharedLanguageSystem Language = default!;
    [Dependency] protected IRobustRandom Random = default!;
    [Dependency] protected ISharedAdminLogManager AdminLog = default!;
    [Dependency] protected ISharedPlayerManager PlayerManager = default!;
    [Dependency] protected SharedActionsSystem Actions = default!;
    [Dependency] protected AlertsSystem Alerts = default!;
    [Dependency] protected SharedAudioSystem Audio = default!;
    [Dependency] protected BloodstreamSystem Bloodstream = default!;
    [Dependency] protected SharedChaplainSystem Chaplain = default!;
    [Dependency] protected SharedChatSystem Chat = default!;
    [Dependency] protected SharedContainerSystem Container = default!;
    [Dependency] protected DamageableSystem Damage = default!;
    [Dependency] protected SharedDoAfterSystem DoAfter = default!;
    [Dependency] protected EntityLookupSystem Lookup = default!;
    [Dependency] protected MindShieldSystem MindShield = default!;
    [Dependency] protected SharedEyeSystem Eye = default!;
    [Dependency] protected GroupHealSystem GroupHeal = default!;
    [Dependency] protected SharedInteractionSystem Interaction = default!;
    [Dependency] protected InventorySystem Inventory = default!;
    [Dependency] protected SharedMapSystem Map = default!;
    [Dependency] protected MetabolizerSystem Metabolizer = default!;
    [Dependency] protected SharedMindSystem Mind = default!;
    [Dependency] protected MobStateSystem MobState = default!;
    [Dependency] protected MobThresholdSystem MobThreshold = default!;
    [Dependency] protected MovementSpeedModifierSystem MovementSpeed = default!;
    [Dependency] protected MovementModStatusSystem MovementMod = default!;
    [Dependency] protected SharedNightVisionSystem NightVision = default!;
    [Dependency] protected SharedPopupSystem Popup = default!;
    [Dependency] protected SatiationSystem Satiation = default!;
    [Dependency] protected StatusEffectsSystem Status = default!;
    [Dependency] protected SharedStunSystem Stun = default!;
    [Dependency] protected ThrowingSystem Throwing = default!;
    [Dependency] protected MetaDataSystem MetaDataSys = default!;
    [Dependency] protected SharedPointLightSystem PointLight = default!;
    [Dependency] protected TileSystem Tile = default!;
    [Dependency] protected SharedTransformSystem TransformSys = default!;
    [Dependency] protected TurfSystem Turf = default!;
    [Dependency] protected SharedUserInterfaceSystem Ui = default!;
    [Dependency] protected SharedVisualBodySystem VisualBody = default!;

    public override void Initialize()
    {
        base.Initialize();

        InitializeLifecycle();
        InitializeBite();
        InitializeBasic();
        InitializeEnvironment();
        InitializeHemomancer();
        InitializeUmbrae();
        InitializeGargantua();
        InitializeDantalion();
        InitializeBestia();
        InitializeVariants();
        InitializeDiablerie();
        InitializeThralls();

        SubscribeLocalEvent<VampireComponent, ShotAttemptedEvent>(OnShotAttempted);
        SubscribeLocalEvent<VampireComponent, ExaminedEvent>(OnVampireExamined);

        SubscribeLocalEvent<VampireActionComponent, ActionAttemptEvent>(OnActionAttempt);
        SubscribeLocalEvent<VampireActionComponent, ActionPerformedEvent>(OnActionPerformed);

        Subs.BuiEvents<VampireComponent>(VampireUiKey.ClassSelection, subs =>
        {
            subs.Event<VampireClassSelectedMessage>(OnClassSelectedMessage);
        });
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (Net.IsClient)
            return;

        UpdateEnvironment();
        UpdateCloaks();
        UpdateTimedEffects();
        UpdateUltimates();
    }

    public bool TryGetVampire(EntityUid uid, [NotNullWhen(true)] out Entity<VampireComponent>? vampire)
    {
        vampire = null;

        if (TryComp<VampireComponent>(uid, out var comp))
        {
            vampire = (uid, comp);
            return true;
        }

        if (TryComp<VampirePolymorphComponent>(uid, out var polymorph)
            && TryComp(polymorph.Body, out comp))
        {
            vampire = (polymorph.Body, comp);
            return true;
        }

        return false;
    }

    private bool TryGetActionVampire(EntityUid action, EntityUid user, [NotNullWhen(true)] out Entity<VampireComponent>? vampire)
    {
        if (TryGetVampire(user, out vampire))
            return true;

        if (TryComp<ActionComponent>(action, out var actionComp)
            && actionComp.Container is { } container
            && TryGetVampire(container, out vampire))
            return true;

        return false;
    }

    public VampireClassPrototype? GetClass(VampireComponent component)
    {
        if (component.Class is not { } classId)
            return null;

        return ProtoMan.TryIndex(classId, out var proto) ? proto : null;
    }

    public bool HasTruePower(EntityUid uid)
    {
        return HasComp<SupremeVampireComponent>(uid);
    }

    public SupremeVampireComponent? GetTruePower(EntityUid uid)
    {
        return CompOrNull<SupremeVampireComponent>(uid);
    }

    public FixedPoint2 GetMaxBlood(VampireComponent component)
    {
        return component.BaseMaxBlood + component.Vitae * component.MaxBloodPerVitae;
    }

    public FixedPoint2 AdjustCostForSuppression(EntityUid vampire, FixedPoint2 cost)
    {
        var suppression = Chaplain.GetSuppression(vampire);
        if (suppression is not { } amount)
            return cost;

        return cost * (1 + amount.Float() / 100f);
    }

    public bool CanAfford(Entity<VampireComponent> vampire, FixedPoint2 cost)
    {
        if (cost <= 0)
            return true;

        return vampire.Comp.Blood >= AdjustCostForSuppression(vampire, cost);
    }

    public bool TryUseBlood(Entity<VampireComponent> vampire, FixedPoint2 cost, bool popup = true)
    {
        if (cost <= 0)
            return true;

        var adjusted = AdjustCostForSuppression(vampire, cost);
        if (vampire.Comp.Blood < adjusted)
        {
            if (popup)
                SendNotEnoughBloodPopup(vampire);

            return false;
        }

        SetBlood(vampire, vampire.Comp.Blood - adjusted);
        return true;
    }

    public void AddBlood(Entity<VampireComponent> vampire, FixedPoint2 amount)
    {
        if (amount <= 0)
            return;

        SetBlood(vampire, vampire.Comp.Blood + amount);
    }

    public void SetBlood(Entity<VampireComponent> vampire, FixedPoint2 amount)
    {
        var clamped = FixedPoint2.Clamp(amount, FixedPoint2.Zero, GetMaxBlood(vampire.Comp));
        if (clamped == vampire.Comp.Blood)
            return;

        vampire.Comp.Blood = clamped;
        Dirty(vampire);
        Alerts.UpdateAlert(vampire.Owner, vampire.Comp.BloodAlert);
    }

    public void AddVitae(Entity<VampireComponent> vampire, FixedPoint2 amount)
    {
        if (amount <= 0)
            return;

        vampire.Comp.Vitae += amount;
        Chaplain.SetHolyPower(vampire, vampire.Comp.Vitae.Float());
        Dirty(vampire);
        Alerts.UpdateAlert(vampire.Owner, vampire.Comp.BloodAlert);

        var ev = new VampireVitaeGainedEvent(amount);
        RaiseLocalEvent(vampire, ref ev);
        UpdatePowers(vampire);
    }

    public FixedPoint2 GetVitaeFromMind(VampireBiteComponent bite, EntityUid mind)
    {
        return bite.VitaeByMind.GetValueOrDefault(mind, FixedPoint2.Zero);
    }

    protected void SendNotEnoughBloodPopup(EntityUid uid)
    {
        Popup.PopupEntity(Loc.GetString("vampire-blood-sacrifice-insufficient-blood"), uid, uid, PopupType.SmallCaution);
    }

    public FixedPoint2 GetActionCost(Entity<VampireComponent> vampire, VampireActionComponent action)
    {
        var cost = action.CostOverride ?? action.BloodCost;
        if (action.AffectedByTrophies)
            cost = GetTrophyAdjustedCost(vampire, cost);

        return cost;
    }

    private void OnActionAttempt(Entity<VampireActionComponent> ent, ref ActionAttemptEvent args)
    {
        if (args.Cancelled)
            return;

        if (!TryGetActionVampire(ent, args.User, out var vampire))
            return;

        ent.Comp.SkipCharge = false;
        ent.Comp.CostOverride = null;

        if (HasComp<VampireFormActionComponent>(ent) && IsPolymorphedForm(args.User))
            return;

        if (TryComp<ActionComponent>(ent, out var actionComp) && actionComp.Toggled && ent.Comp.FreeToggleOff)
            return;

        if (ent.Comp.RequiredVitae > 0 && vampire.Value.Comp.Vitae < ent.Comp.RequiredVitae)
        {
            args.Cancelled = true;
            args.Reason = Loc.GetString("vampire-action-not-enough-vitae", ("amount", ent.Comp.RequiredVitae));
            return;
        }

        if (ent.Comp.RequiresFullPower && !HasTruePower(vampire.Value))
        {
            args.Cancelled = true;
            args.Reason = Loc.GetString("vampire-action-requires-full-power");
            return;
        }

        if (!CanAfford(vampire.Value, GetActionCost(vampire.Value, ent.Comp)))
        {
            args.Cancelled = true;
            args.Reason = Loc.GetString("vampire-blood-sacrifice-insufficient-blood");
        }
    }

    private void OnActionPerformed(Entity<VampireActionComponent> ent, ref ActionPerformedEvent args)
    {
        if (ent.Comp.CooldownOverride is { } cooldown)
        {
            ent.Comp.CooldownOverride = null;
            Actions.SetCooldown(ent.Owner, cooldown);
        }

        if (ent.Comp.SkipCharge)
        {
            ent.Comp.SkipCharge = false;
            ent.Comp.CostOverride = null;
            return;
        }

        if (ent.Comp.FreeToggleOff && TryComp<ActionComponent>(ent, out var actionComp) && IsToggleAction(ent) && !actionComp.Toggled)
        {
            ent.Comp.CostOverride = null;
            return;
        }

        if (!TryGetActionVampire(ent, args.Performer, out var vampire))
            return;

        var cost = GetActionCost(vampire.Value, ent.Comp);
        ent.Comp.CostOverride = null;
        TryUseBlood(vampire.Value, cost, false);

        if (ent.Comp.Effect is { } effect)
            PredictedSpawnAttachedTo(effect, args.Performer.ToCoordinates());

        if (args.Target is { } target && ent.Comp.TargetEffect is { } targetEffect)
            PredictedSpawnAttachedTo(targetEffect, target.ToCoordinates());
    }

    private bool IsToggleAction(EntityUid action)
    {
        return Actions.GetEvent(action) is { Toggle: true };
    }

    protected void SetFormActionActive(EntityUid? action, bool active)
    {
        if (!TryComp<VampireFormActionComponent>(action, out var form))
            return;

        var uid = action.Value;
        var meta = MetaData(uid);
        if (active)
        {
            form.OriginalName ??= meta.EntityName;
            form.OriginalDescription ??= meta.EntityDescription;
            MetaDataSys.SetEntityName(uid, Loc.GetString(form.RevertName), meta);
            MetaDataSys.SetEntityDescription(uid, Loc.GetString(form.RevertDescription), meta);

            if (TryComp<VampireActionComponent>(uid, out var vampireAction))
                vampireAction.CooldownOverride = form.RevertDelay;

            return;
        }

        if (form.OriginalName is { } name)
            MetaDataSys.SetEntityName(uid, name, meta);

        if (form.OriginalDescription is { } description)
            MetaDataSys.SetEntityDescription(uid, description, meta);

        form.OriginalName = null;
        form.OriginalDescription = null;
    }

    protected void PlayImpact(EntityUid source, VampireImpact? impact, bool predicted = true)
    {
        if (impact == null)
            return;

        if (predicted)
            Audio.PlayPredicted(impact.Sound, source, source);
        else if (Net.IsServer)
            Audio.PlayPvs(impact.Sound, source);

        if (impact.GroundEffect is { } groundEffect)
        {
            if (predicted)
                PredictedSpawnAtPosition(groundEffect, Transform(source).Coordinates);
            else if (Net.IsServer)
                SpawnAtPosition(groundEffect, Transform(source).Coordinates);
        }

        if (impact.Effect is not { } effect)
            return;

        if (predicted)
            PredictedSpawnAttachedTo(effect, source.ToCoordinates());
        else if (Net.IsServer)
            SpawnAttachedTo(effect, source.ToCoordinates());
    }

    protected void Dash(EntityUid uid, Vector2 target, float maxDistance, float speed)
    {
        var offset = target - TransformSys.GetWorldPosition(uid);
        var distance = Math.Min(maxDistance, offset.Length());
        if (distance <= 0.01f)
            return;

        Throwing.TryThrow(uid,
            offset.Normalized() * distance,
            speed,
            compensateFriction: true,
            recoil: false,
            playSound: false,
            doSpin: false);
    }

    protected void SkipCharge(EntityUid? action)
    {
        if (TryComp<VampireActionComponent>(action, out var comp))
            comp.SkipCharge = true;
    }

    protected void OverrideCharge(EntityUid? action, FixedPoint2 cost)
    {
        if (TryComp<VampireActionComponent>(action, out var comp))
            comp.CostOverride = cost;
    }

    protected FixedPoint2 GetBaseCost(EntityUid? action)
    {
        return CompOrNull<VampireActionComponent>(action)?.BloodCost ?? FixedPoint2.Zero;
    }

    protected bool CanAffordAction(Entity<VampireComponent> vampire, EntityUid? action, FixedPoint2? overrideCost = null)
    {
        if (!TryComp<VampireActionComponent>(action, out var comp))
            return true;

        var cost = overrideCost ?? GetActionCost(vampire, comp);
        if (CanAfford(vampire, cost))
            return true;

        SendNotEnoughBloodPopup(vampire);
        return false;
    }

    public bool ShouldHaveTruePower(VampireComponent component)
    {
        if (GetClass(component) is not { } vampireClass)
            return false;

        if (component.Vitae < vampireClass.FullPowerVitae)
            return false;

        return !vampireClass.RequireVictimsForFullPower || component.UniqueVictims >= component.RequiredVictims;
    }

    public int? GetNextThreshold(VampireComponent component)
    {
        if (GetClass(component) is not { } vampireClass)
            return component.Vitae < component.ClassSelectionVitae ? component.ClassSelectionVitae : null;

        foreach (var threshold in vampireClass.Tiers.Keys.OrderBy(k => k))
        {
            if (component.Vitae < threshold)
                return threshold;
        }

        return component.Vitae < vampireClass.FullPowerVitae ? vampireClass.FullPowerVitae : null;
    }

    public void UpdatePowers(Entity<VampireComponent> vampire)
    {
        if (Net.IsClient)
            return;

        if (TryComp<VampireNightVisionComponent>(vampire, out var vampireVision)
            && vampire.Comp.Vitae >= vampireVision.RequiredVitae
            && !HasVampireNightVision(vampire))
            GrantNightVision(vampire);

        if (GetClass(vampire.Comp) is not { } vampireClass)
            return;

        foreach (var (threshold, actions) in vampireClass.Tiers.OrderBy(kv => kv.Key))
        {
            if (vampire.Comp.Vitae < threshold)
                break;

            foreach (var action in actions)
                AddVampireAction(vampire, vampireClass, action);
        }

        UpdateThrallCount(vampire);
        UpdateBestiaLimits(vampire);
        UpdateXrayVision(vampire);

        if (ShouldHaveTruePower(vampire.Comp) && !HasTruePower(vampire))
            GrantTruePower(vampire, vampireClass);

        Dirty(vampire);
    }

    public EntityUid? GetVampireAction(VampireComponent component, EntProtoId proto)
    {
        foreach (var action in component.ActionEntities)
        {
            if (Prototype(action)?.ID == proto.Id)
                return action;
        }

        return null;
    }

    public bool HasVampireAction(VampireComponent component, EntProtoId proto)
    {
        return GetVampireAction(component, proto) != null;
    }

    public bool TryGetVampireAction<TEvent>(VampireComponent component, out EntityUid action) where TEvent : BaseActionEvent
    {
        foreach (var uid in component.ActionEntities)
        {
            if (Actions.GetEvent(uid) is not TEvent)
                continue;

            action = uid;
            return true;
        }

        action = default;
        return false;
    }

    protected EntityUid? GrantVampireAction(Entity<VampireComponent> vampire, EntProtoId proto)
    {
        if (GetVampireAction(vampire.Comp, proto) is { } existing)
            return existing;

        if (Actions.AddAction(vampire, proto) is not { } action)
            return null;

        vampire.Comp.ActionEntities.Add(action);
        Dirty(vampire);
        return action;
    }

    protected void RevokeVampireAction(Entity<VampireComponent> vampire, EntityUid action)
    {
        vampire.Comp.ActionEntities.Remove(action);
        vampire.Comp.BaseActionDelays.Remove(action);
        Actions.RemoveAction(vampire.Owner, action);
        Dirty(vampire);
    }

    protected void RevokeAllVampireActions(Entity<VampireComponent> vampire)
    {
        foreach (var action in vampire.Comp.ActionEntities.ToList())
            Actions.RemoveAction(vampire.Owner, action);

        vampire.Comp.ActionEntities.Clear();
        vampire.Comp.BaseActionDelays.Clear();
        Dirty(vampire);
    }

    private bool IsReplacedByHeldAction(VampireComponent component, VampireClassPrototype vampireClass, EntProtoId proto)
    {
        foreach (var (replacement, replaced) in vampireClass.Replaces)
        {
            if (replaced == proto && HasVampireAction(component, replacement))
                return true;
        }

        return false;
    }

    protected void AddVampireAction(Entity<VampireComponent> vampire, VampireClassPrototype vampireClass, EntProtoId actionProto)
    {
        if (HasVampireAction(vampire.Comp, actionProto) || IsReplacedByHeldAction(vampire.Comp, vampireClass, actionProto))
            return;

        if (vampireClass.Replaces.TryGetValue(actionProto, out var replaced) && GetVampireAction(vampire.Comp, replaced) is { } old)
            RevokeVampireAction(vampire, old);

        if (GrantVampireAction(vampire, actionProto) == null)
            return;

        if (TryComp<VampireDiablerieComponent>(vampire, out var diablerie) && diablerie.DiablerieLevel > 0)
            ApplyCooldownReduction(vampire, diablerie.DiablerieLevel);

        AdminLog.Add(LogType.Action, LogImpact.Low,
            $"{ToPrettyString(vampire):user} unlocked vampire action {actionProto}.");
    }

    protected void ApplyCooldownReduction(Entity<VampireComponent> vampire, int level)
    {
        var diablerie = CompOrNull<VampireDiablerieComponent>(vampire);
        var perLevel = diablerie?.CooldownReductionPerLevel ?? 0.05f;
        var reduction = Math.Clamp(level * perLevel, 0f, 0.2f);
        if (reduction <= 0)
            return;

        var actions = new List<EntityUid>(vampire.Comp.ActionEntities);
        if (diablerie != null)
            actions.AddRange(diablerie.ActionEntities);

        foreach (var actionUid in actions)
        {
            if (!TryComp<ActionComponent>(actionUid, out var actionComp) || actionComp.UseDelay is not { } useDelay)
                continue;

            if (!vampire.Comp.BaseActionDelays.TryGetValue(actionUid, out var baseDelay))
            {
                baseDelay = useDelay;
                vampire.Comp.BaseActionDelays[actionUid] = baseDelay;
            }

            Actions.SetUseDelay(actionUid, baseDelay * (1 - reduction) * GetDiablerieDelayMultiplier(diablerie, actionUid, level));
        }
    }

    private float GetDiablerieDelayMultiplier(VampireDiablerieComponent? diablerie, EntityUid action, int level)
    {
        if (diablerie == null)
            return 1f;

        return Actions.GetEvent(action) switch
        {
            VampireRejuvenateActionEvent when level >= 1 => diablerie.RejuvenateDelayMultiplier,
            VampireGlareActionEvent when level >= 2 => diablerie.GlareDelayMultiplier,
            _ => 1f,
        };
    }

    public bool TrySelectClass(Entity<VampireComponent> vampire, ProtoId<VampireClassPrototype> classId, bool force = false)
    {
        if (!ProtoMan.TryIndex(classId, out var vampireClass))
            return false;

        if (!force)
        {
            if (vampire.Comp.Class != null || HasComp<VampireInferiorComponent>(vampire) || !vampireClass.Selectable)
                return false;

            if (vampire.Comp.Vitae < vampire.Comp.ClassSelectionVitae)
                return false;
        }

        if (Net.IsClient)
            return true;

        if (vampire.Comp.Class != null)
            ClearClass(vampire);

        foreach (var proto in vampire.Comp.ClasslessActions)
        {
            if (GetVampireAction(vampire.Comp, proto) is { } classless)
                RevokeVampireAction(vampire, classless);
        }

        vampire.Comp.Class = classId;

        SetEyeColor(vampire, vampireClass.EyeColor);
        EntityManager.AddComponents(vampire, vampireClass.Components, false);

        if (vampireClass.NightVisionOnSelect)
            GrantNightVision(vampire);

        if (vampireClass.StrongHolyResistance)
            MakeUnholy(vampire);

        var selected = new VampireClassSelectedEvent(vampireClass.ID);
        RaiseLocalEvent(vampire, ref selected);
        Dirty(vampire);
        UpdateVictimsAlert(vampire);
        UpdatePowers(vampire);
        return true;
    }

    private void ClearClass(Entity<VampireComponent> vampire)
    {
        RevokeAllVampireActions(vampire);

        foreach (var proto in vampire.Comp.BaseActions)
            GrantVampireAction(vampire, proto);

        if (GetClass(vampire.Comp) is { } oldClass)
            EntityManager.RemoveComponents(vampire, oldClass.Components);

        RemComp<SupremeVampireComponent>(vampire);
    }

    private void OnClassSelectedMessage(Entity<VampireComponent> ent, ref VampireClassSelectedMessage args)
    {
        Ui.CloseUi(ent.Owner, VampireUiKey.ClassSelection, args.Actor);
        TrySelectClass(ent, args.SelectedClass);
    }

    public void SetEyeColor(EntityUid uid, Color color)
    {
        if (!VisualBody.TryGatherMarkingsData(uid, null, out var profiles, out _, out _))
            return;

        var newProfiles = profiles.ToDictionary(kv => kv.Key, kv => kv.Value with { EyeColor = color });
        VisualBody.ApplyProfiles(uid, newProfiles);
    }

    public Color GetCurrentEyeColor(EntityUid uid)
    {
        if (VisualBody.TryGatherMarkingsData(uid, null, out var profiles, out _, out _))
            return profiles.Values.FirstOrDefault().EyeColor;

        return Color.White;
    }

    private void OnShotAttempted(Entity<VampireComponent> ent, ref ShotAttemptedEvent args)
    {
        if (GetClass(ent.Comp) is not { BlockGuns: true })
            return;

        args.Cancel();

        var now = Timing.CurTime;
        if (now < ent.Comp.NextGunPopup)
            return;

        ent.Comp.NextGunPopup = now + ent.Comp.GunPopupDelay;
        Popup.PopupEntity(Loc.GetString("gun-disabled"), ent, ent, PopupType.LargeCaution);
    }

    private void OnVampireExamined(Entity<VampireComponent> ent, ref ExaminedEvent args)
    {
        if (args.Examiner != ent.Owner)
            return;

        args.PushMarkup(Loc.GetString("vampire-examine-self",
            ("vitae", ent.Comp.Vitae.Int()),
            ("blood", ent.Comp.Blood.Int()),
            ("maxBlood", GetMaxBlood(ent.Comp).Int()),
            ("victims", ent.Comp.UniqueVictims),
            ("required", ent.Comp.RequiredVictims)));

        if (GetNextThreshold(ent.Comp) is { } next)
            args.PushMarkup(Loc.GetString("vampire-examine-next-threshold", ("vitae", next)));
    }

    protected bool IsProtectedByFaith(EntityUid target, EntityUid vampire)
    {
        return HasComp<Content.Shared.ADT.Chaplain.Components.HolyShieldComponent>(target) && !HasTruePower(vampire);
    }

    protected bool IsInSpace(EntityUid uid)
    {
        var position = TransformSys.GetMapCoordinates(uid);
        if (!Map.TryFindGridAt(position, out var gridUid, out var grid))
            return true;

        if (!Map.TryGetTileRef(gridUid, grid, position.Position, out var tileRef))
            return true;

        return IsStarlightTile(uid, tileRef);
    }

    protected bool IsStarlightTile(EntityUid uid, TileRef tileRef)
    {
        if (!TryComp<VampireWeaknessComponent>(uid, out var weakness))
            return false;

        return weakness.StarlightTiles.Contains(Turf.GetContentTileDefinition(tileRef).ID);
    }

    protected bool TrySpawnBlocking(EntityCoordinates coords, EntProtoId proto, EntityUid owner)
    {
        if (TransformSys.GetGrid(coords) is not { } grid || !TryComp<Robust.Shared.Map.Components.MapGridComponent>(grid, out var gridComp))
            return false;

        if (!Map.TryGetTileRef(grid, gridComp, coords, out var tileRef)
            || Turf.IsTileBlocked(tileRef, Content.Shared.Physics.CollisionGroup.Impassable))
            return false;

        var spawned = PredictedSpawnAtPosition(proto, coords);
        var prevent = EnsureComp<Content.Shared.Physics.PreventCollideComponent>(spawned);
        prevent.Uid = owner;
        return true;
    }
}
