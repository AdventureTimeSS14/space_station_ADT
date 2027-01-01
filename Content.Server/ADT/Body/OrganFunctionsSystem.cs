using Content.Server.ADT.Deafness;
using Content.Server.Body.Systems;
using Content.Server.Chat.Systems;
using Content.Shared.ADT.Body.OrganHealth;
using Content.Shared.Flash;
using Content.Shared.ADT.Deafness;
using Content.Shared.ADT.Salvage.Components;
using Content.Shared.Body;
using Content.Shared.Body.Components;
using Content.Shared.Chat;
using Content.Shared.Chat.Prototypes;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.Eye.Blinding.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Jittering;
using Content.Shared.Medical;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Speech.EntitySystems;
using Content.Shared.Stunnable;
using Content.Shared.Zombies;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server.ADT.Body;

public sealed partial class OrganFunctionsSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private BodySystem _body = default!;
    [Dependency] private OrganHealthSystem _organHealth = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedJitteringSystem _jittering = default!;
    [Dependency] private VomitSystem _vomit = default!;
    [Dependency] private BlindableSystem _blindable = default!;
    [Dependency] private BlurryVisionSystem _blurry = default!;
    [Dependency] private ADTDeafnessSystem _deafness = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private StutteringSystem _stuttering = default!;
    [Dependency] private SharedStunSystem _stun = default!;

    private static readonly ProtoId<OrganCategoryPrototype> Heart = "Heart";
    private static readonly ProtoId<OrganCategoryPrototype> Lungs = "Lungs";
    private static readonly ProtoId<OrganCategoryPrototype> Liver = "Liver";
    private static readonly ProtoId<OrganCategoryPrototype> Kidneys = "Kidneys";
    private static readonly ProtoId<OrganCategoryPrototype> Stomach = "Stomach";
    private static readonly ProtoId<OrganCategoryPrototype> Eyes = "Eyes";
    private static readonly ProtoId<OrganCategoryPrototype> Ears = "Ears";
    private static readonly ProtoId<OrganCategoryPrototype> Tongue = "Tongue";
    private static readonly ProtoId<OrganCategoryPrototype> Brain = "Brain";
    private static readonly ProtoId<EmotePrototype> CoughEmote = "Cough";

    private static readonly TimeSpan HeartAttackSecondStage = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan HeartAttackThirdStage = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan DefibrillatorStrainWindow = TimeSpan.FromSeconds(60);
    private const int DefibrillatorStrainPeriod = 3;
    private const float DefibrillatorZapDamage = 2.4f;
    private const float DefibrillatorStrainDamage = 20f;
    private const float FlashEyesDamage = 3f;
    private const float DamagedEyesBlur = 2f;
    private const float DamagedLungsCoughChance = 0.08f;
    private const float DamagedBrainSymptomChance = 0.08f;
    private const float FailingBrainSeizureChance = 0.15f;
    private static readonly TimeSpan BrainStutterDuration = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan BrainSeizureDuration = TimeSpan.FromSeconds(5);
    private const float FailingStomachVomitChance = 0.05f;
    private const float DamagedHeartArrhythmiaChance = 0.2f;
    private const float DamagedStomachVomitChance = 0.02f;
    private const float DamagedEarsRingingChance = 0.04f;
    private const float EarsRingingSeverity = 2.5f;

    private static readonly ProtoId<DamageTypePrototype> PoisonType = "Poison";

    private static readonly DamageSpecifier ArrhythmiaDamage = Asphyxiation(1);
    private static readonly DamageSpecifier HeartAttackDamage = Asphyxiation(3);
    private static readonly DamageSpecifier HeartStoppedDamage = Asphyxiation(8);

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<OrganHealthComponent, OrganGotInsertedEvent>(OnOrganInserted);
        SubscribeLocalEvent<OrganHealthComponent, OrganGotRemovedEvent>(OnOrganRemoved);
        SubscribeLocalEvent<OrganHealthComponent, OrganStageChangedEvent>(OnStageChanged);
        SubscribeLocalEvent<OrganHealthComponent, BodyRelayedEvent<CanMetabolizeGasEvent>>(OnCanMetabolizeGas,
            after: new[] { typeof(RespiratorSystem) });
        SubscribeLocalEvent<OrganFunctionsComponent, TargetDefibrillatedEvent>(OnDefibrillated);
        SubscribeLocalEvent<OrganFunctionsComponent, AfterFlashedEvent>(OnFlashed);
    }

    private void OnOrganInserted(Entity<OrganHealthComponent> ent, ref OrganGotInsertedEvent args)
    {
        if (!HasComp<MobStateComponent>(args.Target))
            return;

        EnsureComp<OrganTraumaComponent>(args.Target);

        var functions = EnsureComp<OrganFunctionsComponent>(args.Target);
        functions.NextUpdate = _timing.CurTime;

        if (HasComp<OrganTraitsComponent>(ent))
            RefreshTraits(args.Target);

        if (CompOrNull<OrganComponent>(ent)?.Category is not { } category)
            return;

        functions.ExpectedCategories.Add(category);
        OnClusterChanged(args.Target, category);
    }

    private void OnOrganRemoved(Entity<OrganHealthComponent> ent, ref OrganGotRemovedEvent args)
    {
        if (!TryComp<OrganFunctionsComponent>(args.Target, out var functions))
            return;

        functions.NextUpdate = _timing.CurTime;

        if (!TerminatingOrDeleted(ent))
            RemComp<ADTIdleMetabolizerComponent>(ent);

        if (HasComp<OrganTraitsComponent>(ent))
            RefreshTraits(args.Target);

        if (CompOrNull<OrganComponent>(ent)?.Category is not { } category)
            return;

        ForgetForeignOrgan((args.Target, functions), category);
        OnClusterChanged(args.Target, category);
    }

    private void ForgetForeignOrgan(Entity<OrganFunctionsComponent> body, ProtoId<OrganCategoryPrototype> category)
    {
        if (!TryComp<InitialBodyComponent>(body, out var initialBody))
            return;

        var initialOrgans = initialBody.Organs;
        if (initialOrgans.ContainsKey(category) || _organHealth.TryGetOrgan(body, category, out _))
            return;

        body.Comp.ExpectedCategories.Remove(category);

        if (category == Heart)
            body.Comp.HeartAttackStart = null;
        else if (category == Liver)
            body.Comp.LiverDamagedTime = TimeSpan.Zero;
    }

    private void OnStageChanged(Entity<OrganHealthComponent> ent, ref OrganStageChangedEvent args)
    {
        if (args.Body is not { } body || !TryComp<OrganFunctionsComponent>(body, out var functions))
            return;

        functions.NextUpdate = _timing.CurTime;

        if (_mobState.IsIncapacitated(body))
            return;

        if (args.NewStage > args.OldStage)
            _popup.PopupEntity(Loc.GetString("organ-health-stage-worse", ("organ", ent.Owner)), body, body, PopupType.SmallCaution);
        else if (args.NewStage == OrganStage.Healthy)
            _popup.PopupEntity(Loc.GetString("organ-health-stage-healed", ("organ", ent.Owner)), body, body, PopupType.Small);
    }

    private void OnCanMetabolizeGas(Entity<OrganHealthComponent> ent, ref BodyRelayedEvent<CanMetabolizeGasEvent> args)
    {
        if (!HasComp<LungComponent>(ent))
            return;

        var saturation = ent.Comp.Stage switch
        {
            OrganStage.Failing => 0f,
            OrganStage.Damaged => args.Args.Saturation * 0.5f,
            _ => args.Args.Saturation,
        };

        args.Args = args.Args with { Saturation = saturation };
    }

    private void OnFlashed(Entity<OrganFunctionsComponent> ent, ref AfterFlashedEvent args)
    {
        if (args.Target != ent.Owner)
            return;

        var damage = CompOrNull<OrganTraumaComponent>(ent)?.FlashEyesDamage ?? FlashEyesDamage;
        _organHealth.ChangeDamage(ent, Eyes, damage, OrganKind.Organic);
    }

    private void OnDefibrillated(Entity<OrganFunctionsComponent> ent, ref TargetDefibrillatedEvent args)
    {
        var now = _timing.CurTime;
        ent.Comp.DefibrillatorZaps.RemoveAll(zap => now - zap > DefibrillatorStrainWindow);
        ent.Comp.DefibrillatorZaps.Add(now);

        var hasHeart = _organHealth.TryGetOrgan(ent, Heart, out var heart);
        if (hasHeart)
        {
            var strain = ent.Comp.DefibrillatorZaps.Count % DefibrillatorStrainPeriod == 0;
            _organHealth.ChangeDamage(ent, Heart, strain ? DefibrillatorStrainDamage : DefibrillatorZapDamage);
        }

        if (ent.Comp.HeartAttackStart == null || !hasHeart || heart.Comp.Stage == OrganStage.Failing)
            return;

        ent.Comp.HeartAttackStart = null;
        _popup.PopupEntity(Loc.GetString("organ-heart-attack-stopped"), ent, ent, PopupType.Medium);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        UpdateHeartClusters(now);

        var query = EntityQueryEnumerator<OrganFunctionsComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (now < comp.NextUpdate)
                continue;

            comp.NextUpdate = now + comp.UpdateInterval;

            var alive = !_mobState.IsDead(uid);
            if (alive)
                HealOrgans(uid, (float) comp.UpdateInterval.TotalSeconds);

            UpdateSenses((uid, comp));

            if (!alive)
                continue;

            UpdateHeart((uid, comp), now);
            UpdateLiver(uid, comp);
            UpdateKidneys(uid, comp);
            UpdateStomach(uid, comp);
            UpdateEars(uid, comp);
            UpdateLungs(uid, comp);
            UpdateBrain(uid, comp);
        }
    }

    private void HealOrgans(EntityUid body, float seconds)
    {
        foreach (var organ in _body.EnumerateOrgans<OrganHealthComponent>(body))
        {
            var health = organ.Comp2;
            if (!OrganHealthSystem.CanRegenerate(health))
                continue;

            _organHealth.ChangeDamage((organ.Owner, health), -health.HealRate * seconds);
        }
    }

    private OrganStage? GetCategoryStage(EntityUid body, OrganFunctionsComponent comp, ProtoId<OrganCategoryPrototype> category)
    {
        if (!comp.ExpectedCategories.Contains(category))
            return null;

        return _organHealth.TryGetOrgan(body, category, out var organ) ? organ.Comp.Stage : OrganStage.Failing;
    }

    private void UpdateSenses(Entity<OrganFunctionsComponent> ent)
    {
        var eyes = GetCategoryStage(ent, ent.Comp, Eyes);
        var blind = eyes is OrganStage.Damaged or OrganStage.Failing;
        var blur = eyes == OrganStage.Bruised ? DamagedEyesBlur : 0f;
        var mute = GetCategoryStage(ent, ent.Comp, Tongue) == OrganStage.Failing;

        if (blind != ent.Comp.Blind || !MathHelper.CloseTo(blur, ent.Comp.Blur) || mute != ent.Comp.Mute)
        {
            var visionChanged = blind != ent.Comp.Blind || !MathHelper.CloseTo(blur, ent.Comp.Blur);
            ent.Comp.Blind = blind;
            ent.Comp.Blur = blur;
            ent.Comp.Mute = mute;
            Dirty(ent);

            if (visionChanged)
            {
                _blindable.UpdateIsBlind(ent.Owner);
                _blurry.UpdateBlurMagnitude(ent.Owner);
            }
        }

        if (GetCategoryStage(ent, ent.Comp, Ears) != OrganStage.Failing)
            return;

        var severity = CompOrNull<ADTDeafenedComponent>(ent)?.Severity ?? 0f;
        var threshold = CompOrNull<ADTDeafenedComponent>(ent)?.TotalThreshold ?? 2f;
        var missing = threshold + 1f - severity;
        if (missing > 0f)
            _deafness.Deafen(ent, missing);
    }

    private void UpdateHeart(Entity<OrganFunctionsComponent> ent, TimeSpan now)
    {
        if (HasComp<CursedHeartComponent>(ent))
        {
            ent.Comp.HeartAttackStart = null;
            return;
        }

        var stage = GetCategoryStage(ent, ent.Comp, Heart);
        if (stage == null)
            return;

        if (stage == OrganStage.Failing && ent.Comp.HeartAttackStart == null)
        {
            ent.Comp.HeartAttackStart = now;
            _popup.PopupEntity(Loc.GetString("organ-heart-attack-start"), ent, ent, PopupType.LargeCaution);
        }

        if (ent.Comp.HeartAttackStart is not { } start)
        {
            if (stage == OrganStage.Damaged && _random.Prob(DamagedHeartArrhythmiaChance))
            {
                _jittering.DoJitter(ent, TimeSpan.FromSeconds(2), true);
                _damageable.TryChangeDamage(ent.Owner, ArrhythmiaDamage, ignoreResistances: true, interruptsDoAfters: false);
            }

            return;
        }

        if (stage == OrganStage.Healthy)
        {
            ent.Comp.HeartAttackStart = null;
            return;
        }

        var elapsed = now - start;
        if (elapsed < HeartAttackSecondStage)
        {
            _jittering.DoJitter(ent, ent.Comp.UpdateInterval, true);
            return;
        }

        var damage = elapsed < HeartAttackThirdStage || now < ent.Comp.HeartAttackSuppressedUntil
            ? HeartAttackDamage
            : HeartStoppedDamage;

        _damageable.TryChangeDamage(ent.Owner, damage, ignoreResistances: true, interruptsDoAfters: false);
    }

    private void UpdateLiver(EntityUid body, OrganFunctionsComponent comp)
    {
        if (!comp.ExpectedCategories.Contains(Liver))
        {
            if (comp.NaturalDetox)
                DetoxPoison(body, comp);

            return;
        }

        if (!_organHealth.TryGetOrgan(body, Liver, out var liver) || liver.Comp.Stage == OrganStage.Failing)
        {
            ChangePoison(body, comp.FailingLiverPoison);
            return;
        }

        if (liver.Comp.Kind == OrganKind.Organic && liver.Comp.Stage == OrganStage.Damaged)
            comp.LiverDamagedTime += comp.UpdateInterval;
        else
            comp.LiverDamagedTime = TimeSpan.Zero;

        if (comp.LiverDamagedTime >= comp.CirrhosisDelay)
        {
            ChangePoison(body, comp.CirrhosisPoison);
            _organHealth.ChangeDamage((liver.Owner, liver.Comp), comp.CirrhosisLiverDamage);
            return;
        }

        DetoxPoison(body, comp);
    }

    private void DetoxPoison(EntityUid body, OrganFunctionsComponent comp)
    {
        if (HasComp<PendingZombieComponent>(body))
            return;

        var poison = _damageable.GetAllDamage(body).DamageDict.GetValueOrDefault(PoisonType);
        if (poison <= FixedPoint2.Zero)
            return;

        var active = poison >= comp.LiverActiveDetoxThreshold && poison < comp.LiverOverwhelmedThreshold;
        ChangePoison(body, active ? -comp.LiverActiveDetox : -comp.LiverDetox);
    }

    private void UpdateKidneys(EntityUid body, OrganFunctionsComponent comp)
    {
        if (!comp.ExpectedCategories.Contains(Kidneys))
            return;

        var multiplier = GetKidneyFailure(body);
        if (multiplier <= 0f)
            return;

        var poison = CountKidneyLoad(body, comp) * comp.KidneyPoisonPerReagent * multiplier;
        if (poison > 0f)
            ChangePoison(body, Math.Min(poison, comp.KidneyMaxPoison));
    }

    private float GetKidneyFailure(EntityUid body)
    {
        if (!_organHealth.TryGetOrgan(body, Kidneys, out var kidneys) || kidneys.Comp.Stage == OrganStage.Failing)
            return 1f;

        var health = 1f - kidneys.Comp.Damage / kidneys.Comp.MaxDamage;
        return health switch
        {
            >= 0.75f => 0f,
            >= 0.5f => 0.05f,
            >= 0.25f => 0.2f,
            _ => 0.5f,
        };
    }

    private int CountKidneyLoad(EntityUid body, OrganFunctionsComponent comp)
    {
        if (!TryComp<BloodstreamComponent>(body, out var blood) || blood.BloodSolution is not { } solution)
            return 0;

        var count = 0;
        foreach (var (reagent, _) in solution.Comp.Solution.Contents)
        {
            if (comp.KidneySafeReagents.Contains(reagent.Prototype) || OverdoseLiverSystem.IsBloodReagent(blood, reagent.Prototype))
                continue;

            count++;
        }

        return count;
    }

    private void ChangePoison(EntityUid body, float amount)
    {
        _damageable.TryChangeDamage(body, Poison(amount), ignoreResistances: true, interruptsDoAfters: false);
    }

    private void UpdateStomach(EntityUid body, OrganFunctionsComponent comp)
    {
        if (!comp.ExpectedCategories.Contains(Stomach) || !_organHealth.TryGetOrgan(body, Stomach, out var stomach))
            return;

        var chance = stomach.Comp.Stage switch
        {
            OrganStage.Failing => FailingStomachVomitChance,
            OrganStage.Damaged => DamagedStomachVomitChance,
            _ => 0f,
        };

        if (chance > 0f && _random.Prob(chance))
            _vomit.Vomit(body);
    }

    private void UpdateEars(EntityUid body, OrganFunctionsComponent comp)
    {
        if (GetCategoryStage(body, comp, Ears) != OrganStage.Damaged || !_random.Prob(DamagedEarsRingingChance))
            return;

        _deafness.Deafen(body, EarsRingingSeverity);
        _popup.PopupEntity(Loc.GetString("organ-ears-ringing"), body, body, PopupType.SmallCaution);
    }

    private void UpdateLungs(EntityUid body, OrganFunctionsComponent comp)
    {
        if (!comp.ExpectedCategories.Contains(Lungs)
            || !_organHealth.TryGetOrgan(body, Lungs, out var lungs)
            || lungs.Comp.Kind != OrganKind.Organic
            || lungs.Comp.Stage < OrganStage.Damaged
            || !_random.Prob(DamagedLungsCoughChance))
            return;

        _chat.TryEmoteWithChat(body, CoughEmote, ChatTransmitRange.Normal);
    }

    private void UpdateBrain(EntityUid body, OrganFunctionsComponent comp)
    {
        if (!comp.ExpectedCategories.Contains(Brain)
            || !_organHealth.TryGetOrgan(body, Brain, out var brain)
            || brain.Comp.Kind != OrganKind.Organic
            || HasComp<ZombieComponent>(body)
            || _mobState.IsIncapacitated(body))
            return;

        switch (brain.Comp.Stage)
        {
            case OrganStage.Damaged when _random.Prob(DamagedBrainSymptomChance):
                _stuttering.DoStutter(body, BrainStutterDuration, true);
                _popup.PopupEntity(Loc.GetString("organ-brain-headache"), body, body, PopupType.SmallCaution);
                break;

            case OrganStage.Failing when _random.Prob(FailingBrainSeizureChance):
                _stuttering.DoStutter(body, BrainStutterDuration, true);
                _jittering.DoJitter(body, BrainSeizureDuration, true);
                _stun.TryUpdateParalyzeDuration(body, BrainSeizureDuration);
                _popup.PopupEntity(Loc.GetString("organ-brain-seizure"), body, body, PopupType.MediumCaution);
                break;
        }
    }

    private static DamageSpecifier Asphyxiation(float amount)
    {
        return new DamageSpecifier { DamageDict = new() { { "Asphyxiation", amount } } };
    }

    private static DamageSpecifier Poison(float amount)
    {
        return new DamageSpecifier { DamageDict = new() { { "Poison", amount } } };
    }
}
