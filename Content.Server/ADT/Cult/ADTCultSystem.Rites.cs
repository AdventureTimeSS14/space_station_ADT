using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Numerics;
using Content.Server.Emp;
using Content.Server.Ghost.Roles;
using Content.Server.Ghost.Roles.Components;
using Content.Server.Light.EntitySystems;
using Content.Server.Polymorph.Systems;
using Content.Server.Silicons.Laws;
using Content.Shared.ADT.Cult;
using Content.Shared.ADT.Deafness;
using Content.Shared.Administration.Systems;
using Content.Shared.Chat;
using Content.Shared.Chemistry.Components;
using Content.Shared.Clumsy.Components;
using Content.Shared.Cuffs;
using Content.Shared.Cuffs.Components;
using Content.Shared.Database;
using Content.Shared.EntityEffects;
using Content.Shared.EntityEffects.Effects;
using Content.Shared.EntityEffects.Effects.StatusEffects;
using Content.Shared.Flash;
using Content.Shared.Humanoid;
using Content.Shared.Implants;
using Content.Shared.Implants.Components;
using Content.Shared.Item;
using Content.Shared.Light.Components;
using Content.Shared.Mind;
using Content.Shared.Mindshield.Components;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Content.Shared.Power.Components;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.Speech.Components;
using Content.Shared.Speech.Muting;
using Content.Shared.Stacks;
using Content.Shared.Station;
using Content.Shared.Tag;
using Content.Shared.Whitelist;
using Robust.Shared.Audio;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Utility;

namespace Content.Server.ADT.Cult;

public sealed partial class ADTCultSystem
{
    [Dependency] private EmpSystem _emp = default!;
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
    [Dependency] private GhostRoleSystem _ghostRole = default!;
    [Dependency] private HandheldLightSystem _handheldLight = default!;
    [Dependency] private PolymorphSystem _polymorph = default!;
    [Dependency] private PoweredLightSystem _poweredLight = default!;
    [Dependency] private RejuvenateSystem _rejuvenate = default!;
    [Dependency] private SharedBatterySystem _battery = default!;
    [Dependency] private SharedCuffableSystem _cuffs = default!;
    [Dependency] private SharedEntityEffectsSystem _effects = default!;
    [Dependency] private SharedFlashSystem _flash = default!;
    [Dependency] private SharedStackSystem _stack = default!;
    [Dependency] private SharedStationSpawningSystem _stationSpawning = default!;
    [Dependency] private SharedSubdermalImplantSystem _implants = default!;
    [Dependency] private SiliconLawSystem _laws = default!;

    private static readonly int[] Banknotes = { 1, 10, 20, 50, 100, 200, 500, 1000 };
    private const string SummonPrefix = "summon:";

    public bool IsHuman([NotNullWhen(true)] EntityUid? uid)
    {
        return HasComp<HumanoidProfileComponent>(uid) && !HasComp<ADTCultHomunculusComponent>(uid);
    }

    public bool IsLivingHuman([NotNullWhen(true)] EntityUid? uid)
    {
        return IsHuman(uid) && !_mobState.IsDead(uid.Value) && !IsProtectedByFaith(uid.Value);
    }

    public bool IsDeadAnimal([NotNullWhen(true)] EntityUid? uid)
    {
        return uid != null && HasComp<MobStateComponent>(uid) && !HasComp<HumanoidProfileComponent>(uid) && _mobState.IsDead(uid.Value);
    }

    private EntityUid? GetSacrifice(ADTCultRiteArgs args)
    {
        if (args.Target is { } target)
            return target;

        foreach (var borg in _lookup.GetEntitiesInRange<BorgChassisComponent>(Transform(args.Source).Coordinates, 0.7f))
        {
            return borg;
        }

        return null;
    }

