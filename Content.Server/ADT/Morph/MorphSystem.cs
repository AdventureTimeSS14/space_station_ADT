using System.Linq;
using System.Numerics;
using Content.Server.Body.Components;
using Content.Server.Chat.Systems;
using Content.Server.Humanoid;
using Content.Server.Stunnable;
using Content.Shared.ActionBlocker;
using Content.Shared.Actions;
using Content.Shared.ADT.Chat;
using Content.Shared.ADT.Morph;
using Content.Shared.Body.Events;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.Hands.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Humanoid;
using Content.Shared.Interaction;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Events;
using Content.Shared.Gibbing;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Polymorph.Components;
using Content.Shared.Polymorph.Systems;
using Content.Shared.Popups;
using Content.Shared.Standing;
using Content.Shared.Tools.Components;
using Content.Shared.Tools.Systems;
using Content.Shared.Weapons.Melee.Events;
using Content.Shared.Whitelist;
using Robust.Server.GameObjects;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Content.Shared.Body;

namespace Content.Server.ADT.Morph;

public sealed class MorphSystem : SharedMorphSystem
{
    [Dependency] private ActionBlockerSystem _actionBlocker = default!;
    [Dependency] private ChatSystem _chatSystem = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedChameleonProjectorSystem _chameleon = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SatiationSystem _satiation = default!;
    [Dependency] private SharedAudioSystem _audioSystem = default!;
    [Dependency] private SharedDoAfterSystem _doAfterSystem = default!;
    [Dependency] private SharedPopupSystem _popupSystem = default!;
    [Dependency] private EntityWhitelistSystem _whitelistSystem = default!;
    [Dependency] private MobThresholdSystem _threshold = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;
    [Dependency] private StunSystem _stun = default!;
    [Dependency] private WeldableSystem _weldable = default!;
    [Dependency] private StandingStateSystem _standing = default!;
    [Dependency] private TransformSystem _transform = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    private static readonly ProtoId<DamageGroupPrototype> BruteDamageGroup = "Brute";
    private static readonly ProtoId<DamageGroupPrototype> BurnDamageGroup = "Burn";
    public override void Initialize()
    {
        SubscribeLocalEvent<MorphComponent, AttackedEvent>(OnAttacked);
        SubscribeLocalEvent<MorphComponent, MeleeHitEvent>(OnAttack);

        SubscribeLocalEvent<MorphComponent, MapInitEvent>(OnInit);
        SubscribeLocalEvent<MorphComponent, ComponentStartup>(OnComponentStartup);
        SubscribeLocalEvent<MorphComponent, BeingGibbedEvent>(OnDestroy);
        SubscribeLocalEvent<MorphComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<MorphComponent, InteractHandEvent>(OnInteract);

        SubscribeLocalEvent<MorphComponent, MorphOpenRadialMenuEvent>(OnMimicryRadialMenu);
        SubscribeLocalEvent<MorphComponent, EventMimicryActivate>(OnMimicryActivate);
        SubscribeLocalEvent<MorphComponent, MorphDevourActionEvent>(OnDevourAction);
        SubscribeLocalEvent<MorphComponent, MorphReproduceActionEvent>(OnReproduceAction);
        SubscribeLocalEvent<MorphComponent, MorphMimicryRememberActionEvent>(OnMimicryRememberAction);
        SubscribeLocalEvent<MorphComponent, MorphVentOpenActionEvent>(OnOpenVentAction);

        SubscribeLocalEvent<MorphAmbushComponent, MeleeHitEvent>(OnAmbushAttack);
        SubscribeLocalEvent<MorphAmbushComponent, UndisguisedEvent>(OnAmbusInteract);
        SubscribeLocalEvent<MorphComponent, MorphAmbushActionEvent>(OnAmbushAction);
        SubscribeLocalEvent<MorphAmbushComponent, UpdateCanMoveEvent>(OnCanMoveEvent);
        SubscribeLocalEvent<MorphAmbushComponent, ComponentShutdown>(OnAmbushShutdown);

        SubscribeLocalEvent<MorphComponent, MorphDevourDoAfterEvent>(OnDoDevourAfter);
    }

