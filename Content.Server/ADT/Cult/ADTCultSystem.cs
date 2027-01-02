using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Server.Antag;
using Content.Server.Chat.Managers;
using Content.Server.GameTicking;
using Content.Server.Mind;
using Content.Server.Objectives;
using Content.Shared.Actions;
using Content.Shared.ADT.Areas;
using Content.Shared.ADT.Chaplain.Components;
using Content.Shared.ADT.Cult;
using Content.Shared.ADT.Language;
using Content.Shared.Antag;
using Content.Shared.Body;
using Content.Shared.Body.Components;
using Content.Shared.Chat;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Examine;
using Content.Shared.Eye;
using Content.Shared.Ghost.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Humanoid;
using Content.Shared.Inventory;
using Content.Shared.Maps;
using Content.Shared.Mind;
using Content.Shared.Mindshield;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.NPC.Systems;
using Content.Shared.Popups;
using Content.Shared.Roles;
using Content.Shared.Storage.EntitySystems;
using Robust.Server.Player;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Server.ADT.Cult;

public sealed partial class ADTCultSystem : SharedADTCultSystem
{
    [Dependency] private AntagSelectionSystem _antag = default!;
    [Dependency] private AreaSystem _areas = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private ExamineSystemShared _examine = default!;
    [Dependency] private GameTicker _ticker = default!;
    [Dependency] private IChatManager _chat = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private MindShieldSystem _mindShield = default!;
    [Dependency] private MindSystem _mind = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private NpcFactionSystem _faction = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedEyeSystem _eye = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedLanguageSystem _language = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedRoleSystem _role = default!;
    [Dependency] private SharedStorageSystem _storage = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedVisualBodySystem _visualBody = default!;
    [Dependency] private TurfSystem _turf = default!;

    private static readonly EntProtoId EmptyRule = "ADTCultEmptyRule";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTCultistComponent, ComponentShutdown>(OnCultistShutdown);
        SubscribeLocalEvent<ADTCultistComponent, GetVisMaskEvent>(OnGetVisMask);
        SubscribeLocalEvent<ADTCultistComponent, MobStateChangedEvent>(OnCultistMobState);