    public bool CanSacrifice(ADTCultRiteArgs args, bool anyone, out LocId? reason)
    {
        reason = "adt-cult-rite-need-target";

        if (GetSacrifice(args) is not { } target)
            return false;

        reason = "adt-cult-rite-need-human";

        if (!anyone && !HasComp<HumanoidProfileComponent>(target) && !HasComp<BorgChassisComponent>(target))
            return false;

        reason = "adt-cult-rite-homunculus";
        return !HasComp<ADTCultHomunculusComponent>(target);
    }

    private bool TryRewardTarget(Entity<ADTCultRuleComponent> cult, EntityUid victim, float favor)
    {
        if (!_mind.TryGetMind(victim, out var mindId, out _))
            return false;

        cult.Comp.SacrificedMinds.Add(mindId);

        if (cult.Comp.SacrificeTarget != mindId)
            return false;

        AdjustFavor(cult, favor);
        SendMessage(cult, Loc.GetString($"adt-cult-sacrifice-accepted-{_random.Next(1, 4)}"), size: 22);
        return true;
    }

    public bool RiteSacrifice(ADTCultRiteArgs args, ADTCultSacrificeRite rite)
    {
        if (GetSacrifice(args) is not { } victim || !TryGetCult(out var cult))
            return false;

        var hasPlayer = HasComp<ActorComponent>(victim);
        var favor = HasComp<HumanoidProfileComponent>(victim) || HasComp<BorgChassisComponent>(victim)
            ? hasPlayer ? rite.PlayerFavor : rite.BodyFavor
            : HasComp<MonkeyAccentComponent>(victim) ? rite.MonkeyFavor : rite.AnimalFavor;

        if (_mobState.IsDead(victim))
            favor *= 0.5f;

        if (!hasPlayer)
            favor *= 0.5f;

        if (IsCultist(victim) && !rite.Voluntary)
            favor *= 2;

        TryRewardTarget(cult, victim, rite.TargetFavor * args.Power);
        AdjustFavor(cult, favor * args.Power);
        _adminLog.Add(LogType.Gib, LogImpact.High, $"{ToPrettyString(args.User):user} sacrificed {ToPrettyString(victim):target} to Nar-Sie");
        _audio.PlayPvs(rite.Sound, args.Source);
        _gibbing.Gib(victim);
        return true;
    }

    public bool RiteConvert(ADTCultRiteArgs args, float favor)
    {
        if (args.Target is not { } target || !TryConvert(target) || !TryGetCult(out var cult))
            return false;

        if (TryComp<CuffableComponent>(target, out var cuffable) && _cuffs.TryGetLastCuff((target, cuffable), out var cuffs))
            _cuffs.Uncuff(target, args.User, cuffs.Value);

        AdjustFavor(cult, favor * args.Power);
        _adminLog.Add(LogType.Mind, LogImpact.High, $"{ToPrettyString(args.User):user} converted {ToPrettyString(target):target} to the cult");
        return true;
    }

    public bool RiteEmp(ADTCultRiteArgs args, ADTCultEmpRite rite)
    {
        _emp.EmpPulse(Transform(args.Source).Coordinates, Math.Min(rite.Range * args.Power, rite.MaxRange), rite.Energy, rite.Duration, args.User);
        _audio.PlayPvs(rite.Sound, args.Source);
        return true;
    }

    public bool HasTortureVictims()
    {
        return GetTortureVictims().Count > 0;
    }

    public bool RiteDrain(ADTCultRiteArgs args, ADTCultDrainRite rite)
    {
        var drained = 0f;
        foreach (var victim in GetTortureVictims())
        {
            var drain = _random.Next(rite.MinDrain, rite.MaxDrain + 1) * args.Power;
            Popup.PopupEntity(Loc.GetString("adt-cult-rite-drain-victim"), victim, victim, PopupType.LargeCaution);
            Damage(victim, drain, 0, args.User, true);
            Stun.TryUpdateParalyzeDuration(victim, rite.Paralyze);
            _audio.PlayPvs(rite.Sound, victim);
            drained += drain;
        }

        if (drained <= 0)
            return false;

        Popup.PopupEntity(Loc.GetString("adt-cult-rite-drain", ("name", args.User)), args.User, PopupType.MediumCaution);
        _damageable.HealEvenly(args.User, -1.2f * drained, "Brute");
        _damageable.HealEvenly(args.User, -drained, "Burn");

        if (_random.Prob(Math.Min(1f, drained * 0.015f)))
            _effects.TryApplyEffect(args.User, new MendFractures());

        return true;
    }