    private void OnDestroy(EntityUid uid, MorphComponent component, ref BeingGibbedEvent args)
    {
        if (component.Container != null)
        {
            var coords = Transform(uid).Coordinates;
            _container.EmptyContainer(component.Container, force: true, destination: coords);
        }

        component.ContainedCreatures.Clear();
    }

    private void OnComponentStartup(EntityUid uid, MorphComponent component, ComponentStartup args)
    {
        component.Container = _container.EnsureContainer<Container>(uid, component.ContainerId);
    }

    private void OnInit(EntityUid uid, MorphComponent component, MapInitEvent args)
    {
        _actions.AddAction(uid, ref component.DevourActionEntity, component.DevourAction);
        _actions.AddAction(uid, ref component.MemoryActionEntity, component.MemoryAction);
        _actions.AddAction(uid, ref component.ReplicationActionEntity, component.ReplicationAction);
        _actions.AddAction(uid, ref component.MimicryActionEntity, component.MimicryAction);
        _actions.AddAction(uid, ref component.AmbushActionEntity, component.AmbushAction);
        _actions.AddAction(uid, ref component.VentOpenActionEntity, component.VentOpenAction);
    }
    private void OnAttacked(Entity<MorphComponent> ent, ref AttackedEvent args)
    {
        if (!TryComp<SatiationComponent>(ent, out var hunger))
            return;
        if (args.User == args.Used)
        {
            _damageable.TryChangeDamage(args.User, ent.Comp.DamageOnTouch);
            _satiation.ModifyValue((ent.Owner, hunger), SatiationSystem.Hunger, ent.Comp.EatWeaponHungerReq);
        }
        else if (_random.Prob(ent.Comp.EatWeaponChanceOnHited) && (_satiation.GetValueOrNull((ent.Owner, hunger), SatiationSystem.Hunger) ?? 0f) >= ent.Comp.EatWeaponHungerReq)
        {
            _container.Insert(args.Used, ent.Comp.Container);
            _audioSystem.PlayPvs(ent.Comp.SoundDevour, ent);
            _satiation.ModifyValue((ent.Owner, hunger), SatiationSystem.Hunger, -ent.Comp.EatWeaponHungerReq);
        }
    }
    private void OnAttack(Entity<MorphComponent> ent, ref MeleeHitEvent args)
    {
        _chameleon.TryReveal(ent.Owner);
        if (args.HitEntities.Count == 0)
            return;
        if (!TryComp<HandsComponent>(args.HitEntities.First(), out var hands))
            return;
        if (!TryComp<SatiationComponent>(ent, out var hunger))
            return;
        if (_hands.TryGetActiveItem((args.HitEntities.First(), hands), out var item) && _random.Prob(ent.Comp.EatWeaponChanceOnHit))
        {
            _container.Insert(item.Value, ent.Comp.Container);
            _audioSystem.PlayPvs(ent.Comp.SoundDevour, ent);
            _satiation.ModifyValue((ent.Owner, hunger), SatiationSystem.Hunger, -ent.Comp.EatWeaponHungerReq);
        }
    }

    private void OnInteract(Entity<MorphComponent> ent, ref InteractHandEvent args)
    {
        _chameleon.TryReveal(ent.Owner);
    }

    private void OnOpenVentAction(EntityUid uid, MorphComponent comp, MorphVentOpenActionEvent args)
    {
        if (!TryComp<SatiationComponent>(uid, out var hunger))
            return;
        if (_container.IsEntityInContainer(uid))
            return;
        if (comp.OpenVentFoodReq > (_satiation.GetValueOrNull((uid, hunger), SatiationSystem.Hunger) ?? 0f))
            return;
        if (!TryComp<WeldableComponent>(args.Target, out var weldableComponent) || !weldableComponent.IsWelded)
            return;
        _satiation.ModifyValue((uid, hunger), SatiationSystem.Hunger, -comp.OpenVentFoodReq);
        _weldable.SetWeldedState(args.Target, false, weldableComponent);
    }

