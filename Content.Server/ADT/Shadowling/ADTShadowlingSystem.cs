using System.Linq;
using Content.Server.Body;
using Content.Shared.ADT.Chaplain.Components;
using Content.Shared.ADT.Language;
using Content.Shared.ADT.NightVision;
using Content.Shared.ADT.Shadowling;
using Content.Shared.Actions;
using Content.Shared.Body;
using Content.Shared.Cloning.Events;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Examine;
using Content.Shared.Eye.Blinding.Systems;
using Content.Shared.IdentityManagement;
using Content.Shared.Inventory;
using Content.Shared.Mindshield;
using Content.Shared.Mobs.Systems;
using Content.Shared.NPC.Prototypes;
using Content.Shared.NPC.Systems;
using Content.Shared.StatusEffectNew;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Shadowling;

public sealed class ADTShadowlingSystem : EntitySystem
{
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private MindShieldSystem _mindShield = default!;
    [Dependency] private SharedLanguageSystem _language = default!;
    [Dependency] private NpcFactionSystem _faction = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private MobThresholdSystem _mobThreshold = default!;
    [Dependency] private SharedVisualBodySystem _visualBody = default!;
    [Dependency] private SharedNightVisionSystem _nightVision = default!;
    [Dependency] private StatusEffectsSystem _statusEffects = default!;
    [Dependency] private BodySystem _body = default!;

    public static readonly ProtoId<LanguagePrototype> HivemindLanguage = "ADTShadowlingCollectiveMind";
    public static readonly ProtoId<NpcFactionPrototype> ShadowlingFaction = "ADTShadowling";
    public static readonly ProtoId<NpcFactionPrototype> NanotrasenFaction = "NanoTrasen";
    public static readonly EntProtoId TumorProto = "ADTShadowTumor";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTShadowlingComponent, MapInitEvent>(OnShadowlingInit, after: [typeof(VisualBodySystem)]);
        SubscribeLocalEvent<ADTShadowlingComponent, ComponentShutdown>(OnShadowlingShutdown);

        SubscribeLocalEvent<ADTShadowlingThrallComponent, MapInitEvent>(OnThrallInit, after: [typeof(VisualBodySystem)]);
        SubscribeLocalEvent<ADTShadowlingThrallComponent, ComponentShutdown>(OnThrallShutdown);
        SubscribeLocalEvent<ADTShadowlingThrallComponent, ExaminedEvent>(OnThrallExamined);
        SubscribeLocalEvent<ADTShadowlingThrallComponent, CloningEvent>(OnThrallCloning);

        SubscribeLocalEvent<ADTLesserShadowlingComponent, MapInitEvent>(OnLesserInit, after: [typeof(VisualBodySystem)]);
        SubscribeLocalEvent<ADTLesserShadowlingComponent, ComponentShutdown>(OnLesserShutdown);

        SubscribeLocalEvent<ADTAscendantShadowlingComponent, MapInitEvent>(OnAscendantInit, after: [typeof(VisualBodySystem)]);