    public bool CanRaise(ADTCultRiteArgs args, out LocId? reason)
    {
        reason = "adt-cult-rite-need-corpse";

        if (!IsHuman(args.Target) || !_mobState.IsDead(args.Target.Value))
            return false;

        if (!_mind.TryGetMind(args.Target.Value, out var mindId, out _))
        {
            reason = "adt-cult-rite-no-soul";
            return false;
        }

        if (TryGetCult(out var cult) && cult.Comp.SacrificeTarget == mindId)
        {
            reason = "adt-cult-rite-raise-target";
            return false;
        }

        reason = "adt-cult-rite-need-victim";
        return HasTortureVictims();
    }

    public bool RiteRaise(ADTCultRiteArgs args, ADTCultRaiseRite rite)
    {
        if (args.Target is not { } corpse || GetTortureVictims() is not { Count: > 0 } victims || !TryGetCult(out var cult))
            return false;

        _rejuvenate.PerformRejuvenate(corpse);

        if (_mind.TryGetMind(corpse, out _, out var mind) && mind.UserId is { } user && _player.TryGetSessionById(user, out var session) && session.AttachedEntity != corpse)
            _mind.UnVisit(session);

        TryConvert(corpse);
        _audio.PlayPvs(rite.Sound, args.Source);
        Popup.PopupEntity(Loc.GetString("adt-cult-rite-raised", ("name", corpse)), corpse, PopupType.LargeCaution);

        var victim = _random.Pick(victims);
        TryRewardTarget(cult, victim, rite.TargetFavor * args.Power);
        _adminLog.Add(LogType.Gib, LogImpact.High, $"{ToPrettyString(args.User):user} raised {ToPrettyString(corpse):target} at the cost of {ToPrettyString(victim):victim}");
        _gibbing.Gib(victim);
        return true;
    }

    public bool RiteHomunculus(ADTCultRiteArgs args, ADTCultHomunculusRite rite)
    {
        for (var i = 0; i < args.Power; i++)
        {
            var rift = Spawn(rite.Prototype, Transform(args.Source).Coordinates);
            var comp = EnsureComp<ADTCultHomunculusRiftComponent>(rift);
            comp.ExpireTime = _timing.CurTime + comp.Lifetime;

            if (i == 0 && !IsFree(args.Source))
                comp.Refund = args.Rite.Favor;
        }

        return true;
    }

    private void OnHomunculusTaken(Entity<ADTCultHomunculusRiftComponent> ent, ref TakeGhostRoleEvent args)
    {
        _audio.PlayPvs(ent.Comp.Sound, Transform(ent).Coordinates);
    }

    private void UpdateHomunculi()
    {
        var query = EntityQueryEnumerator<ADTCultHomunculusRiftComponent>();
        while (query.MoveNext(out var uid, out var rift))
        {
            if (_timing.CurTime < rift.ExpireTime)
                continue;

            if (TryGetCult(out var cult) && rift.Refund > 0)
            {
                cult.Comp.Favor = Math.Min(cult.Comp.MaxFavor, cult.Comp.Favor + rift.Refund);
                SendMessage(cult, Loc.GetString("adt-cult-rite-homunculus-nobody"), size: 12);
            }

            QueueDel(uid);
        }
    }

    public List<EntityUid> GetSummonable(EntityUid user)
    {
        return GetMembers().Where(member => member != user && HasComp<HumanoidProfileComponent>(member)).ToList();
    }