    private void OnExamined(EntityUid uid, MorphComponent comp, ExaminedEvent args)
    {
        if (!TryComp<SatiationComponent>(uid, out var hunger))
            return;
        if (args.Examiner != uid)
            return;
        var hungerCount = (_satiation.GetValueOrNull((uid, hunger), SatiationSystem.Hunger) ?? 0f);
        args.PushMarkup($"[color=yellow]{Loc.GetString("comp-morph-examined-hunger", ("hunger", hungerCount))}[/color]");
    }
    private void OnMimicryActivate(EntityUid uid, MorphComponent component, EventMimicryActivate args)
    {
        if (!TryComp<ChameleonProjectorComponent>(uid, out var chamel))
            return;
        var targ = GetEntity(args.Target);
        if (targ == null)
            return;

        if (_container.IsEntityInContainer(uid))
        {
            _popupSystem.PopupCursor(Loc.GetString("morph-mimicry-container"), uid);
            return;
        }

        if (_chameleon.IsInvalid(chamel, targ.Value))
        {
            _popupSystem.PopupCursor(Loc.GetString("morph-mimicry-invalid"), uid);
            return;
        }

        _popupSystem.PopupCursor(Loc.GetString("morph-mimicry-success"), uid);
        MimicryNonHumanoid((uid, chamel), targ.Value);
    }
    private void OnAmbushAction(EntityUid uid, MorphComponent component, MorphAmbushActionEvent args)
    {
        if (!TryComp<ChameleonProjectorComponent>(uid, out var chamel))
            return;
        if (TryComp<MorphAmbushComponent>(uid, out var ambush))
        {
            AmbushBreak(uid);
            if (chamel.Disguised != null) AmbushBreak(chamel.Disguised.Value);
        }
        else
        {
            _popupSystem.PopupCursor(Loc.GetString("morphs-into-ambush"), uid);
            EnsureComp<MorphAmbushComponent>(uid);
            if (TryComp<ChameleonDisguisedComponent>(uid, out var disgui))
                EnsureComp<MorphAmbushComponent>(disgui.Disguise);
            _actionBlocker.UpdateCanMove(uid);
        }
    }
    private void OnCanMoveEvent(EntityUid uid, MorphAmbushComponent component, UpdateCanMoveEvent args)
    {
        if (component.LifeStage > ComponentLifeStage.Running)
            return;

        args.Cancel();
    }
    private void OnAmbushShutdown(EntityUid uid, MorphAmbushComponent component, ComponentShutdown args)
    {
        _actionBlocker.UpdateCanMove(uid);
    }
    private void OnAmbushAttack(Entity<MorphAmbushComponent> ent, ref MeleeHitEvent args)
    {
        foreach (var hit in args.HitEntities)
        {
            _stun.TryKnockdown(hit, TimeSpan.FromSeconds(ent.Comp.StunTimeInteract), false);
        }
        AmbushBreak(ent);
    }
    public void AmbushBreak(EntityUid uid)
    {
        _popupSystem.PopupCursor(Loc.GetString("morphs-out-of-ambush"), uid);
        RemCompDeferred<MorphAmbushComponent>(uid);
        if (TryComp<MorphComponent>(uid, out var morph))
        {
            _chameleon.TryReveal(uid);
            _actions.StartUseDelay(morph.AmbushActionEntity);
        }
        if (TryComp<ChameleonProjectorComponent>(uid, out var chamel) && chamel.Disguised != null)
            RemCompDeferred<MorphAmbushComponent>(chamel.Disguised.Value);
    }
    private void OnAmbusInteract(EntityUid uid, MorphAmbushComponent component, UndisguisedEvent args)
    {
        if (args.User == null)
            return;
        _stun.TryUpdateStunDuration(args.User.Value, TimeSpan.FromSeconds(component.StunTimeInteract)); //при интеракции станим, при ударе морфом клокдауним
        _damageable.TryChangeDamage(args.User.Value, component.DamageOnTouch);
        AmbushBreak(uid);
    }
    private void OnMimicryRadialMenu(EntityUid uid, MorphComponent component, MorphOpenRadialMenuEvent args)
    {
        // Инциализируем контейнер мимикрии
        component.MimicryContainer = _container.EnsureContainer<Container>(uid, component.MimicryContainerId);

        if (!TryComp<UserInterfaceComponent>(uid, out var uic))
            return;
        _ui.OpenUi((uid, uic), MimicryKey.Key, uid);
        _chameleon.TryReveal(uid);
    }
    private void OnMimicryRememberAction(EntityUid uid, MorphComponent component, MorphMimicryRememberActionEvent args)
    {
        if (!TryComp<ChameleonProjectorComponent>(uid, out var chamel))
            return;
        //отвечает за запоминание энтити для мимикрии.
        //гуманоидов запоминает отдельно т.к. их невозможно показать путём хамелеона
        //короче мне лень эту хреноетнь выписывать. Кто будет её чинить - мои соболезнования вам
        if (TryComp<HumanoidProfileComponent>(args.Target, out var humanoid))
        {
            //короче мне лень эту хреноетнь выписывать. Кто будет её чинить - мои соболезнования вам
            //TODO: сделать морфабильность гуманоидов. Этот метод работает, но на 50%. Он спавнит зуманоида и устанавливает ему вид, но не может прицепить его
            //вероятно, беды в прототипах
            // var transform = Transform(uid);
            // var target = SpawnAttachedTo("MorphHumanoidDummy", transform.Coordinates);
            // if (!TryComp<HumanoidAppearanceComponent>(target, out var targethumanoid))
            //     return;
            // component.ApperanceList.Add(humanoid);
            // if (component.ApperanceList.Count() > 5) component.ApperanceList.RemoveAt(0);
            // _humanoid.SetAppearance(component.ApperanceList[0], targethumanoid);
        }
        else
        {
            if (_chameleon.IsInvalid(chamel, args.Target))
            {
                _popupSystem.PopupCursor(Loc.GetString("morph-unable-to-remember"), uid);
                return;
            }
            if (component.MemoryObjects.Count() > 5) { component.MemoryObjects.RemoveAt(0); }
            component.MemoryObjects.Add(args.Target);
        }
        Dirty(uid, component);
    }
    //сюда надо перенести части из метода выше, а пока этот метод в комментах
    // public void MimicryHumanoid(EntityUid morph, EntityUid humanoid, HumanoidAppearanceComponent apperance)
    // {