        InitializeAltar();
        InitializeCapture();
        InitializeChaplain();
        InitializeConstructs();
        InitializeEminence();
        InitializeHeaven();
        InitializeItems();
        InitializeNarsie();
        InitializeObjectives();
        InitializePedestals();
        InitializeRunes();
        InitializeSongs();
        InitializeStructures();
        InitializeTome();
    }

    private void OnGetVisMask(Entity<ADTCultistComponent> ent, ref GetVisMaskEvent args)
    {
        args.VisibilityMask |= (int) VisibilityFlags.Cult;
    }

    private void OnCultistMobState(Entity<ADTCultistComponent> ent, ref MobStateChangedEvent args)
    {
        if (TryGetCult(out var cult))
            UpdateStages(cult);
    }

    public bool TryGetCult(out Entity<ADTCultRuleComponent> cult)
    {
        var query = EntityQueryEnumerator<ADTCultRuleComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (TerminatingOrDeleted(uid))
                continue;

            cult = (uid, comp);
            return true;
        }

        cult = default;
        return false;
    }

    public Entity<ADTCultRuleComponent> EnsureCult()
    {
        if (TryGetCult(out var cult))
            return cult;

        var uid = _ticker.AddGameRule(EmptyRule);
        _ticker.StartGameRule(uid);
        return (uid, Comp<ADTCultRuleComponent>(uid));
    }

    public void AdjustFavor(Entity<ADTCultRuleComponent> cult, float amount)
    {
        cult.Comp.Favor = Math.Clamp(cult.Comp.Favor + amount, 0, cult.Comp.MaxFavor);

        if (amount > 0)
            AdjustPiety(cult, amount * cult.Comp.PietyRatio);
    }

    public void AdjustPiety(Entity<ADTCultRuleComponent> cult, float amount)
    {
        cult.Comp.Piety = Math.Max(0, cult.Comp.Piety + amount);
    }

    public bool CheckCosts(Entity<ADTCultRuleComponent> cult, float favor, float piety, EntityUid? user = null)
    {
        if (favor > cult.Comp.Favor)
        {
            if (user != null)
                Popup.PopupEntity(Loc.GetString("adt-cult-need-favor", ("amount", MathF.Ceiling(favor - cult.Comp.Favor))), user.Value, user.Value);

            return false;
        }

        if (piety > cult.Comp.Piety)
        {
            if (user != null)
                Popup.PopupEntity(Loc.GetString("adt-cult-need-piety", ("amount", MathF.Ceiling(piety - cult.Comp.Piety))), user.Value, user.Value);

            return false;
        }

        return true;
    }

    public bool TryPay(Entity<ADTCultRuleComponent> cult, float favor, float piety, EntityUid? user = null)
    {
        if (!CheckCosts(cult, favor, piety, user))
            return false;

        AdjustFavor(cult, -favor);
        AdjustPiety(cult, -piety);
        return true;
    }

    public bool HasTech(ADTCultTech tech)
    {
        return TryGetCult(out var cult) && cult.Comp.Techs.Contains(tech);
    }

    public void AddTech(Entity<ADTCultRuleComponent> cult, ADTCultTech tech)
    {
        if (!cult.Comp.Techs.Add(tech))
            return;

        if (tech == ADTCultTech.MoreRunes)
            cult.Comp.MaxRunes += cult.Comp.MoreRunesBonus;

        if (tech != ADTCultTech.MemorizeRune)
            return;

        var query = EntityQueryEnumerator<ADTCultistComponent>();
        while (query.MoveNext(out var uid, out _))
        {
            GrantMemorize(cult, uid);
        }
    }

    public void AddAspect(Entity<ADTCultRuleComponent> cult, ProtoId<ADTCultAspectPrototype> aspect, int power = 1)
    {
        cult.Comp.Aspects[aspect] = cult.Comp.Aspects.GetValueOrDefault(aspect) + power;
    }

    public bool Satisfies(Entity<ADTCultRuleComponent> cult, Dictionary<ProtoId<ADTCultAspectPrototype>, int> needed)
    {
        foreach (var (aspect, power) in needed)
        {
            if (cult.Comp.Aspects.GetValueOrDefault(aspect) < power)
                return false;
        }

        return true;
    }

    public int GetPower(Entity<ADTCultRuleComponent> cult, Dictionary<ProtoId<ADTCultAspectPrototype>, int> needed)
    {
        if (needed.Count == 0)
            return 1;

        var diff = 0;
        foreach (var (aspect, power) in needed)
        {
            diff += Math.Max(0, cult.Comp.Aspects.GetValueOrDefault(aspect) - power);
        }

        return (int) MathF.Round(diff / (float) needed.Count + 1f, MidpointRounding.AwayFromZero);
    }

    public int GetAspectDiff(Entity<ADTCultRuleComponent> cult, ADTCultRitePrototype rite, ProtoId<ADTCultAspectPrototype> aspect)
    {
        return Math.Max(0, cult.Comp.Aspects.GetValueOrDefault(aspect) - rite.Aspects.GetValueOrDefault(aspect));
    }

    public bool IsProtectedByFaith(EntityUid uid)
    {
        return HasComp<ChaplainComponent>(uid) || HasComp<ChaplainFollowerComponent>(uid);
    }

    public bool CanConvert(EntityUid uid, out LocId? reason)
    {
        reason = null;

        if (IsCultist(uid))
        {
            reason = "adt-cult-convert-already";
            return false;
        }

        if (!HasComp<MobStateComponent>(uid) || _mobState.IsDead(uid) || !HasComp<BloodstreamComponent>(uid))
        {
            reason = "adt-cult-convert-invalid";
            return false;
        }

        if (IsProtectedByFaith(uid))
        {
            reason = "adt-cult-convert-faith";
            return false;
        }

        _mindShield.GetMindshieldStatus(uid, out var shielded, out _);
        if (shielded)
        {
            reason = "adt-cult-convert-mindshield";
            return false;
        }

        if (TryGetCult(out var cult)
            && TryComp<ActorComponent>(uid, out var actor)
            && ProtoMan.Resolve(cult.Comp.Specifier, out var specifier)
            && _antag.IsAntagBanned(actor.PlayerSession, specifier))
        {
            reason = "adt-cult-convert-invalid";
            return false;
        }

        return true;
    }

    public bool TryConvert(EntityUid uid)
    {
        if (!CanConvert(uid, out _))
            return false;

        MakeCultist(uid);
        return true;
    }

    public void MakeCultist(EntityUid uid, bool leader = false, bool equip = false, bool greet = true)
    {
        var cult = EnsureCult();
        var comp = EnsureComp<ADTCultistComponent>(uid);
        comp.Leader |= leader;
        Dirty(uid, comp);

        var data = EnsureComp<ADTCultMemberDataComponent>(uid);

        if (HasComp<LanguageSpeakerComponent>(uid))
            _language.AddSpokenLanguage(uid, cult.Comp.Language);

        if (_faction.IsMember(uid, cult.Comp.CrewFaction))
        {
            data.RemovedCrewFaction = true;
            _faction.RemoveFaction(uid, cult.Comp.CrewFaction, false);
        }

        _faction.AddFaction(uid, cult.Comp.Faction);
        _eye.RefreshVisibilityMask(uid);

        if (_mind.TryGetMind(uid, out var mindId, out var mind))
        {
            if (!_role.MindHasRole<ADTCultistRoleComponent>(mindId))
                _role.MindAddRole(mindId, leader ? cult.Comp.LeaderMindRole : cult.Comp.MindRole, mind, true);

            cult.Comp.Minds.Add(mindId);
            EnsureObjectives(cult);

            foreach (var objective in cult.Comp.Objectives)
            {
                if (!_mind.TryFindObjective((mindId, mind), objective.Id, out _))
                    _mind.TryAddObjective(mindId, mind, objective.Id);
            }
        }

        if (cult.Comp.Techs.Contains(ADTCultTech.MemorizeRune))
            GrantMemorize(cult, uid);

        if (equip)
        {
            foreach (var item in cult.Comp.StartingItems)
            {
                var spawned = Spawn(item, Transform(uid).Coordinates);
                if (!_inventory.TryGetSlotEntity(uid, "back", out var back) || !_storage.Insert(back.Value, spawned, out _, playSound: false))
                    _hands.PickupOrDrop(uid, spawned);
            }
        }

        if (greet)
        {
            _antag.SendBriefing(uid,
                Loc.GetString(leader ? "adt-cult-greeting-leader" : "adt-cult-greeting"),
                cult.Comp.MessageColor,
                cult.Comp.GreetingSound);
        }

        if (cult.Comp.Risen)
            ShowEyes(cult, uid);

        if (cult.Comp.Ascended)
            ShowHalo(uid);

        UpdateStages(cult);
    }

    public void UpdateLeader(Entity<ADTCultRuleComponent> cult)
    {
        var candidates = new List<EntityUid>();
        var query = EntityQueryEnumerator<ADTCultistComponent, HumanoidProfileComponent, ActorComponent>();
        while (query.MoveNext(out var uid, out var cultist, out _, out _))
        {
            if (_mobState.IsDead(uid))
                continue;

            if (cultist.Leader)
            {
                cult.Comp.LeaderMissingSince = null;
                return;
            }

            candidates.Add(uid);
        }

        cult.Comp.LeaderMissingSince ??= _timing.CurTime;

        if (candidates.Count == 0 || _timing.CurTime < cult.Comp.LeaderMissingSince + cult.Comp.LeaderGrace)
            return;

        cult.Comp.LeaderMissingSince = null;
        var leader = _random.Pick(candidates);
        var comp = Comp<ADTCultistComponent>(leader);
        comp.Leader = true;
        Dirty(leader, comp);
        _antag.SendBriefing(leader, Loc.GetString("adt-cult-new-leader"), cult.Comp.MessageColor, cult.Comp.GreetingSound);
    }

    private void GrantMemorize(Entity<ADTCultRuleComponent> cult, EntityUid uid)
    {
        var data = EnsureComp<ADTCultMemberDataComponent>(uid);

        if (data.MemorizeAction != null || data.ScribeAction != null)
            return;

        _actions.AddAction(uid, ref data.MemorizeAction, cult.Comp.MemorizeAction.Id);
    }

    public bool Deconvert(EntityUid uid)
    {
        if (!HasComp<ADTCultistComponent>(uid))
            return false;

        if (TryGetCult(out var cult) && _mind.TryGetMind(uid, out var mindId, out var mind))
        {
            cult.Comp.Minds.Remove(mindId);
            _role.MindRemoveRole<ADTCultistRoleComponent>(mindId);

            for (var i = mind.Objectives.Count - 1; i >= 0; i--)
            {
                if (HasComp<ADTCultObjectiveComponent>(mind.Objectives[i]))
                    _mind.TryRemoveObjective(mindId, mind, i);
            }
        }

        RemComp<ADTCultistComponent>(uid);
        _eye.RefreshVisibilityMask(uid);

        if (TryComp<ActorComponent>(uid, out var actor))
        {
            var text = Loc.GetString("adt-cult-deconverted");
            _chat.ChatMessageToOne(ChatChannel.Server, text, text, default, false, actor.PlayerSession.Channel, Color.Gold);
        }

        return true;
    }

    private void OnCultistShutdown(Entity<ADTCultistComponent> ent, ref ComponentShutdown args)
    {
        if (TerminatingOrDeleted(ent) || !TryGetCult(out var cult))
            return;

        if (HasComp<LanguageSpeakerComponent>(ent))
            _language.RemoveLanguage(ent, cult.Comp.Language);

        _faction.RemoveFaction(ent.Owner, cult.Comp.Faction);
        RemCompDeferred<ADTCultHaloComponent>(ent);

        if (TryComp<ADTCultMemberDataComponent>(ent, out var data))
        {
            if (data.RemovedCrewFaction)
                _faction.AddFaction(ent.Owner, cult.Comp.CrewFaction);

            if (data.EyeColor is { } color)
                SetEyeColor(ent, color);

            _actions.RemoveAction(ent.Owner, data.MemorizeAction);
            _actions.RemoveAction(ent.Owner, data.ScribeAction);
            RemCompDeferred<ADTCultMemberDataComponent>(ent);
        }
    }

    public void UpdateStages(Entity<ADTCultRuleComponent> cult)
    {
        if (cult.Comp.Ascended)
            return;

        var cultists = 0;
        var others = 0;

        foreach (var session in _player.Sessions)
        {
            if (session.AttachedEntity is not { } player || !HasComp<MobStateComponent>(player) || _mobState.IsDead(player))
                continue;

            if (IsCultist(player))
                cultists++;
            else
                others++;
        }

        if (cultists == 0 || others == 0)
            return;

        var ratio = (float) cultists / others;

        if (ratio > cult.Comp.RisenRatio && !cult.Comp.Risen)
        {
            cult.Comp.Risen = true;
            _audio.PlayGlobal(cult.Comp.RisenSound, Filter.Broadcast(), true);
            SendMessage(cult, Loc.GetString("adt-cult-risen"));

            foreach (var member in GetMembers())
            {
                ShowEyes(cult, member);
            }
        }

        if (ratio <= cult.Comp.AscendedRatio)
            return;

        cult.Comp.Ascended = true;
        _audio.PlayGlobal(cult.Comp.AscendedSound, Filter.Broadcast(), true);
        SendMessage(cult, Loc.GetString("adt-cult-ascended"));

        foreach (var member in GetMembers())
        {
            ShowHalo(member);
        }
    }

    private void ShowEyes(Entity<ADTCultRuleComponent> cult, EntityUid uid)
    {
        var data = EnsureComp<ADTCultMemberDataComponent>(uid);

        if (data.EyeColor != null || !_visualBody.TryGatherMarkingsData(uid, null, out var profiles, out _, out _) || profiles.Count == 0)
            return;

        data.EyeColor = profiles.Values.First().EyeColor;
        SetEyeColor(uid, cult.Comp.EyeColor);
    }

    private void SetEyeColor(EntityUid uid, Color color)
    {
        if (!_visualBody.TryGatherMarkingsData(uid, null, out var profiles, out _, out _))
            return;

        _visualBody.ApplyProfiles(uid, profiles.ToDictionary(pair => pair.Key, pair => pair.Value with { EyeColor = color }));
    }

    private void ShowHalo(EntityUid uid)
    {
        if (EnsureComp<ADTCultHaloComponent>(uid, out var halo))
            return;

        halo.State = $"halo{_random.Next(1, 7)}";
        Dirty(uid, halo);
    }

    public List<EntityUid> GetMembers()
    {
        var members = new List<EntityUid>();
        var query = EntityQueryEnumerator<ADTCultistComponent>();
        while (query.MoveNext(out var uid, out _))
        {
            members.Add(uid);
        }

        return members;
    }

    public void SendMessage(Entity<ADTCultRuleComponent> cult, string message, SoundSpecifier? sound = null, int size = 16)
    {
        var wrapped = $"[font size={size}][bold]{FormattedMessage.EscapeText(message)}[/bold][/font]";

        foreach (var session in _player.Sessions)
        {
            if (session.AttachedEntity is not { } player || !IsCultist(player) && !HasComp<GhostComponent>(player))
                continue;

            _chat.ChatMessageToOne(ChatChannel.Server, message, wrapped, default, false, session.Channel, cult.Comp.MessageColor);

            if (sound != null)
                _audio.PlayGlobal(sound, session);
        }
    }

    public List<EntityUid> GetHeretics(EntityUid source, float range, bool ignoreHoly = true)
    {
        var heretics = new List<EntityUid>();
        foreach (var mob in _lookup.GetEntitiesInRange<MobStateComponent>(Transform(source).Coordinates, range))
        {
            if (mob.Owner == source || IsCultist(mob) || _mobState.IsDead(mob))
                continue;

            if (ignoreHoly && (IsProtectedByFaith(mob) || HasComp<HolyShieldComponent>(mob)))
                continue;

            if (!_examine.InRangeUnOccluded(source, mob, range))
                continue;

            heretics.Add(mob);
        }

        return heretics;
    }

    public List<EntityUid> GetAcolytes(EntityUid source, float range)
    {
        var acolytes = new List<EntityUid>();
        foreach (var mob in _lookup.GetEntitiesInRange<ADTCultistComponent>(Transform(source).Coordinates, range))
        {
            if (HasComp<MobStateComponent>(mob) && _mobState.IsAlive(mob))
                acolytes.Add(mob);
        }

        return acolytes;
    }

    public void Damage(EntityUid uid, float brute, float burn, EntityUid? origin = null, bool ignoreResistances = false)
    {
        var damage = new DamageSpecifier();

        if (brute != 0)
            damage.DamageDict.Add("Slash", brute);

        if (burn != 0)
            damage.DamageDict.Add("Heat", burn);

        _damageable.TryChangeDamage(uid, damage, ignoreResistances, origin: origin);
    }

    public void SpawnSparks(EntityCoordinates coordinates)
    {
        if (TryGetCult(out var cult))
            Spawn(cult.Comp.SparksEffect, coordinates);
    }

    public bool IsInHeaven(EntityUid uid)
    {
        return TryGetCult(out var cult) && cult.Comp.Heaven is { } heaven && Transform(uid).MapUid == Transform(heaven).MapUid;
    }

    protected override void PunishWielder(Entity<ADTCultWeaponComponent> ent, EntityUid user)
    {
        if (!_timing.IsFirstTimePredicted)
            return;

        Stun.TryUpdateParalyzeDuration(user, ent.Comp.Paralyze);
        Damage(user, _random.Next(8, 16), 0, ent);
        Popup.PopupEntity(Loc.GetString("adt-cult-blade-reject"), user, user, PopupType.LargeCaution);
    }
}