    public bool RiteSummonAcolyte(ADTCultRiteArgs args)
    {
        var acolytes = GetSummonable(args.User);
        if (acolytes.Count == 0 || !TryComp<ActorComponent>(args.User, out _))
            return false;

        var data = EnsureComp<ADTCultMemberDataComponent>(args.User);
        data.SummonSource = Transform(args.Source).Coordinates;
        data.SummonCost = IsFree(args.Source) ? 0 : args.Rite.Favor;

        OpenRadial(args.User, args.User, acolytes
            .Select(member => new ADTCultRadialOption(SummonPrefix + GetNetEntity(member).Id,
                Name(member),
                new SpriteSpecifier.Rsi(new ResPath("/Textures/ADT/Cult/actions.rsi"), "eminence_teleport")))
            .ToList());
        return false;
    }

    private bool TrySummonSelected(Entity<ADTCultMemberDataComponent> ent, string id)
    {
        if (!id.StartsWith(SummonPrefix))
            return false;

        if (ent.Comp.SummonSource is not { } target || !int.TryParse(id[SummonPrefix.Length..], out var number) || !TryGetEntity(new NetEntity(number), out var member))
            return true;

        ent.Comp.SummonSource = null;

        if (!IsCultist(member.Value) || member == ent.Owner || !TryGetCult(out var cult) || !TryPay(cult, ent.Comp.SummonCost, 0, ent))
            return true;

        Popup.PopupCoordinates(Loc.GetString("adt-cult-rite-summon-away", ("name", member.Value)), Transform(member.Value).Coordinates, PopupType.MediumCaution);
        TeleportEntity(member.Value, target);

        foreach (var altar in _lookup.GetEntitiesInRange<ADTCultAltarComponent>(target, 0.5f))
        {
            if (GetAltarTarget(altar) == null)
                _buckle.TryBuckle(member.Value, null, altar, popup: false);
        }

        Popup.PopupEntity(Loc.GetString("adt-cult-rite-summon-here", ("name", member.Value)), member.Value, PopupType.MediumCaution);
        return true;
    }

    public bool CanBrainswap(ADTCultRiteArgs args, out LocId? reason)
    {
        reason = "adt-cult-rite-need-human";
        return IsLivingHuman(args.Target) && args.Target != args.User;
    }

    public bool RiteBrainswap(ADTCultRiteArgs args, ADTCultBrainswapRite rite)
    {
        if (args.Target is not { } target)
            return false;

        RemoveMindShield(target);

        if (!IsCultist(target) && !TryConvert(target))
            return false;

        var damage = MathF.Round(_random.Next(rite.MinDamage, rite.MaxDamage + 1) / (float) args.Power);
        Damage(target, damage, 0, args.User, true);
        Damage(args.User, damage, 0, args.User, true);
        _status.TryAddStatusEffectDuration(target, rite.Effect, TimeSpan.FromSeconds(damage));
        _status.TryAddStatusEffectDuration(args.User, rite.Effect, TimeSpan.FromSeconds(damage));

        SwapMinds(args.User, target);
        _chatSystem.TrySendInGameICMessage(args.User, Loc.GetString("adt-cult-rite-brainswap-phrase"), InGameICChatType.Speak, false);
        _chatSystem.TrySendInGameICMessage(target, Loc.GetString("adt-cult-rite-brainswap-phrase"), InGameICChatType.Speak, false);
        return true;
    }

    private void SwapMinds(EntityUid user, EntityUid target)
    {
        if (!_mind.TryGetMind(user, out var userMind, out var userComp))
            return;

        var hasTarget = _mind.TryGetMind(target, out var targetMind, out var targetComp);

        if (hasTarget)
            _mind.TransferTo(targetMind, null, true, false, targetComp);

        _mind.TransferTo(userMind, target, true, false, userComp);

        if (hasTarget)
            _mind.TransferTo(targetMind, user, true, false, targetComp);

        if (!TryComp<ADTCultistComponent>(user, out var userCult) || !TryComp<ADTCultistComponent>(target, out var targetCult))
            return;

        (userCult.Leader, targetCult.Leader) = (targetCult.Leader, userCult.Leader);
        Dirty(user, userCult);
        Dirty(target, targetCult);
    }