    // }
    public void MimicryNonHumanoid(Entity<ChameleonProjectorComponent> morph, EntityUid toChameleon)
    {
        if (!Exists(toChameleon) || Deleted(toChameleon))
            return;
        _chameleon.Disguise(morph, morph, toChameleon);
    }
    private void OnDevourAction(EntityUid uid, MorphComponent component, MorphDevourActionEvent args)
    {
        //делаю отдельный код т.к. уже готовая система дракона совсем не подходити
        if (_whitelistSystem.IsWhitelistFailOrNull(component.DevourWhitelist, args.Target))
            return;
        if (args.Handled)
            return;
        args.Handled = true;
        var target = args.Target;
        AmbushBreak(uid);
        if (TryComp(target, out MobStateComponent? targetState))
        {
            switch (targetState.CurrentState)
            {
                case MobState.SoftCritical:
                case MobState.Critical:
                    _popupSystem.PopupClient(Loc.GetString("devour-action-popup-message-fail-target-alive"), uid, uid);
                    break;
                case MobState.Dead:

                    _doAfterSystem.TryStartDoAfter(new DoAfterArgs(EntityManager, uid, component.DevourTime, new MorphDevourDoAfterEvent(), uid, target: target, used: uid)
                    {
                        BreakOnMove = true,
                    });
                    break;
                default:
                    _popupSystem.PopupClient(Loc.GetString("devour-action-popup-message-fail-target-alive"), uid, uid);
                    break;
            }

            return;
        }

        _popupSystem.PopupClient(Loc.GetString("devour-action-popup-message-structure"), uid, uid);

        _doAfterSystem.TryStartDoAfter(new DoAfterArgs(EntityManager, uid, component.DevourTime / 2, new MorphDevourDoAfterEvent(), uid, target: target, used: uid)
        {
            BreakOnMove = true,
        });
    }
    private void OnReproduceAction(EntityUid uid, MorphComponent component, MorphReproduceActionEvent args)
    {
        if (!TryComp<SatiationComponent>(uid, out var hunger))
            return;
        if ((_satiation.GetValueOrNull((uid, hunger), SatiationSystem.Hunger) ?? 0f) >= component.ReplicationFoodReq)
        {
            Spawn(component.MorphSpawnProto, Transform(uid).Coordinates);
            _satiation.ModifyValue((uid, hunger), SatiationSystem.Hunger, -component.ReplicationFoodReq);

            var morphList = new List<EntityUid>();
            var morphs = AllEntityQuery<MorphComponent, MobStateComponent>();
            while (morphs.MoveNext(out var ent, out _, out _))
                morphList.Add(ent);

            if (morphList.Count() == component.DetectableCount) //чтобы не спамило на всякий
            {
                _chatSystem.DispatchFilteredAnnouncement(Filter.Broadcast(), Loc.GetString("morphs-announcement"), playSound: false, colorOverride: Color.Gold,
                    announcementStyle: AnnouncementStyle.Priority,
                    announcementTitle: Loc.GetString("adt-announcement-subtitle-highest-threat"));
                _audioSystem.PlayGlobal(component.SoundReplication, Filter.Broadcast(), true);
            }
            _actions.StartUseDelay(component.ReplicationActionEntity);
        }
    }
    private void OnDoDevourAfter(EntityUid uid, MorphComponent component, MorphDevourDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || args.Target == null)
            return;
        if (!TryComp<SatiationComponent>(uid, out var hunger))
            return;
        if (!HasComp<MobThresholdsComponent>(args.Target) || !_threshold.TryGetDeadThreshold(args.Target.Value, out var health))
        {
            //ЭТО ОТВЕЧАЕТ ЗА КУШАНИЕ ПРЕДМЕТОВ. НЕ ПЕРЕПУТАТЬ.
            health = -component.EatWeaponHungerReq;
            _satiation.ModifyValue((uid, hunger), SatiationSystem.Hunger, (float)health.Value);
            _audioSystem.PlayPvs(component.SoundDevour, uid);
            _container.Insert(args.Target.Value, component.Container);
            component.ContainedCreatures.Add(args.Target.Value);
            return;
        }
        if (!_mobState.IsDead(args.Target.Value))
            return;
        if (health == null)
            return;
        if (!HasComp<HumanoidProfileComponent>(args.Args.Target))
            health /= 2;
        var damage_brute = new DamageSpecifier(_proto.Index(BruteDamageGroup), -health.Value / 2);
        var damage_burn = new DamageSpecifier(_proto.Index(BurnDamageGroup), -health.Value / 2);
        _damageable.TryChangeDamage(uid, damage_brute);
        _damageable.TryChangeDamage(uid, damage_burn);
        _satiation.ModifyValue((uid, hunger), SatiationSystem.Hunger, (float)health.Value / 3.5f);
        _audioSystem.PlayPvs(component.SoundDevour, uid);
        _container.Insert(args.Target.Value, component.Container);
        component.ContainedCreatures.Add(args.Target.Value);
    }
}
