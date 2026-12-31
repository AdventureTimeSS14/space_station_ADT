using System;
using System.Linq;
using System.Reflection;
using Content.Client.Chat.UI;
using Content.Client.UserInterface.Systems.Chat;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server.ADT.Silicons.Borgs;
using Content.Server.ADT.Silicons.Borgs.Components;
using Content.Server.ADT.Silicons.StationAiOverhaul;
using Content.Server.Chat.Systems;
using Content.Server.Power.Components;
using Content.Server.Silicons.Laws;
using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.ADT.Language;
using Content.Shared.ADT.CCVar;
using Content.Shared.ADT.Silicons.Borgs.Components;
using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Content.Shared.Chat;
using Content.Shared.Chat.TypingIndicator;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Body.Systems;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.HealthExaminable;
using Content.Shared.Verbs;
using Content.Shared.DoAfter;
using Content.Shared.Emag.Components;
using Content.Shared.Emag.Systems;
using Content.Shared.Examine;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Holopad;
using Content.Shared.Intellicard;
using Content.Shared.Interaction;
using Content.Shared.Movement.Components;
using Content.Shared.Power.Components;
using Content.Shared.Power.EntitySystems;
using Content.Shared.PowerCell.Components;
using Content.Shared.Silicons.Borgs;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.Silicons.Laws.Components;
using Content.Shared.Silicons.StationAi;
using Content.Shared.StationAi;
using Robust.Client.UserInterface;
using Robust.Shared.Configuration;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Spawners;
using Robust.Shared.Timing;

namespace Content.IntegrationTests.Tests.ADT;

public sealed class StationAiOverhaulEffectsTest : GameTest
{
    [SidedDependency(Side.Client)] private readonly IUserInterfaceManager _ui = null!;

    private EntityUid _core;
    private EntityUid _brain;
    private StationAiProjectsComponent _data = default!;

    private EntityCoordinates At(int x) => new(Pair.TestMap!.Grid.Owner, x + 0.5f, 0.5f);

    private void Prepare()
    {
        var map = Pair.TestMap!;
        var maps = SEntMan.System<SharedMapSystem>();
        for (var x = 1; x <= 5; x++)
            maps.SetTile(map.Grid, new Vector2i(x, 0), map.Tile.Tile);

        CreateAi(0);
    }

    private void CreateAi(int x)
    {
        _core = SSpawnAtPosition("PlayerStationAiEmpty", At(x));
        _brain = SSpawnAtPosition("StationAiBrain", At(x));
        var receiver = SEntMan.GetComponent<ApcPowerReceiverComponent>(_core);
        receiver.NeedsPower = false;
        receiver.Powered = true;
        var containers = SEntMan.System<SharedContainerSystem>();
        Assert.That(containers.Insert(_brain, containers.GetContainer(_core, StationAiCoreComponent.Container)), Is.True);
        Assert.That(SEntMan.HasComponent<StationAiHeldComponent>(_brain), Is.True);
        _data = SEntMan.EnsureComponent<StationAiProjectsComponent>(_brain);
        _data.ConnectedGrid = Pair.TestMap!.Grid.Owner;
        _data.PhysicalCpu = 4;
        _data.PhysicalRam = 20;
    }

    private AiProjectId Upgrade(AiModifier modifier) =>
        _data.Catalog.Values.Single(d => d.Modifiers.ContainsKey(modifier)).Number;

    private void Grant(params AiProjectId[] ids)
    {
        foreach (var id in ids)
        {
            var state = _data.Projects[id];
            var def = _data.Catalog[id];
            state.Researched = true;
            state.Running = def.Toggle;
            if (def.Recharge > 0 && id != AiProjectId.ChargeApc)
                state.Charges = def.MaxCharges;
            SEntMan.System<StationAiProjectsSystem>().SetNetworkProgram(_data, id, true);
        }
        _data.RebuildModifiers();
    }

    private bool Use(AiProjectId id, EntityUid? target = null)
    {
        var uid = SEntMan.GetComponent<StationAiProgramActionsComponent>(_brain).Granted[id];
        var actions = SEntMan.System<SharedActionsSystem>();
        var action = SEntMan.GetComponent<ActionComponent>(uid);
        if (target is { } entity)
        {
            var component = SEntMan.GetComponent<EntityTargetActionComponent>(uid);
            Assert.That(actions.ValidateEntityTarget(_brain, entity, (uid, component)), Is.True);
            Assert.That(actions.SetEventTarget(uid, entity), Is.True);
            var ev = actions.GetEvent(uid)!;
            actions.PerformAction(_brain, (uid, action), ev);
            return ev.Handled;
        }

        var instant = actions.GetEvent(uid)!;
        actions.PerformAction(_brain, (uid, action), instant);
        return instant.Handled;
    }