    private void RemoveMindShield(EntityUid uid)
    {
        if (TryComp<ImplantedComponent>(uid, out var implanted))
        {
            foreach (var implant in implanted.ImplantContainer.ContainedEntities.ToList())
            {
                if (HasComp<MindShieldImplantComponent>(implant))
                    _implants.ForceRemove((uid, implanted), implant);
            }
        }

        RemComp<MindShieldComponent>(uid);
        _mindShield.RefreshMindshieldStatus(uid);
    }

    public bool CanGiveAura(ADTCultRiteArgs args, out LocId? reason)
    {
        reason = "adt-cult-rite-need-human";

        if (!IsLivingHuman(args.Target) || !HasMind(args.Target.Value))
            return false;

        reason = "adt-cult-rite-aura-exists";
        return !HasComp<ADTCultAuraComponent>(args.Target);
    }

    public bool RiteAura(ADTCultRiteArgs args, ADTCultAuraRite rite)
    {
        if (args.Target is not { } target || !TryGetCult(out var cult))
            return false;

        Damage(args.User, 20, 10, args.User);
        Damage(target, 10, 20, args.User);

        var time = MathF.Sqrt(GetAspectDiff(cult, args.Rite, rite.TimeAspect) + 1);
        var aura = EnsureComp<ADTCultAuraComponent>(target);
        aura.MaxHealth = rite.Health * MathF.Sqrt(GetAspectDiff(cult, args.Rite, rite.HealthAspect) + 1);
        aura.Health = aura.MaxHealth;
        aura.ReactivationTime = rite.Reactivation / time;
        aura.RechargeTime = rite.Recharge / time;
        Dirty(target, aura);
        return true;
    }

    public List<Entity<ItemComponent>> GetAltarItems(ADTCultRiteArgs args, EntityWhitelist? whitelist, float range = 0.7f)
    {
        return _lookup.GetEntitiesInRange<ItemComponent>(Transform(args.Source).Coordinates, range, LookupFlags.Uncontained)
            .Where(item => item.Owner != args.Source
                && !Transform(item).Anchored
                && !HasMind(item)
                && (whitelist == null ? !HasComp<ADTCultTomeComponent>(item) : _whitelist.IsValid(whitelist, item)))
            .ToList();
    }

    private IEnumerable<(EntityUid Item, EntProtoId Result, int Amount)> GetSwappable(ADTCultRiteArgs args, ADTCultSwapItemsRite rite)
    {
        foreach (var item in _lookup.GetEntitiesInRange<ItemComponent>(Transform(args.Source).Coordinates, rite.Range, LookupFlags.Uncontained))
        {
            if (MetaData(item).EntityPrototype?.ID is not { } id || !rite.Items.TryGetValue(id, out var result))
                continue;

            var amount = 1;

            if (rite.Money && TryComp<StackComponent>(item, out var stack))
            {
                amount = Banknotes.FirstOrDefault(note => note > stack.Count);
                if (amount == 0)
                    continue;
            }

            yield return (item, result, amount);
        }
    }

    public bool HasSwappable(ADTCultRiteArgs args, ADTCultSwapItemsRite rite)
    {
        return GetSwappable(args, rite).Any();
    }