        SubscribeLocalEvent<ADTAscendantPhasedComponent, MapInitEvent>(OnPhasedInit, after: [typeof(VisualBodySystem)]);
        SubscribeLocalEvent<ADTAscendantPhasedComponent, ComponentShutdown>(OnPhasedShutdown);
    }

    private void OnShadowlingInit(Entity<ADTShadowlingComponent> ent, ref MapInitEvent args)
    {
        JoinHivemind(ent);

        if (ent.Comp.Hatched)
        {
            GrantActions(ent, ent.Comp.HatchedActions, ent.Comp.GrantedActions);
            RegrantUnlockedAbilities(ent);
            SetEyeColor(ent, ent.Comp.EyeColor);
        }
        else
        {
            GrantActions(ent, ent.Comp.DisguisedActions, ent.Comp.GrantedActions);
        }
    }

    private void OnShadowlingShutdown(Entity<ADTShadowlingComponent> ent, ref ComponentShutdown args)
    {
        RemoveActions(ent.Comp.GrantedActions);
    }

    public void MarkHatched(Entity<ADTShadowlingComponent> ent)
    {
        if (ent.Comp.Hatched)
            return;

        ent.Comp.Hatched = true;
        Dirty(ent);

        RemoveActions(ent.Comp.GrantedActions);
        GrantActions(ent, ent.Comp.HatchedActions, ent.Comp.GrantedActions);
        RegrantUnlockedAbilities(ent);
    }

    public bool TryUnlockAbility(Entity<ADTShadowlingComponent> ent, EntProtoId action)
    {
        if (!ent.Comp.UnlockedAbilities.Add(action))
            return false;

        GrantActions(ent, new List<EntProtoId> { action }, ent.Comp.GrantedActions);
        return true;
    }

    public void RestoreProgress(Entity<ADTShadowlingComponent> ent)
    {
        RegrantUnlockedAbilities(ent);
    }

    private void RegrantUnlockedAbilities(Entity<ADTShadowlingComponent> ent)
    {
        foreach (var action in ent.Comp.UnlockedAbilities)
        {
            GrantActions(ent, new List<EntProtoId> { action }, ent.Comp.GrantedActions);
        }

        if (ent.Comp.AscensionUnlocked)
            GrantActions(ent, new List<EntProtoId> { ent.Comp.AscendAction }, ent.Comp.GrantedActions);
    }

    public bool IsMindShielded(EntityUid target)
    {
        _mindShield.GetMindshieldStatus(target, out var isMindshielded, out _);
        return isMindshielded;
    }

    public bool TryMakeThrall(EntityUid target, EntityUid? master = null)
    {
        if (HasComp<ADTShadowlingComponent>(target)
            || HasComp<ADTShadowlingThrallComponent>(target)
            || HasComp<ADTAscendantShadowlingComponent>(target))
            return false;

        if (IsMindShielded(target) || HasComp<ChaplainComponent>(target))
            return false;

        if (!TryImplantTumor(target, TumorProto))
            return false;

        var thrall = EnsureComp<ADTShadowlingThrallComponent>(target);
        thrall.Master = master;
        Dirty(target, thrall);

        ClearBlindness(target);

        var ev = new ADTShadowlingThrallAddedEvent(target, master);
        RaiseLocalEvent(ev);
        return true;
    }

    private bool TryImplantTumor(EntityUid target, EntProtoId tumorProto)
    {
        if (!HasComp<BodyComponent>(target))
            return false;

        foreach (var _ in _body.EnumerateOrgans<ADTShadowTumorComponent>(target))
            return true;

        var tumor = Spawn(tumorProto, Transform(target).Coordinates);
        if (_body.TryInsertOrgan(target, tumor))
            return true;

        QueueDel(tumor);
        return false;
    }

    private void OnThrallInit(Entity<ADTShadowlingThrallComponent> ent, ref MapInitEvent args)
    {
        JoinHivemind(ent);

        if (!HasComp<ADTLesserShadowlingComponent>(ent))
            GrantActions(ent, ent.Comp.Actions, ent.Comp.GrantedActions);
    }

    private void OnThrallShutdown(Entity<ADTShadowlingThrallComponent> ent, ref ComponentShutdown args)
    {
        RemoveActions(ent.Comp.GrantedActions);
        LeaveHivemind(ent);

        if (TryComp<NightVisionComponent>(ent, out var nightVision) && !nightVision.Innate)
            RemCompDeferred<NightVisionComponent>(ent);
    }

    private void OnThrallCloning(Entity<ADTShadowlingThrallComponent> ent, ref CloningEvent args)
    {
        if (!args.Settings.EventComponents.Contains(Factory.GetRegistration(ent.Comp.GetType()).Name))
            return;

        var thrall = EnsureComp<ADTShadowlingThrallComponent>(args.CloneUid);
        thrall.Master = ent.Comp.Master;
        Dirty(args.CloneUid, thrall);

        if (HasComp<ADTLesserShadowlingComponent>(ent))
            EnsureComp<ADTLesserShadowlingComponent>(args.CloneUid);
    }

    private void OnThrallExamined(Entity<ADTShadowlingThrallComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        if (_inventory.TryGetSlotEntity(ent, "mask", out _))
            return;

        args.PushMarkup(Loc.GetString(ent.Comp.ExamineText, ("target", Identity.Entity(ent, EntityManager))));
    }

    private void OnLesserInit(Entity<ADTLesserShadowlingComponent> ent, ref MapInitEvent args)
    {
        JoinHivemind(ent);

        if (TryComp<ADTShadowlingThrallComponent>(ent, out var thrall))
            RemoveActions(thrall.GrantedActions);

        GrantActions(ent, ent.Comp.Actions, ent.Comp.GrantedActions);
        SetEyeColor(ent, ent.Comp.EyeColor);
        ClearBlindness(ent);
    }

    private void ClearBlindness(EntityUid uid)
    {
        _statusEffects.TryRemoveStatusEffect(uid, BlindnessSystem.BlindingStatusEffect);
    }

    private void OnLesserShutdown(Entity<ADTLesserShadowlingComponent> ent, ref ComponentShutdown args)
    {
        RemoveActions(ent.Comp.GrantedActions);
    }

    private void OnAscendantInit(Entity<ADTAscendantShadowlingComponent> ent, ref MapInitEvent args)
    {
        JoinHivemind(ent);
        GrantActions(ent, ent.Comp.Actions, ent.Comp.GrantedActions);
    }

    private void OnPhasedInit(Entity<ADTAscendantPhasedComponent> ent, ref MapInitEvent args)
    {
        GrantActions(ent, new List<EntProtoId> { ent.Comp.UnphaseAction }, ent.Comp.GrantedActions);
    }

    private void OnPhasedShutdown(Entity<ADTAscendantPhasedComponent> ent, ref ComponentShutdown args)
    {
        RemoveActions(ent.Comp.GrantedActions);
    }

    public void KillOutright(EntityUid target, EntityUid? origin = null)
    {
        if (!_mobThreshold.TryGetDeadThreshold(target, out var threshold))
            return;

        var damage = new DamageSpecifier();
        damage.DamageDict.Add("Asphyxiation", threshold.Value);
        _damageable.TryChangeDamage(target, damage, true, origin: origin);
    }

    private void SetEyeColor(EntityUid uid, Color color)
    {
        if (!_visualBody.TryGatherMarkingsData(uid, null, out var profiles, out _, out _))
            return;

        _visualBody.ApplyProfiles(uid, profiles.ToDictionary(pair => pair.Key, pair => pair.Value with { EyeColor = color }));
    }

    private void GrantActions(EntityUid uid, List<EntProtoId> protos, List<EntityUid> granted)
    {
        foreach (var proto in protos)
        {
            EntityUid? action = null;
            if (!_actions.AddAction(uid, ref action, proto.Id))
                continue;

            if (action != null)
                granted.Add(action.Value);
        }
    }

    private void RemoveActions(List<EntityUid> granted)
    {
        foreach (var action in granted)
        {
            _actions.RemoveAction(action);
        }

        granted.Clear();
    }

    private void JoinHivemind(EntityUid uid)
    {
        _language.AddSpokenLanguage(uid, HivemindLanguage);
        _faction.RemoveFaction(uid, NanotrasenFaction, false);
        _faction.AddFaction(uid, ShadowlingFaction);
    }

    private void LeaveHivemind(EntityUid uid)
    {
        if (HasComp<ADTShadowlingComponent>(uid)
            || HasComp<ADTLesserShadowlingComponent>(uid)
            || HasComp<ADTAscendantShadowlingComponent>(uid))
            return;

        if (TryComp<LanguageSpeakerComponent>(uid, out var speaker))
        {
            speaker.Languages.Remove(HivemindLanguage);
            _language.SelectDefaultLanguage(uid, speaker);
        }

        _faction.RemoveFaction(uid, ShadowlingFaction, false);
        _faction.AddFaction(uid, NanotrasenFaction);
    }

}

public sealed class ADTShadowlingThrallAddedEvent : EntityEventArgs
{
    public readonly EntityUid Thrall;
    public readonly EntityUid? Master;

    public ADTShadowlingThrallAddedEvent(EntityUid thrall, EntityUid? master)
    {
        Thrall = thrall;
        Master = master;
    }
}