    [Test]
    public async Task InductionSharesChargeAndBorgMaintenanceRequiresAnIntactLink()
    {
        await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            Prepare();
            var battery = SEntMan.System<SharedBatterySystem>();
            var containers = SEntMan.System<SharedContainerSystem>();
            var apc = SSpawnAtPosition("APCBasic", At(1));
            var borg = SSpawnAtPosition("BorgChassisGeneric", At(2));
            var cell = SSpawnAtPosition("PowerCellHigh", At(2));
            var positronic = SSpawnAtPosition("PositronicBrain", At(2));
            var chassis = SEntMan.GetComponent<BorgChassisComponent>(borg);
            Assert.That(containers.Insert(cell, containers.GetContainer(borg, "cell_slot")), Is.True);
            Assert.That(containers.Insert(positronic, chassis.BrainContainer), Is.True);
            battery.SetCharge(cell, 0);
            battery.SetCharge(apc, 0);
            Grant(AiProjectId.ChargeBorg);
            Assert.That(Use(AiProjectId.ChargeBorg, apc), Is.False);
            Assert.That(battery.GetCharge(apc), Is.Zero);
            Assert.That(Use(AiProjectId.ChargeBorg, borg), Is.True);
            Assert.That(battery.GetChargeLevel(cell), Is.EqualTo(0.33f).Within(0.001f));
            Grant(AiProjectId.ChargeApc);
            var grants = SEntMan.GetComponent<StationAiProgramActionsComponent>(_brain).Granted;
            Assert.That(grants[AiProjectId.ChargeApc], Is.EqualTo(grants[AiProjectId.ChargeBorg]));
            Assert.That(Use(AiProjectId.ChargeApc, apc), Is.False);
            _data.Projects[AiProjectId.ChargeBorg].Charges = 1;
            battery.SetCharge(apc, SEntMan.GetComponent<BatteryComponent>(apc).MaxCharge);
            Assert.That(Use(AiProjectId.ChargeApc, apc), Is.False);
            battery.SetCharge(apc, 0);
            Assert.That(Use(AiProjectId.ChargeApc, apc), Is.True);
            Assert.That(battery.GetChargeLevel(apc), Is.EqualTo(0.33f).Within(0.001f));
            Assert.That(Use(AiProjectId.ChargeBorg, borg), Is.False);

            Grant(Upgrade(AiModifier.BorgPulse));
            Assert.That(_data.Modifier(AiModifier.ShockDuration), Is.EqualTo(0.5f));
            foreach (var (action, target, batteryUid) in new[]
                     {
                         (AiProjectId.ChargeBorg, borg, cell),
                         (AiProjectId.ChargeApc, apc, apc),
                     })
            {
                battery.SetCharge(batteryUid, 0);
                _data.Projects[AiProjectId.ChargeBorg].Charges = 1;
                Assert.That(Use(action, target), Is.True);
                Assert.That(battery.GetChargeLevel(batteryUid), Is.EqualTo(0.5f).Within(0.001f));
            }

            Grant(AiProjectId.UnlockBorg, AiProjectId.ResetBorg);
            Assert.That(Use(AiProjectId.UnlockBorg, borg), Is.False);
            Assert.That(SEntMan.System<ADTBorgShutdownSystem>().TryShutdown(borg, TimeSpan.FromSeconds(60)), Is.True);
            var link = SEntMan.GetComponent<ADTBorgAiLinkComponent>(borg);
            link.AiLinkEnabled = false;
            Assert.That(Use(AiProjectId.UnlockBorg, borg), Is.False);
            Assert.That(Use(AiProjectId.ResetBorg, borg), Is.False);
            Assert.That(SEntMan.HasComponent<ADTBorgShutdownComponent>(borg), Is.True);
            link.AiLinkEnabled = true;
            Assert.That(Use(AiProjectId.UnlockBorg, borg), Is.True);
            Assert.That(SEntMan.HasComponent<ADTBorgShutdownComponent>(borg), Is.False);
            Assert.That(Use(AiProjectId.ResetBorg, borg), Is.True);
            Assert.That(SEntMan.GetComponent<BorgSwitchableTypeComponent>(borg).SelectedBorgType, Is.Null);
            Assert.That(chassis.BrainEntity, Is.EqualTo(positronic));
            Assert.That(chassis.ModuleCount, Is.Zero);
            Assert.That(containers.GetContainer(borg, "cell_slot").ContainedEntities, Does.Contain(cell));
            Assert.That(_data.Projects[AiProjectId.ResetBorg].Charges, Is.Zero);
        });
    }

    [Test]
    public async Task LinkedBorgProgramsSurviveIonStormAndEndWhenTheLastAiDisconnects()
    {
        var map = await Pair.CreateTestMap();
        (EntityUid Brain, EntityUid Core) firstAi = default;

        void Transfer(EntityUid brain, EntityUid holder)
        {
            var slot = SComp<StationAiHolderComponent>(holder).Slot;
            Assert.That(SEntMan.System<ItemSlotsSystem>().TryInsert(holder, slot, brain, null), Is.True);
            Assert.That(slot.Item, Is.EqualTo(brain));
        }

        await Server.WaitAssertion(() =>
        {
            Prepare();
            var containers = SEntMan.System<SharedContainerSystem>();
            var effects = SEntMan.System<StationAiEffectsSystem>();
            var borgs = SEntMan.System<SharedBorgSystem>();

            (EntityUid Borg, EntityUid Brain, EntityUid Cell) AddBorg(EntityCoordinates coords)
            {
                var borg = SSpawnAtPosition("BorgChassisGeneric", coords);
                var cell = SSpawnAtPosition("PowerCellHigh", coords);
                var brain = SSpawnAtPosition("PositronicBrain", coords);
                var chassis = SEntity<BorgChassisComponent>(borg);
                Assert.That(containers.Insert(cell, containers.GetContainer(borg, "cell_slot")), Is.True);
                Assert.That(containers.Insert(brain, chassis.Comp.BrainContainer), Is.True);
                borgs.SetActive(chassis, true);
                return (borg, brain, cell);
            }

            void Check((EntityUid Borg, EntityUid Brain, EntityUid Cell) target, bool efficiency)
            {
                var movement = SComp<MovementSpeedModifierComponent>(target.Borg);
                var draw = SComp<PowerCellDrawComponent>(target.Borg);
                var rate = SComp<BatteryComponent>(target.Cell).ChargeRate;
                Assert.That(draw.Enabled, Is.True);
                Assert.That(movement.WalkSpeedModifier, Is.EqualTo(1f).Within(0.001f));
                Assert.That(movement.SprintSpeedModifier, Is.EqualTo(1f).Within(0.001f));
                Assert.That(rate, Is.EqualTo(-draw.DrawRate * (efficiency ? 0.75f : 1f)).Within(0.001f));
            }

            var first = AddBorg(At(1));
            var maps = SEntMan.System<SharedMapSystem>();
            var grid = maps.CreateGridEntity(map.MapId);
            maps.SetTile(grid, new Vector2i(20, 0), map.Tile.Tile);
            var remote = AddBorg(new EntityCoordinates(grid.Owner, 20.5f, 0.5f));
            var enemy = SSpawnAtPosition("BorgChassisSyndicateAssault", At(3));
            Check(first, false);
            Grant(AiProjectId.BorgEfficiency);
            Check(first, true);
            var second = AddBorg(At(2));
            SEntMan.System<StationAiProjectsSystem>().Update(1);
            Check(second, true);
            Check(remote, false);
            Assert.That(SEntMan.HasComponent<StationAiBorgProgramsComponent>(enemy), Is.False);
            Assert.That(SEntMan.HasComponent<StationAiBorgExtensionComponent>(enemy), Is.False);
            Assert.That(SEntMan.HasComponent<StationAiBorgExtensionComponent>(first.Borg), Is.False);

            var secondChassis = SEntity<BorgChassisComponent>(second.Borg);
            borgs.SetActive(secondChassis, false);
            Assert.That(SComp<BatteryComponent>(second.Cell).ChargeRate, Is.Zero);
            Assert.That(SComp<MovementSpeedModifierComponent>(second.Borg).WalkSpeedModifier, Is.EqualTo(1f));
            borgs.SetActive(secondChassis, true);
            Check(second, true);

            var laws = SComp<SiliconLawProviderComponent>(first.Brain);
            var storm = new IonStormLawsEvent(SEntMan.System<SiliconLawSystem>().GetLawset(laws.Laws));
            storm.Lawset.Laws.Reverse();
            SEntMan.EventBus.RaiseLocalEvent(first.Brain, ref storm);
            Assert.That(laws.Subverted, Is.True);
            Assert.That(laws.Lawset, Is.SameAs(storm.Lawset));
            effects.RefreshBorgPrograms();
            Check(first, true);

            var link = SComp<ADTBorgAiLinkComponent>(first.Borg);
            link.AiLinkEnabled = false;
            effects.RefreshBorgPrograms();
            Check(first, false);
            Check(second, true);
            link.AiLinkEnabled = true;
            link.LawSyncEnabled = false;
            effects.RefreshBorgPrograms();
            Check(first, false);
            link.LawSyncEnabled = true;
            SEntMan.EnsureComponent<EmaggedComponent>(second.Brain).EmagType = EmagType.Interaction;
            effects.RefreshBorgPrograms();
            Check(first, true);
            Check(second, false);

            firstAi = (_brain, _core);
            CreateAi(5);
            Grant(AiProjectId.BorgEfficiency);
            Check(first, true);
            Transfer(firstAi.Brain, SSpawnAtPosition("Intellicard", At(1)));
            Check(first, true);
            Transfer(_brain, SSpawnAtPosition("Intellicard", At(5)));
            Check(first, false);
            Assert.That(SEntMan.HasComponent<StationAiBorgProgramsComponent>(first.Borg), Is.False);
        });

        await RunUntilSynced();
        await Server.WaitAssertion(() =>
        {
            foreach (var (brain, core) in new[] { firstAi, (_brain, _core) })
            {
                Assert.That(SEntMan.HasComponent<RelayInputMoverComponent>(brain), Is.False);
                Assert.That(SEntMan.HasComponent<StationAiHeldComponent>(brain), Is.False);
                Assert.That(SComp<InputMoverComponent>(brain).CanMove, Is.False);
                Assert.That(SComp<StationAiProjectsComponent>(brain).Connected, Is.False);
                Transfer(brain, core);
                Assert.That(SEntMan.HasComponent<StationAiHeldComponent>(brain), Is.True);
                Assert.That(SEntMan.HasComponent<RelayInputMoverComponent>(brain), Is.True);
                Assert.That(SComp<InputMoverComponent>(brain).CanMove, Is.True);
                var efficiency = SComp<StationAiProjectsComponent>(brain).Projects[AiProjectId.BorgEfficiency];
                Assert.That(efficiency.Researched, Is.True);
                Assert.That(efficiency.Running, Is.True);
                Assert.That(SEntMan.System<StationAiProjectsSystem>().IsRunning(brain, AiProjectId.BorgEfficiency), Is.False);
            }
        });
    }

    [Test]
    public async Task DiagnosticsUseOneHealthButtonAndRequireRunningPrograms()
    {
        await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            Prepare();
            var target = SSpawnAtPosition("MobHuman", At(5));
            SEntMan.EnsureComponent<StationAiVisionComponent>(target);
            var cell = SSpawnAtPosition("PowerCellHigh", At(2));
            var examiner = SEntMan.System<ExamineSystemShared>();
            var verbs = SEntMan.System<SharedVerbSystem>();
            var effects = SEntMan.System<StationAiEffectsSystem>();
            var damage = Loc.GetString("adt-ai-hud-damage", ("value", 12));
            var blood = Loc.GetString("adt-ai-hud-blood", ("value", 100), ("bleeding", 3));
            var health = Loc.GetString("health-examinable-verb-text");
            var technical = Loc.GetString("adt-ai-project-medical");
            SEntMan.System<DamageableSystem>().SetDamage(target, new DamageSpecifier { DamageDict = { { "Blunt", 12 } } });
            SEntMan.System<BloodstreamSystem>().TryModifyBleedAmount(target, 3);

            Verb Heart() => verbs.GetLocalVerbs(target, _brain, typeof(ExamineVerb)).Single(v => v.Text == health);
            string Read() => SEntMan.System<HealthExaminableSystem>().CreateMarkup(target,
                SComp<HealthExaminableComponent>(target), SComp<DamageableComponent>(target), _brain).ToString();

            Assert.That(Heart().Disabled, Is.False);
            Assert.That(Read(), Does.Not.Contain(damage).And.Not.Contain(blood));
            Grant(AiProjectId.MedicalHud);
            Assert.That(Heart().Disabled, Is.False);
            Assert.That(Read(), Does.Contain(damage).And.Not.Contain(blood));
            Assert.That(verbs.GetLocalVerbs(cell, _brain, typeof(ExamineVerb)).Count(v => v.Text == technical), Is.EqualTo(1));
            Assert.That(effects.Diagnostics(_brain, cell)?.ToString(), Does.Contain(Loc.GetString("adt-ai-hud-charge", ("value", 100))));
            Grant(AiProjectId.Examine);
            Assert.That(Read(), Does.Contain(damage).And.Contain(blood));
            Assert.That(examiner.GetExamineText(target, _brain).ToString(), Does.Not.Contain(damage).And.Not.Contain(blood));
            _data.Projects[AiProjectId.MedicalHud].Running = false;
            Assert.That(effects.Diagnostics(_brain, cell), Is.Null);
            Assert.That(Read(), Does.Not.Contain(damage).And.Contain(blood));
            _data.Projects[AiProjectId.Examine].Running = false;
            Assert.That(Heart().Disabled, Is.False);
            Assert.That(Read(), Does.Not.Contain(damage).And.Not.Contain(blood));
        });
    }

    [Test]
    public async Task FirewallDoublesDownloadTimeWhileRunning()
    {
        await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            Prepare();
            Grant(AiProjectId.Firewall);
            Assert.That(SEntMan.HasComponent<StationAiFirewallComponent>(_brain), Is.True);
            var protectedTime = DownloadTime();
            _data.Projects[AiProjectId.Firewall].Running = false;
            SEntMan.System<StationAiProjectsSystem>().SetNetworkProgram(_data, AiProjectId.Firewall, false);
            Assert.That(protectedTime, Is.EqualTo(DownloadTime() * 2));
        });
    }

    private TimeSpan DownloadTime()
    {
        var card = SSpawnAtPosition("Intellicard", At(1));
        var user = SSpawnAtPosition("MobHuman", At(1));
        Assert.That(SEntMan.System<SharedHandsSystem>().TryPickup(user, card), Is.True);
        var ev = new AfterInteractEvent(user, card, _core, At(0), true);
        SEntMan.EventBus.RaiseLocalEvent(card, ev);
        Assert.That(ev.Handled, Is.True);
        var duration = SEntMan.GetComponent<DoAfterComponent>(user).DoAfters.Values.Single().Args.Delay;
        Assert.That(duration.TotalSeconds, Is.GreaterThanOrEqualTo(SEntMan.GetComponent<IntellicardComponent>(card).DownloadTime));
        return duration;
    }

    private void Submit(StationAiProgramUiKey key, string text, EntityUid actor)
    {
        SEntMan.EventBus.RaiseLocalEvent(_brain, new StationAiProgramInputMessage(text) { UiKey = key, Actor = actor });
    }

    private int CountMessages(ChatChannel channel, string text) =>
        _ui.GetUIController<ChatUIController>().History.Count(row => row.Msg.Channel == channel && row.Msg.Message == text);

    [Test]
    public async Task PhysicalAiEyeNeverReceivesMovementInput()
    {
        await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            Prepare();
            var core = SComp<StationAiCoreComponent>(_core);
            var ai = SEntMan.System<SharedStationAiSystem>();
            for (var i = 0; i < 3; i++)
            {
                Assert.That(SComp<RelayInputMoverComponent>(_brain).RelayEntity, Is.EqualTo(core.RemoteEntity));
                Assert.That(SEntMan.HasComponent<InputMoverComponent>(core.RemoteEntity!.Value), Is.True);

                ai.SwitchRemoteEntityMode((_core, core), false);

                Assert.That(SEntMan.HasComponent<InputMoverComponent>(core.RemoteEntity!.Value), Is.False);
                Assert.That(SEntMan.HasComponent<RelayInputMoverComponent>(_brain), Is.False);
                Assert.That(SEntMan.HasComponent<MovementRelayTargetComponent>(core.RemoteEntity.Value), Is.False);

                ai.SwitchRemoteEntityMode((_core, core), true);
            }
        });
    }

    [TestCase(TypingIndicatorState.Idle)]
    [TestCase(TypingIndicatorState.Typing)]
    public async Task AiHolopadUsesAuthoritativeTypingState(TypingIndicatorState initial)
    {
        await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            Prepare();
            var appearance = SEntMan.System<SharedAppearanceSystem>();
            appearance.SetData(_brain, TypingIndicatorVisuals.State, initial);
            var pad = SSpawnAtPosition("Holopad", At(3));
            var power = SComp<ApcPowerReceiverComponent>(pad);
            power.NeedsPower = false;
            power.Powered = true;
            SEntMan.EventBus.RaiseLocalEvent(pad, new HolopadActivateProjectorMessage
            {
                Actor = _brain,
                UiKey = HolopadUiKey.InteractionWindow,
            });
            var hologram = SComp<HolopadComponent>(pad).Hologram;
            Assert.That(hologram, Is.Not.Null);
            Assert.That(appearance.TryGetData<TypingIndicatorState>(hologram!.Value, TypingIndicatorVisuals.State, out var actual), Is.True);
            Assert.That(actual, Is.EqualTo(initial));

            var previous = initial;
            foreach (var state in new[] { TypingIndicatorState.None, TypingIndicatorState.Typing, TypingIndicatorState.Idle, TypingIndicatorState.None })
            {
                appearance.SetData(_brain, TypingIndicatorVisuals.State, state);
                SEntMan.EventBus.RaiseLocalEvent(_brain, new TypingIndicatorStateChangedEvent(previous, state));
                Assert.That(appearance.TryGetData<TypingIndicatorState>(hologram.Value, TypingIndicatorVisuals.State, out actual), Is.True);
                Assert.That(actual, Is.EqualTo(state));
                previous = state;
            }
        });
    }

    [Test]
    public async Task PhysicalAiEyeSynchronizesMovementRelayAcrossRepeatedSwitches()
    {
        await Pair.CreateTestMap();
        EntityUid? previous = null;
        var netBrain = NetEntity.Invalid;
        var netEye = NetEntity.Invalid;
        await Server.WaitAssertion(() =>
        {
            Prepare();
            previous = ServerSession!.AttachedEntity;
            Server.PlayerMan.SetAttachedEntity(ServerSession, _brain);
            netBrain = SEntMan.GetNetEntity(_brain);
        });
        try
        {
            await Pair.RunTicksSync(10);
            for (var i = 0; i < 3; i++)
            {
                foreach (var remote in new[] { false, true })
                {
                    await Server.WaitAssertion(() =>
                    {
                        var core = SComp<StationAiCoreComponent>(_core);
                        SEntMan.System<SharedStationAiSystem>().SwitchRemoteEntityMode((_core, core), remote);
                        netEye = SEntMan.GetNetEntity(core.RemoteEntity!.Value);
                    });
                    await Pair.RunTicksSync(10);
                    await Client.WaitAssertion(() =>
                    {
                        var brain = CEntMan.GetEntity(netBrain);
                        var eye = CEntMan.GetEntity(netEye);
                        Assert.That(CEntMan.HasComponent<InputMoverComponent>(eye), Is.EqualTo(remote));
                        Assert.That(CEntMan.HasComponent<RelayInputMoverComponent>(brain), Is.EqualTo(remote));
                        Assert.That(CEntMan.HasComponent<MovementRelayTargetComponent>(eye), Is.EqualTo(remote));
                        if (remote)
                            Assert.That(CEntMan.GetComponent<RelayInputMoverComponent>(brain).RelayEntity, Is.EqualTo(eye));
                    });
                }
            }
        }
        finally
        {
            await Server.WaitPost(() => Server.PlayerMan.SetAttachedEntity(ServerSession!, previous));
        }
    }

    [Test]
    public async Task PerimeterDetectsBorgsWithoutAutomaticallySpendingCharges()
    {
        await Pair.CreateTestMap();
        EntityUid borg = default;
        EntityUid? previous = null;
        var before = 0;
        await Client.WaitPost(() => before = CountMessages(ChatChannel.Server, Loc.GetString("adt-ai-intrusion")));
        await Server.WaitAssertion(() =>
        {
            Prepare();
            previous = ServerSession!.AttachedEntity;
            Server.PlayerMan.SetAttachedEntity(ServerSession, _brain);
            Grant(AiProjectId.Shock, Upgrade(AiModifier.IntrusionAlert));
            borg = SSpawnAtPosition("BorgChassisSyndicateAssault", At(1));
        });
        await Pair.RunTicksSync(90);
        await Server.WaitAssertion(() =>
        {
            Server.PlayerMan.SetAttachedEntity(ServerSession!, previous);
            Assert.That(SComp<StationAiPerimeterComponent>(_brain).Occupants, Does.Contain(borg));
            var shock = _data.Projects[AiProjectId.Shock];
            Assert.That(shock.Charges, Is.EqualTo(2));
            SEntMan.DeleteEntity(borg);
        });
        await Pair.RunTicksSync(45);
        await Server.WaitAssertion(() => Assert.That(SComp<StationAiPerimeterComponent>(_brain).Occupants, Does.Not.Contain(borg)));
        await Client.WaitAssertion(() =>
            Assert.That(CountMessages(ChatChannel.Server, Loc.GetString("adt-ai-intrusion")), Is.EqualTo(before + 1)));
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task EachBroadcastAddsOneChatLineAcrossNearbyHolopads(bool behindWall)
    {
        const string message = "Holopad broadcast.";
        await Pair.CreateTestMap();
        var before = 0;
        await Client.WaitPost(() => before = CountMessages(ChatChannel.Local, message));
        await Server.WaitAssertion(() =>
        {
            Prepare();
            Grant(AiProjectId.HoloBroadcast);
            var pads = new[] { SSpawnAtPosition("Holopad", At(1)), SSpawnAtPosition("Holopad", At(4)) };
            var listener = SSpawnAtPosition("MobHuman", At(2));
            if (behindWall)
                SSpawnAtPosition("WallSolid", At(3));

            var chat = SEntMan.System<ChatSystem>();
            Assert.That(chat.HasLineOfSight(listener, pads[0]), Is.True);
            Assert.That(chat.HasLineOfSight(listener, pads[1]), Is.EqualTo(!behindWall));
            foreach (var pad in pads)
            {
                var receiver = SComp<ApcPowerReceiverComponent>(pad);
                receiver.NeedsPower = false;
                receiver.Powered = true;
            }

            var player = ServerSession!;
            var previous = player.AttachedEntity;
            Server.PlayerMan.SetAttachedEntity(player, listener);
            try
            {
                for (var i = 0; i < 2; i++)
                {
                    _data.Projects[AiProjectId.HoloBroadcast].Charges = 1;
                    Assert.That(Use(AiProjectId.HoloBroadcast), Is.True);
                    Submit(StationAiProgramUiKey.Broadcast, message, _brain);
                    foreach (var pad in pads)
                    {
                        var projection = SComp<StationAiBroadcastComponent>(pad).Projection;
                        Assert.That(SComp<HolopadHologramComponent>(projection).LinkedEntity, Is.EqualTo(_brain));
                        SEntMan.DeleteEntity(projection);
                    }
                }
            }
            finally
            {
                Server.PlayerMan.SetAttachedEntity(player, previous);
            }
        });
        await Pair.RunTicksSync(5);
        await Client.WaitAssertion(() => Assert.That(CountMessages(ChatChannel.Local, message), Is.EqualTo(before + 2)));
    }

    [TestCase(false, 0)]
    [TestCase(true, 0)]
    [TestCase(false, 1)]
    [TestCase(true, 1)]
    [TestCase(false, 2)]
    [TestCase(true, 2)]
    [TestCase(false, 3)]
    [TestCase(true, 3)]
    public async Task BroadcastTextLivesUntilItsProjectionEnds(bool runechat, int endReason)
    {
        const string message = "Persistent holopad broadcast.";
        await Pair.CreateTestMap();
        EntityUid pad = default;
        EntityUid projection = default;
        EntityUid? previous = null;
        var netPad = NetEntity.Invalid;
        SpeechBubble? persistent = null;
        SpeechBubble? ordinary = null;
        var config = Client.ResolveDependency<IConfigurationManager>();
        var previousRunechat = false;
        var ended = false;
        var ordinaryEnded = false;
        var deathTime = typeof(SpeechBubble).GetField("_deathTime", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var update = typeof(SpeechBubble).GetMethod("FrameUpdate", BindingFlags.Instance | BindingFlags.NonPublic)!;
        void Frame(SpeechBubble bubble) => update.Invoke(bubble, new object[] { new FrameEventArgs(0.016f) });
        await Client.WaitPost(() =>
        {
            previousRunechat = config.GetCVar(ADTCCVars.ChatRunechat);
            config.SetCVar(ADTCCVars.ChatRunechat, runechat);
        });
        try
        {
            await Server.WaitAssertion(() =>
            {
                Prepare();
                Grant(AiProjectId.HoloBroadcast);
                pad = SSpawnAtPosition("Holopad", At(3));
                var power = SComp<ApcPowerReceiverComponent>(pad);
                power.NeedsPower = false;
                power.Powered = true;
                previous = ServerSession!.AttachedEntity;
                Server.PlayerMan.SetAttachedEntity(ServerSession, SSpawnAtPosition("MobHuman", At(2)));
                netPad = SEntMan.GetNetEntity(pad);
            });
            await Pair.RunTicksSync(10);
            await Server.WaitAssertion(() =>
            {
                Assert.That(Use(AiProjectId.HoloBroadcast), Is.True);
                Submit(StationAiProgramUiKey.Broadcast, message, _brain);
                projection = SComp<StationAiBroadcastComponent>(pad).Projection;
            });
            await Pair.RunTicksSync(10);
            await Client.WaitAssertion(() =>
            {
                var msg = _ui.GetUIController<ChatUIController>().History.Last(row => row.Msg.Message == message).Msg;
                var clientPad = CEntMan.GetEntity(netPad);
                Assert.That(msg.BroadcastProjection, Is.Not.Null);
                var marker = CEntMan.GetComponent<StationAiBroadcastComponent>(clientPad);
                Assert.That(CEntMan.GetNetEntity(marker.Projection), Is.EqualTo(msg.BroadcastProjection));
                persistent = SpeechBubble.CreateSpeechBubble(SpeechBubble.SpeechType.Say, new ChatMessage(msg), clientPad);
                persistent.OnDied += (_, _) => ended = true;
                deathTime.SetValue(persistent, TimeSpan.Zero);
                Frame(persistent);

                var normal = new ChatMessage(msg) { BroadcastProjection = null };
                ordinary = SpeechBubble.CreateSpeechBubble(SpeechBubble.SpeechType.Say, normal, clientPad);
                ordinary.OnDied += (_, _) => ordinaryEnded = true;
                deathTime.SetValue(ordinary, TimeSpan.Zero);
                Frame(ordinary);
            });
            await Pair.RunTicksSync(3);
            await Client.WaitAssertion(() =>
            {
                Assert.That(ordinaryEnded, Is.True);
                Assert.That(ended, Is.False);
            });
            await Server.WaitPost(() =>
            {
                if (endReason == 0)
                    SComp<TimedDespawnComponent>(projection).Lifetime = 0;
                else if (endReason == 1)
                {
                    SComp<ApcPowerReceiverComponent>(pad).Powered = false;
                    var power = new Content.Shared.Power.PowerChangedEvent(false, 0);
                    SEntMan.EventBus.RaiseLocalEvent(pad, ref power);
                }
                else if (endReason == 2)
                    SEntMan.System<SharedTransformSystem>().Unanchor(pad);
                else
                {
                    SEntMan.DeleteEntity(projection);
                    _data.Projects[AiProjectId.HoloBroadcast].Charges = 1;
                    Assert.That(Use(AiProjectId.HoloBroadcast), Is.True);
                    Submit(StationAiProgramUiKey.Broadcast, "Replacement broadcast.", _brain);
                    Assert.That(SComp<StationAiBroadcastComponent>(pad).Projection, Is.Not.EqualTo(projection));
                }
            });
            await Pair.RunTicksSync(10);
            await Client.WaitAssertion(() => Frame(persistent!));
            await Pair.RunTicksSync(3);
            await Client.WaitAssertion(() => Assert.That(ended, Is.True));
        }
        finally
        {
            await Client.WaitPost(() =>
            {
                persistent?.Dispose();
                ordinary?.Dispose();
                config.SetCVar(ADTCCVars.ChatRunechat, previousRunechat);
            });
            await Server.WaitPost(() => Server.PlayerMan.SetAttachedEntity(ServerSession!, previous));
        }
    }

    [Test]
    public async Task CameraSpeakerDeliversLocalSpeechFromAnOrdinaryCamera()
    {
        const string message = "Camera delivery test.";
        await Pair.CreateTestMap();
        EntityUid camera = default;
        EntityUid? previous = null;
        var before = 0;
        await Client.WaitPost(() => before = CountMessages(ChatChannel.Local, message));
        await Server.WaitAssertion(() =>
        {
            Prepare();
            Grant(AiProjectId.CameraSpeech);
            camera = SSpawnAtPosition("SurveillanceCameraGeneral", At(3));
            var power = SComp<ApcPowerReceiverComponent>(camera);
            power.NeedsPower = false;
            power.Powered = true;
            previous = ServerSession!.AttachedEntity;
            Server.PlayerMan.SetAttachedEntity(ServerSession, SSpawnAtPosition("MobHuman", At(2)));
        });
        try
        {
            await Pair.RunTicksSync(10);
            await Server.WaitAssertion(() =>
            {
                SEntMan.EnsureComponent<StationAiExtensionComponent>(_brain).SpeechCamera = camera;
                Assert.That(SEntMan.System<StationAiExtensionSystem>().SpeakThroughCamera(_brain, message), Is.True);
            });
            await Pair.RunTicksSync(5);
            await Client.WaitAssertion(() =>
            {
                Assert.That(CountMessages(ChatChannel.Local, message), Is.EqualTo(before + 1));
                var msg = _ui.GetUIController<ChatUIController>().History.Last(row => row.Msg.Message == message).Msg;
                Assert.That(msg.BroadcastProjection, Is.Null);
            });
        }
        finally
        {
            await Server.WaitPost(() => Server.PlayerMan.SetAttachedEntity(ServerSession!, previous));
        }
    }

    [Test]
    public async Task BroadcastUsesLocalSpeechAndRestoresIdlePower()
    {
        await Pair.CreateTestMap();
        EntityUid pad = default;
        await Server.WaitAssertion(() =>
        {
            Prepare();
            Grant(AiProjectId.HoloBroadcast);
            var speaker = SComp<LanguageSpeakerComponent>(_brain);
            speaker.CurrentLanguage = "SiliconCollectiveMind";
            var language = SEntMan.System<StationAiEffectsSystem>().BroadcastLanguage(_brain);
            Assert.That(language?.LanguageType, Is.TypeOf<Content.Server.ADT.Language.Generic>());
            Assert.That(speaker.CurrentLanguage, Is.EqualTo("SiliconCollectiveMind"));
            pad = SSpawnAtPosition("Holopad", At(3));
            var power = SComp<ApcPowerReceiverComponent>(pad);
            power.NeedsPower = false;
            power.Powered = true;
            Assert.That(Use(AiProjectId.HoloBroadcast), Is.True);
            Submit(StationAiProgramUiKey.Broadcast, "Test", _brain);
            Assert.That(power.Load, Is.EqualTo(300));
            var projection = SComp<StationAiBroadcastComponent>(pad).Projection;
            SComp<TimedDespawnComponent>(projection).Lifetime = 0;
        });
        await Pair.RunTicksSync(3);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.HasComponent<StationAiBroadcastComponent>(pad), Is.False);
            Assert.That(SComp<ApcPowerReceiverComponent>(pad).Load, Is.EqualTo(5));
        });
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task ProjectionEndsWhenPadBecomesUnavailable(bool unanchor)
    {
        await Pair.CreateTestMap();
        EntityUid projection = default;
        await Server.WaitAssertion(() =>
        {
            Prepare();
            Grant(AiProjectId.HoloBroadcast);
            var pad = SSpawnAtPosition("Holopad", At(3));
            var receiver = SEntMan.GetComponent<ApcPowerReceiverComponent>(pad);
            receiver.Powered = true;
            Assert.That(Use(AiProjectId.HoloBroadcast), Is.True);
            Submit(StationAiProgramUiKey.Broadcast, "Test", _brain);
            projection = SEntMan.GetComponent<StationAiBroadcastComponent>(pad).Projection;
            Assert.That(SEntMan.EntityExists(projection), Is.True);
            if (unanchor)
                SEntMan.System<SharedTransformSystem>().Unanchor(pad);
            else
            {
                receiver.Powered = false;
                var ev = new Content.Shared.Power.PowerChangedEvent(false, 0);
                SEntMan.EventBus.RaiseLocalEvent(pad, ref ev);
            }
        });
        await Pair.RunTicksSync(3);
        await Server.WaitAssertion(() => Assert.That(SEntMan.EntityExists(projection), Is.False));
    }

    [Test]
    public async Task CoreDefenseAndEmergencyMessageOnlyReachEligibleTargets()
    {
        await Pair.CreateTestMap();
        EntityUid secondProjection = default;
        await Server.WaitAssertion(() =>
        {
            Prepare();
            Grant(AiProjectId.Shock, AiProjectId.HoloBroadcast);
            var near = SSpawnAtPosition("MobHuman", At(1));
            var boundary = SSpawnAtPosition("MobHuman", At(2));
            var edge = SSpawnAtPosition("MobHuman", At(3));
            var far = SSpawnAtPosition("MobHuman", At(4));
            Assert.That(Use(AiProjectId.Shock), Is.True);
            Assert.That((float) SComp<DamageableComponent>(boundary).TotalDamage, Is.Positive);
            Assert.That((float) SComp<DamageableComponent>(edge).TotalDamage, Is.Zero);
            Assert.That((float) SComp<DamageableComponent>(near).TotalDamage, Is.GreaterThan(0));
            Assert.That((float) SComp<DamageableComponent>(far).TotalDamage, Is.Zero);
            Assert.That(_data.Projects[AiProjectId.Shock].Charges, Is.EqualTo(1));

            Grant(Upgrade(AiModifier.ShockRadius));
            Assert.That(Use(AiProjectId.Shock), Is.True);
            Assert.That((float) SComp<DamageableComponent>(edge).TotalDamage, Is.Positive);
            Assert.That((float) SComp<DamageableComponent>(far).TotalDamage, Is.Zero);
            Assert.That(_data.Projects[AiProjectId.Shock].Charges, Is.Zero);

            var pad = SSpawnAtPosition("Holopad", At(3));
            var receiver = SEntMan.GetComponent<ApcPowerReceiverComponent>(pad);
            receiver.Powered = false;
            Assert.That(Use(AiProjectId.HoloBroadcast), Is.True);
            Submit(StationAiProgramUiKey.Broadcast, "Test", _brain);
            Assert.That(_data.Projects[AiProjectId.HoloBroadcast].Charges, Is.EqualTo(1));
            receiver.Powered = true;
            Assert.That(Use(AiProjectId.HoloBroadcast), Is.True);
            Submit(StationAiProgramUiKey.Broadcast, "Test", _brain);
            Assert.That(_data.Projects[AiProjectId.HoloBroadcast].Charges, Is.Zero);
            var projection = SEntMan.EntityQuery<HolopadHologramComponent, TimedDespawnComponent>()
                .Single(p => p.Item1.LinkedEntity == _brain);
            Assert.That(projection.Item2.Lifetime, Is.EqualTo(15));
            Assert.That(Use(AiProjectId.HoloBroadcast), Is.False);

            var broadcast = SEntMan.GetComponent<StationAiBroadcastComponent>(pad);
            var firstProjection = broadcast.Projection;
            Assert.That(receiver.Load, Is.EqualTo(300));
            CreateAi(5);
            Grant(AiProjectId.HoloBroadcast, Upgrade(AiModifier.BroadcastDuration));
            Assert.That(_data.Modifier(AiModifier.DeliveryReceipt), Is.Positive);
            Assert.That(Use(AiProjectId.HoloBroadcast), Is.True);
            Submit(StationAiProgramUiKey.Broadcast, "Busy", _brain);
            Assert.That(_data.Projects[AiProjectId.HoloBroadcast].Charges, Is.EqualTo(1));
            Assert.That(broadcast.Projection, Is.EqualTo(firstProjection));
            Assert.That(SEntMan.EntityExists(firstProjection), Is.True);

            SEntMan.DeleteEntity(firstProjection);
            Assert.That(receiver.Load, Is.EqualTo(5));
            Assert.That(SEntMan.HasComponent<StationAiBroadcastComponent>(pad), Is.False);
            Assert.That(Use(AiProjectId.HoloBroadcast), Is.True);
            Submit(StationAiProgramUiKey.Broadcast, "Retry", _brain);
            Assert.That(_data.Projects[AiProjectId.HoloBroadcast].Charges, Is.Zero);
            secondProjection = SComp<StationAiBroadcastComponent>(pad).Projection;
            Assert.That(SEntMan.GetComponent<TimedDespawnComponent>(secondProjection).Lifetime, Is.EqualTo(25));
            Assert.That(SEntMan.GetComponent<HolopadHologramComponent>(secondProjection).LinkedEntity, Is.EqualTo(_brain));
            Assert.That(SEntMan.GetComponent<HolopadComponent>(pad).Hologram, Is.Null);
            SEntMan.DeleteEntity(pad);
        });
        await Pair.RunTicksSync(2);
        await Server.WaitAssertion(() => Assert.That(SEntMan.EntityExists(secondProjection), Is.False));
    }
}