    public bool RiteSwap(ADTCultRiteArgs args, ADTCultSwapItemsRite rite)
    {
        var swapped = false;
        foreach (var (item, result, amount) in GetSwappable(args, rite).ToList())
        {
            var coordinates = Transform(item).Coordinates;
            var copies = rite.MultiplyByPower ? args.Power : 1;
            QueueDel(item);
            swapped = true;

            for (var i = 0; i < copies; i++)
            {
                var spawned = Spawn(result, coordinates);
                if (rite.Money && TryComp<StackComponent>(spawned, out var stack))
                    _stack.SetCount((spawned, stack), amount);
            }
        }

        return swapped;
    }

    public void RiteSpawnStep(ADTCultRiteArgs args, ADTCultSpawnRite rite)
    {
        if (rite.StepChance > 0 && _random.Prob(rite.StepChance))
            Spawn(_random.Pick(rite.Prototypes), Transform(args.Source).Coordinates.Offset(_random.NextVector2(0.8f)));
    }

    public bool RiteSpawn(ADTCultRiteArgs args, ADTCultSpawnRite rite)
    {
        var coordinates = Transform(args.Source).Coordinates;
        var amount = rite.Amount + (rite.MaxExtra > 0 ? _random.Next(rite.MinExtra, rite.MaxExtra + 1) * args.Power : args.Power - 1);

        if (rite.Sacrifice != null)
        {
            var items = GetAltarItems(args, rite.Sacrifice);
            if (items.Count == 0)
                return false;

            amount = items.Count;

            foreach (var item in items)
            {
                QueueDel(item);
            }
        }

        for (var i = 0; i < amount; i++)
        {
            SpawnRiteItem(args, rite, coordinates);

            if (rite.DoubleChance > 0 && _random.Prob(rite.DoubleChance))
                SpawnRiteItem(args, rite, coordinates);
        }

        if (rite.Flash)
            FlashHeretics(args.Source);

        if (rite.Sound != null)
            _audio.PlayPvs(rite.Sound, coordinates);

        SpawnSparks(coordinates);
        return true;
    }

    private void SpawnRiteItem(ADTCultRiteArgs args, ADTCultSpawnRite rite, EntityCoordinates coordinates)
    {
        var proto = rite.Rare is { } rare && _random.Prob(rite.RareChance) ? rare : _random.Pick(rite.Prototypes);
        var spawned = Spawn(proto, coordinates.Offset(_random.NextVector2(0.3f)));

        if (!HasComp<ItemComponent>(spawned) && !HasComp<MobStateComponent>(spawned))
            _transform.SetCoordinates(spawned, Transform(args.User).Coordinates);

        if (rite.GhostRoleName is not { } name)
            return;

        EnsureComp<ADTCultServantComponent>(spawned);
        var role = EnsureComp<GhostRoleComponent>(spawned);
        role.RoleName = name;
        role.RoleDescription = rite.GhostRoleDescription ?? string.Empty;
        role.RoleRules = Loc.GetString("ghost-role-information-familiar-rules");
        EnsureComp<GhostTakeoverAvailableComponent>(spawned);
        _ghostRole.RegisterGhostRole((spawned, role));
    }

    private void FlashHeretics(EntityUid source)
    {
        foreach (var heretic in GetHeretics(source, 7f))
        {
            _flash.Flash(heretic, null, source, TimeSpan.FromSeconds(3), 0.8f, false);
        }
    }

    public bool RiteAffliction(ADTCultRiteArgs args, ADTCultAfflictionRite rite)
    {
        var heretics = GetHeretics(args.Source, rite.Range);
        if (heretics.Count == 0)
            return false;

        var seconds = rite.Kind == ADTCultAfflictionKind.Stun
            ? rite.TotalSeconds / heretics.Count * MathF.Round(MathF.Sqrt(args.Power))
            : Math.Clamp(rite.TotalSeconds / heretics.Count, Math.Min(rite.MinSeconds * args.Power, rite.MaxSeconds), rite.MaxSeconds);
        var duration = TimeSpan.FromSeconds(seconds);

        foreach (var heretic in heretics)
        {
            foreach (var (effect, multiplier) in rite.Effects)
            {
                _status.TryAddStatusEffectDuration(heretic, effect, duration * multiplier);
            }

            if (rite.PermanentChance > 0 && HasComp<HumanoidProfileComponent>(heretic) && _random.Prob(rite.PermanentChance))
                EntityManager.AddComponents(heretic, rite.Permanent, false);

            if (rite.VictimSound != null)
                _audio.PlayGlobal(rite.VictimSound, heretic);

            switch (rite.Kind)
            {
                case ADTCultAfflictionKind.Blind:
                    Popup.PopupEntity(Loc.GetString("adt-cult-rite-blind"), heretic, heretic, PopupType.LargeCaution);
                    break;
                case ADTCultAfflictionKind.Deaf:
                    Deafen(heretic, seconds);
                    Popup.PopupEntity(Loc.GetString("adt-cult-rite-deaf"), heretic, heretic, PopupType.LargeCaution);
                    break;
                case ADTCultAfflictionKind.Stun:
                    Stun.TryUpdateParalyzeDuration(heretic, duration * 0.8f);
                    Popup.PopupEntity(Loc.GetString("adt-cult-rite-stun"), heretic, heretic, PopupType.LargeCaution);
                    break;
            }
        }

        return true;
    }

    private void Deafen(EntityUid uid, float seconds)
    {
        var deafened = EnsureComp<ADTDeafenedComponent>(uid);
        deafened.Severity += seconds * deafened.DecayPerSecond;
        Dirty(uid, deafened);
    }

    public void RitePrayerStep(float favor)
    {
        if (!TryGetCult(out var cult))
            return;

        AdjustFavor(cult, favor + cult.Comp.PrayerBonus);
        cult.Comp.PrayerBonus = Math.Min(cult.Comp.PrayerBonus + 0.1f, 20f);
    }

    public bool RitePrayer(ADTCultRiteArgs args, ADTCultPrayerRite rite)
    {
        foreach (var mob in _lookup.GetEntitiesInRange<MobStateComponent>(Transform(args.Source).Coordinates, rite.Range))
        {
            _damageable.TryChangeDamage(mob.Owner, rite.Healing * args.Power, true, false);
        }

        if (TryGetCult(out var cult))
            cult.Comp.PrayerBonus = Math.Min(cult.Comp.PrayerBonus + 2f, 20f);

        return true;
    }

    public bool RitePlaySound(ADTCultRiteArgs args, SoundSpecifier sound, bool global, float volume = 0f)
    {
        if (global)
            _audio.PlayGlobal(sound, Filter.Broadcast(), true);
        else
            _audio.PlayPvs(sound, args.Source, sound.Params.AddVolume(volume));

        return true;
    }

    public bool RiteAnimation(ADTCultRiteArgs args, ComponentRegistry components)
    {
        var items = GetAltarItems(args, null);
        if (items.Count == 0)
            return false;

        foreach (var item in items)
        {
            EntityManager.AddComponents(item, components);
            EnsureComp<ADTCultistComponent>(item);
            SpawnSparks(Transform(item).Coordinates);
        }

        return true;
    }

    public bool RiteSpook(ADTCultRiteArgs args, ADTCultSpookRite rite)
    {
        _audio.PlayPvs(rite.Sound, args.Source);
        var coordinates = Transform(args.Source).Coordinates;

        foreach (var mob in _lookup.GetEntitiesInRange<HumanoidProfileComponent>(coordinates, rite.Range))
        {
            _jittering.DoJitter(mob, rite.Duration, true);

            if (IsCultist(mob))
                continue;

            _status.TryAddStatusEffectDuration(mob, rite.Effect, rite.Duration * args.Power);
            _schizophrenia.AddOrAdjustHallucinations(mob, rite.Hallucinations, (float) rite.Duration.TotalSeconds * args.Power, StatusEffectMetabolismType.Update);
        }

        foreach (var light in _lookup.GetEntitiesInRange<PoweredLightComponent>(coordinates, rite.Range))
        {
            _poweredLight.TryDestroyBulb(light, light.Comp);
        }

        foreach (var light in _lookup.GetEntitiesInRange<HandheldLightComponent>(coordinates, rite.Range, LookupFlags.All))
        {
            _handheldLight.TurnOff(light, false);
        }

        return true;
    }

    public bool RiteIlluminate(ADTCultRiteArgs args, ADTCultIlluminateRite rite)
    {
        foreach (var light in _lookup.GetEntitiesInRange<HandheldLightComponent>(Transform(args.Source).Coordinates, rite.Range, LookupFlags.All))
        {
            _handheldLight.TurnOn(args.User, light);
        }

        SpawnAttachedTo(rite.Prototype, new EntityCoordinates(args.User, Vector2.Zero));
        return true;
    }

    public bool RiteRejuvenate(ADTCultRiteArgs args)
    {
        if (args.Target is not { } target)
            return false;

        _rejuvenate.PerformRejuvenate(target);
        return true;
    }

    public bool RiteSynth(ADTCultRiteArgs args, ADTCultSynthRite rite)
    {
        if (args.Target is not { } target)
            return false;

        var borg = Spawn(rite.Prototype, Transform(args.Source).Coordinates);
        _laws.SetLaws(rite.Lawset, borg);

        if (_mind.TryGetMind(target, out var mindId, out var mind))
            _mind.TransferTo(mindId, borg, true, false, mind);

        MakeCultist(borg);
        _gibbing.Gib(target);
        return true;
    }

    public bool RiteClown(ADTCultRiteArgs args, ADTCultClownRite rite)
    {
        if (args.Target is not { } target)
            return false;

        foreach (var slot in rite.Slots)
        {
            _inventory.TryUnequip(target, slot, true, true);
        }

        _stationSpawning.EquipStartingGear(target, rite.Gear);
        _status.TrySetStatusEffectDuration(target, rite.Effect, null);
        TryConvert(target);
        return true;
    }

    public bool RiteCharge(ADTCultRiteArgs args, float range)
    {
        foreach (var battery in _lookup.GetEntitiesInRange<BatteryComponent>(Transform(args.Source).Coordinates, range, LookupFlags.All))
        {
            if (HasComp<ItemComponent>(battery) || HasComp<BorgChassisComponent>(battery))
                _battery.SetCharge(battery.AsNullable(), battery.Comp.MaxCharge);
        }

        return true;
    }

    public Entity<ADTCultRuneComponent>? FindBeacon()
    {
        if (!TryGetCult(out var cult))
            return null;

        foreach (var uid in cult.Comp.Runes)
        {
            if (TryComp<ADTCultRuneComponent>(uid, out var rune) && rune.Kind == ADTCultRuneKind.Beacon)
                return (uid, rune);
        }

        return null;
    }

    public bool RitePortal(EntProtoId proto)
    {
        if (FindBeacon() is not { } beacon)
            return false;

        Spawn(proto, Transform(beacon).Coordinates);
        QueueDel(beacon);
        return true;
    }

    public bool RiteSkeleton(ADTCultRiteArgs args, ADTCultSkeletonRite rite)
    {
        if (args.Target is not { } target)
            return false;

        if (!IsCultist(target) && (IsProtectedByFaith(target) || !_mobState.IsDead(target) && !CanConvert(target, out _)))
            return false;

        var coordinates = Transform(args.Source).Coordinates;
        _smoke.StartSmoke(Spawn(rite.Smoke, coordinates), new Solution("Blood", 1), 5, 5);
        _buckle.TryUnbuckle(target, target, popup: false);
        _rejuvenate.PerformRejuvenate(target);

        if (_polymorph.PolymorphEntity(target, rite.Polymorph) is not { } skeleton)
            return false;

        MakeCultist(skeleton, greet: false);
        return true;
    }
}
