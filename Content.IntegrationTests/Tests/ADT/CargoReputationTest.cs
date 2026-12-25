using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.IntegrationTests.Tests.Interaction;
using Content.Server.ADT.Cargo;
using Content.Server.Cargo.Components;
using Content.Server.Cargo.Systems;
using Content.Server.NameIdentifier;
using Content.Server.Station.Systems;
using Content.Server.Storage.EntitySystems;
using Content.Shared.Access;
using Content.Shared.Access.Components;
using Content.Shared.Access.Systems;
using Content.Shared.ADT.Cargo;
using Content.Shared.ADT.Cargo.Components;
using Content.Shared.ADT.Cargo.Prototypes;
using Content.Shared.Cargo;
using Content.Shared.Cargo.BUI;
using Content.Shared.Cargo.Components;
using Content.Shared.Cargo.Events;
using Content.Shared.Cargo.Prototypes;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Labels.Components;
using Content.Shared.Paper;
using Content.Shared.Station.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests.ADT;

[TestFixture]
[TestOf(typeof(CargoSystem))]
public sealed partial class CargoReputationTest : InteractionTest
{
    private const string StationPrototype = "ADTCargoReputationTestStation";
    private const string BountyPrototype = "ADTCargoReputationTestBounty";
    private const string RandomBountyPrototype = "ADTCargoReputationRandomTestBounty";
    private const string RandomBountyGroup = "ADTCargoReputationRandomTestGroup";
    private const string EmptyBountyGroup = "ADTCargoReputationEmptyTestGroup";
    private const string TimedBountyPrototype = "ADTCargoReputationTimedTestBounty";
    private const string TimedBountyGroup = "ADTCargoReputationTimedTestGroup";
    private const string MaxRewardBountyPrototype = "ADTCargoReputationMaxRewardTestBounty";
    private const string MaxRewardBountyGroup = "ADTCargoReputationMaxRewardTestGroup";
    private const string TestCorporationId = "ADTCargoReputationFutureTestCorporation";
    private const string BountyIdGroup = "Bounty";
    private const string VanillaBountyGroup = "ADTCargoReputationTestGroup";
    private static ProtoId<CargoCorporationPrototype> TestCorporation => TestCorporationId;
    private static readonly ProtoId<CargoAccountPrototype> CargoAccount = "Cargo";

    [SidedDependency(Side.Server)] private readonly CargoSystem _cargo = null!;
    [SidedDependency(Side.Server)] private readonly PricingSystem _pricing = null!;
    [SidedDependency(Side.Server)] private readonly StationSystem _station = null!;
    [SidedDependency(Side.Server)] private readonly EntityStorageSystem _storage = null!;
    [SidedDependency(Side.Server)] private readonly SharedIdCardSystem _idCards = null!;
    [SidedDependency(Side.Server)] private readonly AccessReaderSystem _accessReader = null!;
    [SidedDependency(Side.Server)] private readonly ItemSlotsSystem _slots = null!;
    [SidedDependency(Side.Server)] private readonly ILocalizationManager _localization = null!;
    [SidedDependency(Side.Server)] private readonly NameIdentifierSystem _nameIdentifier = null!;

    [TestPrototypes]
    private const string Prototypes = @"
- type: cargoCorporation
  id: ADTCargoReputationFutureTestCorporation
  name: adt-cargo-corporation-biotech-name
  description: adt-cargo-corporation-biotech-description
  contracts: adt-cargo-corporation-biotech-contracts
  icon:
    sprite: Objects/Misc/bureaucracy.rsi
    state: paper

- type: cargoCorporation
  id: ADTCargoReputationCustomThresholdTestCorporation
  name: adt-cargo-corporation-biotech-name
  description: adt-cargo-corporation-biotech-description
  contracts: adt-cargo-corporation-biotech-contracts
  icon:
    sprite: Objects/Misc/bureaucracy.rsi
    state: paper
  initialReputation: -50
  reputationThresholds: [-800, -400, -100, 0, 75, 300, 900]

- type: cargoBountyGroup
  id: ADTCargoReputationTestGroup

- type: cargoBounty
  id: ADTCargoReputationTestBounty
  group: ADTCargoReputationTestGroup
  reward: 100
  description: adt-cargo-bounty-biotech-pico-servos-description
  corporation: ADTCargoReputationFutureTestCorporation
  entries:
  - name: ent-Paper
    amount: 2
    whitelist:
      tags:
      - Paper

- type: cargoBountyGroup
  id: ADTCargoReputationRandomTestGroup

- type: cargoBounty
  id: ADTCargoReputationRandomTestBounty
  group: ADTCargoReputationRandomTestGroup
  reward: 100
  description: adt-cargo-bounty-biotech-pico-servos-description
  entries:
  - name: ent-Paper
    amount: 2
    whitelist:
      tags:
      - Paper

- type: cargoBountyGroup
  id: ADTCargoReputationEmptyTestGroup

- type: cargoBountyGroup
  id: ADTCargoReputationMechTestGroup

- type: cargoBounty
  id: ADTCargoReputationMechTestBounty
  group: ADTCargoReputationMechTestGroup
  corporation: ADTCargoReputationFutureTestCorporation
  reward: 1000
  description: adt-cargo-promotion-biotech-3
  entries:
  - name: ent-MechRipley
    amount: 1
    whitelist:
      components: [Mech]

- type: cargoBountyGroup
  id: ADTCargoReputationTimedTestGroup

- type: cargoBounty
  id: ADTCargoReputationTimedTestBounty
  group: ADTCargoReputationTimedTestGroup
  reward: 100
  description: adt-cargo-bounty-biotech-pico-servos-description
  corporation: ADTCargoReputationFutureTestCorporation
  entries:
  - name: ent-Paper
    amount: 2
    whitelist:
      tags:
      - Paper

- type: cargoBountyGroup
  id: ADTCargoReputationMaxRewardTestGroup

- type: Tag
  id: ADTCargoReputationMaxRewardTestTag

- type: cargoBounty
  id: ADTCargoReputationMaxRewardTestBounty
  group: ADTCargoReputationMaxRewardTestGroup
  reward: 2147483647
  description: adt-cargo-bounty-biotech-pico-servos-description
  corporation: ADTCargoReputationFutureTestCorporation
  entries:
  - name: ent-Paper
    amount: 2
    whitelist:
      tags:
      - ADTCargoReputationMaxRewardTestTag

- type: entity
  id: ADTCargoReputationTestStation
  components:
  - type: StationData
  - type: StationCargoBountyDatabase
    maxBounties: 0
  - type: ADTCargoBountyDatabase
    group: ADTCargoReputationTestGroup
    maxBounties: 0
  - type: StationCargoOrderDatabase
    orders:
      Cargo: []
  - type: StationBankAccount
    increasePerSecond: 0
";

    [Test]
    public async Task ReputationBoundariesUnlockCorporateCatalogue()
    {
        await Server.WaitAssertion(() =>
        {
            var products = SProtoMan.EnumeratePrototypes<CargoProductPrototype>()
                .Where(product => product.Corporation != null)
                .ToLookup(product => product.Corporation!.Value.Id);
            Assert.That(products, Is.Not.Empty, "No corporate production products were loaded.");

            foreach (var corporation in SProtoMan.EnumeratePrototypes<CargoCorporationPrototype>())
            {
                var station = CreateStation();
                for (var i = 0; i < corporation.ReputationThresholds.Count; i++)
                {
                    var threshold = corporation.ReputationThresholds[i];
                    var level = corporation.MinLevel + i;
                    Assert.That(corporation.GetThreshold(level), Is.EqualTo(threshold), corporation.ID);
                    CheckBoundary(threshold, level);
                    if (level < 0)
                        CheckBoundary(threshold + 1, level + 1);
                    else if (level > 0)
                        CheckBoundary(threshold - 1, level - 1);
                }

                Assert.That(corporation.GetLevel(int.MinValue), Is.EqualTo(corporation.MinLevel), corporation.ID);
                Assert.That(corporation.GetLevel(int.MaxValue), Is.EqualTo(corporation.MaxLevel), corporation.ID);
                Assert.That(corporation.GetThreshold(int.MinValue), Is.EqualTo(corporation.MinReputation), corporation.ID);
                Assert.That(corporation.GetThreshold(int.MaxValue), Is.EqualTo(corporation.MaxReputation), corporation.ID);

                void CheckBoundary(int reputation, int level)
                {
                    SetReputation(station, corporation.ID, reputation);
                    Assert.That(corporation.GetLevel(reputation), Is.EqualTo(level), $"{corporation.ID}: {reputation}");
                    Assert.That(corporation.GetRelationship(reputation),
                        Is.EqualTo(corporation.RelationshipNames[Math.Min(level - corporation.MinLevel, corporation.RelationshipNames.Count - 1)]), corporation.ID);
                    foreach (var product in products[corporation.ID])
                    {
                        Assert.That(_cargo.CanOrderCorporateProduct(station, product),
                            Is.EqualTo(product.RequiredReputationLevel <= level), $"{product.ID}: {reputation}");
                    }
                }
            }
        });
    }

    [Test]
    public async Task ReputationIsSignedBoundedByIntAndIsolatedByStationAndCorporation()
    {
        await Server.WaitAssertion(() =>
        {
            var nonStation = SEntMan.SpawnEntity(null, MapData.MapCoords);
            foreach (var corporation in SProtoMan.EnumeratePrototypes<CargoCorporationPrototype>())
            {
                var first = CreateStation();
                var second = CreateStation();
                AssertInitialCargoReputation(first);
                Assert.That(_cargo.TryAddCargoReputation(first, corporation.ID, 0), Is.False);
                Assert.That(_cargo.TryAddCargoReputation(nonStation, corporation.ID, 120), Is.False);
                Assert.That(_cargo.TryAddCargoReputation(nonStation, corporation.ID, -120), Is.False);
                Assert.That(SEntMan.HasComponent<StationCargoReputationComponent>(first), Is.False);
                Assert.That(SEntMan.HasComponent<StationCargoReputationComponent>(nonStation), Is.False);

                var expected = corporation.InitialReputation;
                foreach (var amount in new[] { -251, 120, int.MaxValue, int.MaxValue, int.MinValue, int.MinValue, -1 })
                {
                    var next = ExpectedReputationAfter(first, corporation, expected, amount);
                    Assert.That(_cargo.TryAddCargoReputation(first, corporation.ID, amount), Is.EqualTo(next != expected), corporation.ID);
                    expected = next;
                    Assert.That(_cargo.GetCorporationReputation(first, corporation.ID), Is.EqualTo(expected), corporation.ID);
                    foreach (var other in SProtoMan.EnumeratePrototypes<CargoCorporationPrototype>())
                    {
                        Assert.That(_cargo.GetCorporationReputation(first, other.ID),
                            Is.EqualTo(other.ID == corporation.ID ? expected : other.InitialReputation), other.ID);
                    }
                    AssertInitialCargoReputation(second);
                }

                SetReputation(second, corporation.ID, corporation.MaxReputation);
                Assert.That(_cargo.GetCorporationReputation(first, corporation.ID), Is.EqualTo(expected), corporation.ID);
            }
        });
    }

    [Test]
    public async Task ReputationIsNotClampedToCorporationThresholds()
    {
        await Server.WaitAssertion(() =>
        {
            var station = CreateStation();
            var corporation = SProtoMan.Index(TestCorporation);
            var aboveMaximum = corporation.MaxReputation + 200;
            Assert.That(_cargo.TryAddCargoReputation(station, TestCorporation, aboveMaximum), Is.True);
            Assert.That(_cargo.GetCorporationReputation(station, TestCorporation), Is.EqualTo(aboveMaximum));
            Assert.That(_cargo.TryAddCargoReputation(station, TestCorporation, -999 - aboveMaximum), Is.True);
            Assert.That(_cargo.GetCorporationReputation(station, TestCorporation), Is.EqualTo(-999));
            Assert.That(_cargo.TryAddCargoReputation(station, TestCorporation, 999), Is.True);
            Assert.That(_cargo.GetCorporationReputation(station, TestCorporation), Is.Zero);
            Assert.That(_cargo.TryAddCargoReputation(station, TestCorporation, 1), Is.True);
            Assert.That(_cargo.GetCorporationReputation(station, TestCorporation), Is.EqualTo(1));

            var promotionCorporation = SProtoMan.Index<CargoCorporationPrototype>("ADTBioTech");
            Assert.That(promotionCorporation.Promotions, Is.Not.Empty);
            var promotionThreshold = promotionCorporation.GetPromotionThreshold(promotionCorporation.Promotions[0]);
            var promotionStation = CreateStation();
            Assert.That(_cargo.TryAddCargoReputation(promotionStation, promotionCorporation.ID, promotionThreshold - 1), Is.True);
            Assert.That(_cargo.GetCorporationReputation(promotionStation, promotionCorporation.ID),
                Is.EqualTo(promotionThreshold - 1));
            Assert.That(_cargo.TryAddCargoReputation(promotionStation, promotionCorporation.ID, 2), Is.True);
            Assert.That(_cargo.GetCorporationReputation(promotionStation, promotionCorporation.ID),
                Is.EqualTo(promotionThreshold + 1), "An unfinished promotion must not clamp reputation growth.");
        });
    }

    [Test]
    public async Task DefaultReputationIsIncludedInCatalogueStateWithoutAReputationComponent()
    {
        var (station, console) = await SetupConsole();
        var defaults = new Dictionary<ProtoId<CargoCorporationPrototype>, int>();
        await Server.WaitAssertion(() =>
        {
            foreach (var corporation in SProtoMan.EnumeratePrototypes<CargoCorporationPrototype>())
            {
                defaults[corporation.ID] = corporation.InitialReputation;
                Assert.That(_cargo.GetCorporationReputation(station, corporation.ID), Is.EqualTo(corporation.InitialReputation), corporation.ID);
            }
            Assert.That(SEntMan.HasComponent<StationCargoReputationComponent>(station), Is.False);
        });

        await Activate();
        Assert.That(IsUiOpen(ADTCargoOrderConsoleUiKey.Key), Is.True);
        await Client.WaitAssertion(() =>
        {
            Assert.That(CUiSys.TryGetUiState<ADTCargoConsoleInterfaceState>(ToClientUid(console), ADTCargoOrderConsoleUiKey.Key, out var state), Is.True);
            Assert.That(state!.Reputation, Is.EquivalentTo(defaults));
        });
        await Server.WaitAssertion(() => Assert.That(SEntMan.HasComponent<StationCargoReputationComponent>(station), Is.False));
    }

    [Test]
    public async Task OnlyCompleteLabelledActiveBountyAwardsReputationOnce()
    {
        await Server.WaitAssertion(() =>
        {
            var station = CreateStation();
            var otherStation = CreateStation();
            var bounty = AddTestBounty(station);
            Assert.That(bounty.Accepted, Is.False);
            Assert.That(bounty.CompletionDeadline, Is.Not.Null);
            var database = SComp<ADTCargoBountyDatabaseComponent>(station);
            var (crate, _) = CreateBountyCrate(station, bounty, attachLabel: true, papers: 1);
            var (unlabelledCrate, looseLabel) = CreateBountyCrate(station, bounty, attachLabel: false, papers: 2);

            Assert.That(_cargo.AdtIsBountyComplete(crate, bounty), Is.False);
            Assert.That(_cargo.AdtIsBountyComplete(unlabelledCrate, bounty), Is.False,
                "An unaccepted contract must not be completed by its manifest.");
            RaiseSold(station, crate, unlabelledCrate, looseLabel);
            Assert.That(_cargo.GetCorporationReputation(station, TestCorporation), Is.Zero);
            Assert.That(database.Bounties.Any(b => b.Id == bounty.Id), Is.True);
            Assert.That(database.History, Is.Empty);

            InsertPaper(crate);
            RaiseSold(station, crate);
            Assert.That(_cargo.GetCorporationReputation(station, TestCorporation), Is.Zero);
            Assert.That(database.Bounties.Any(b => b.Id == bounty.Id), Is.True);
            Assert.That(database.History, Is.Empty);

            bounty = AcceptTestBounty(station, bounty);
            Assert.That(_cargo.AdtIsBountyComplete(crate, bounty), Is.True);
            Assert.That(_cargo.AdtIsBountyComplete(unlabelledCrate, bounty), Is.True);
            RaiseSold(station, crate);
            Assert.That(_cargo.GetCorporationReputation(station, TestCorporation), Is.EqualTo(bounty.ReputationReward));
            AssertOtherCargoReputation(station, bounty.Corporation);
            AssertInitialCargoReputation(otherStation);
            Assert.That(database.Bounties.Any(b => b.Id == bounty.Id), Is.False);
            Assert.That(database.History.Single().Id, Is.EqualTo(bounty.Id));
            Assert.That(database.History.Single().Corporation, Is.EqualTo(bounty.Corporation));
            Assert.That(database.History.Single().Result, Is.EqualTo(ADTCargoBountyHistoryData.BountyResult.Completed));
            Assert.That(database.History.Single().ReputationChange, Is.EqualTo(bounty.ReputationReward));
            Assert.That(database.Bounties, Has.Count.EqualTo(1), "Completion should replenish the contract slot.");

            RaiseSold(station, crate);
            RaiseSold(station, unlabelledCrate, looseLabel);
            Assert.That(_cargo.GetCorporationReputation(station, TestCorporation), Is.EqualTo(120));
            Assert.That(database.History, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public async Task NestedBountyContentsExcludeAdtAndVanillaManifests()
    {
        await Server.WaitAssertion(() =>
        {
            var station = CreateStation();
            var bounty = AddAcceptedTestBounty(station);
            var (crate, _) = CreateBountyCrate(station, bounty, attachLabel: true, papers: 0);
            var nestedCrate = SEntMan.SpawnEntity("CrateGenericSteel", MapData.GridCoords);
            Assert.That(_storage.Insert(nestedCrate, crate), Is.True);

            var adtManifest = SEntMan.SpawnEntity("PaperCargoBountyManifest", MapData.GridCoords);
            _cargo.AdtSetupBountyLabel(adtManifest, station, bounty);
            Assert.That(_storage.Insert(adtManifest, nestedCrate), Is.True);
            var vanillaManifest = SEntMan.SpawnEntity("PaperCargoBountyManifest", MapData.GridCoords);
            SEntMan.EnsureComponent<CargoBountyLabelComponent>(vanillaManifest);
            Assert.That(_storage.Insert(vanillaManifest, nestedCrate), Is.True);

            var nestedPaper = SEntMan.SpawnEntity("Paper", MapData.GridCoords);
            Assert.That(_storage.Insert(nestedPaper, nestedCrate), Is.True);
            Assert.That(_cargo.IsBountyComplete(crate, out _), Is.False);

            var paper = SEntMan.SpawnEntity("Paper", MapData.GridCoords);
            Assert.That(_storage.Insert(paper, crate), Is.True);
            Assert.That(_cargo.IsBountyComplete(crate, out var matched), Is.True);
            Assert.That(matched, Is.EquivalentTo(new[] { nestedPaper, paper }));
            Assert.That(_cargo.IsBountyComplete(crate, out var repeated), Is.True);
            Assert.That(repeated, Is.EquivalentTo(matched));
        });
    }

    [Test]
    public async Task CompletedBountyBeyondOldCapCreditsOnceWithoutDuplicateCredit()
    {
        await Server.WaitAssertion(() =>
        {
            var station = CreateStation();
            Assert.That(_cargo.TryAddCargoReputation(station, TestCorporation, 940), Is.True);
            var bounty = AddAcceptedTestBounty(station);
            var (crate, _) = CreateBountyCrate(station, bounty, attachLabel: true, papers: 2);
            RaiseSold(station, crate);
            Assert.That(_cargo.GetCorporationReputation(station, TestCorporation), Is.EqualTo(1060));
            Assert.That(SComp<ADTCargoBountyDatabaseComponent>(station).History.Single().ReputationChange, Is.EqualTo(120));

            var next = AcceptTestBounty(station, SComp<ADTCargoBountyDatabaseComponent>(station).Bounties.Single());
            var (nextCrate, _) = CreateBountyCrate(station, next, attachLabel: true, papers: 2);
            RaiseSold(station, nextCrate);
            RaiseSold(station, nextCrate);
            var expected = 1060 + next.ReputationReward;
            Assert.That(_cargo.GetCorporationReputation(station, TestCorporation), Is.EqualTo(expected));
            var history = SComp<ADTCargoBountyDatabaseComponent>(station).History;
            Assert.That(history, Has.Count.EqualTo(2));
            Assert.That(history.All(b => b.Result == ADTCargoBountyHistoryData.BountyResult.Completed), Is.True);
            Assert.That(history.Single(b => b.Id == next.Id).ReputationChange, Is.EqualTo(next.ReputationReward));
        });
    }

    [Test]
    public async Task FreezingViaBountyUiExtendsDeadlineWithoutRemovingContract()
    {
        var (station, console) = await SetupConsole("ADTComputerCargoBounty");
        ADTCargoBountyData bounty = default;
        await Server.WaitAssertion(() => bounty = AddTestBounty(station));

        await Activate();
        Assert.That(IsUiOpen(ADTCargoBountyConsoleUiKey.Key), Is.True);
        await SendBui(ADTCargoBountyConsoleUiKey.Key, new ADTBountyFreezeMessage(bounty.Id, bounty.InstanceId, FromServer(station)));
        await Server.WaitAssertion(() =>
        {
            var database = SComp<ADTCargoBountyDatabaseComponent>(station);
            var frozen = database.Bounties.Single();
            Assert.That(frozen.Id, Is.EqualTo(bounty.Id));
            Assert.That(frozen.Accepted, Is.False);
            Assert.That(frozen.CompletionDeadline, Is.EqualTo(bounty.CompletionDeadline + database.FreezeDuration));
            Assert.That(database.History, Is.Empty);
            Assert.That(database.NextFreezeTime, Is.GreaterThan(STiming.CurTime));
        });

        await SendBui(ADTCargoBountyConsoleUiKey.Key, new ADTBountyFreezeMessage(bounty.Id, bounty.InstanceId, FromServer(station)));
        await Server.WaitAssertion(() =>
        {
            var database = SComp<ADTCargoBountyDatabaseComponent>(station);
            Assert.That(database.Bounties.Single().CompletionDeadline,
                Is.EqualTo(bounty.CompletionDeadline + database.FreezeDuration),
                "The freeze cooldown must block a second freeze.");
        });
        await AssertContractViews([Target!.Value], [], bounty with
        {
            CompletionDeadline = bounty.CompletionDeadline + SComp<ADTCargoBountyDatabaseComponent>(station).FreezeDuration,
        }, active: true, freezeCooldown: true);
    }

    [Test]
    public async Task AcceptingBountyPrintsOnceAndUpdatesEveryOpenStationWindow()
    {
        var (station, console) = await SetupConsole("ADTComputerCargoBounty");
        var firstBountyConsole = Target!.Value;
        ADTCargoBountyData bounty = default;
        var balance = 0;
        var deadline = TimeSpan.Zero;
        await Server.WaitAssertion(() =>
        {
            bounty = AddRandomBountyFor(station, TestCorporation);
            Assert.That(bounty.CompletionDeadline, Is.Not.Null);
            AssertTimedBountyReward(bounty);
            deadline = bounty.CompletionDeadline!.Value;
            balance = _cargo.GetBalanceFromAccount(station, CargoAccount);
        });
        await Activate();
        var secondBountyConsole = await SetupAdditionalConsole("ADTComputerCargoBounty", ADTCargoBountyConsoleUiKey.Key);
        var firstSupplyConsole = await SetupAdditionalConsole("ADTComputerCargoOrders", ADTCargoOrderConsoleUiKey.Key);
        var secondSupplyConsole = await SetupAdditionalConsole("ADTComputerCargoOrders", ADTCargoOrderConsoleUiKey.Key);
        NetEntity[] bountyConsoles = [firstBountyConsole, secondBountyConsole];
        NetEntity[] supplyConsoles = [firstSupplyConsole, secondSupplyConsole];

        await SendBui(ADTCargoBountyConsoleUiKey.Key, new ADTBountyPrintLabelMessage(bounty.Id, bounty.InstanceId, bounty.PromotionId, FromServer(station)), firstBountyConsole);
        await SendBui(ADTCargoOrderConsoleUiKey.Key, new ADTBountyPrintLabelMessage(bounty.Id, bounty.InstanceId, bounty.PromotionId, FromServer(station)), firstSupplyConsole);
        await SendBui(ADTCargoOrderConsoleUiKey.Key, new ADTBountyFreezeMessage(bounty.Id, bounty.InstanceId, FromServer(station)), firstSupplyConsole);
        await Server.WaitAssertion(() =>
        {
            Assert.That(GetPrintedBountyLabels(station, bounty.Id), Is.Empty);
            var pending = SComp<ADTCargoBountyDatabaseComponent>(station).Bounties.Single();
            Assert.That(pending.Accepted, Is.False);
            Assert.That(pending.CompletionDeadline, Is.EqualTo(deadline));
        });

        await SendBui(ADTCargoBountyConsoleUiKey.Key, new ADTBountyAcceptMessage(bounty.Id, bounty.InstanceId), firstBountyConsole);
        await Server.WaitAssertion(() =>
        {
            var database = SComp<ADTCargoBountyDatabaseComponent>(station);
            var accepted = database.Bounties.Single();
            Assert.That(accepted.CompletionDeadline, Is.EqualTo(deadline),
                "Accepting a contract must keep its initial deadline.");
            Assert.That(accepted, Is.EqualTo(bounty with { Accepted = true }));
            bounty = accepted;
            Assert.That(database.History, Is.Empty);
            Assert.That(GetPrintedBountyLabels(station, bounty.Id), Has.Length.EqualTo(1));
            Assert.That(SComp<ADTCargoBountyConsoleComponent>(console).NextPrintTime, Is.GreaterThan(STiming.CurTime));
            Assert.That(SComp<StationCargoOrderDatabaseComponent>(station).AllOrders, Is.Empty);
            Assert.That(_cargo.GetBalanceFromAccount(station, CargoAccount), Is.EqualTo(balance));
            Assert.That(_cargo.GetCorporationReputation(station, bounty.Corporation), Is.Zero);
            var label = GetPrintedBountyLabels(station, bounty.Id).Single();
            Assert.That(SComp<MetaDataComponent>(label).EntityPrototype?.ID, Is.EqualTo("PaperCargoBountyManifest"));
            var content = SComp<PaperComponent>(label).Content;
            Assert.That(content, Does.Contain(_localization.GetString("bounty-console-manifest-reward", ("reward", bounty.Reward))));
        });
        await AssertContractViews(bountyConsoles, supplyConsoles, bounty, active: true);

        await SendBui(ADTCargoBountyConsoleUiKey.Key, new ADTBountyAcceptMessage(bounty.Id, bounty.InstanceId), secondBountyConsole);
        await Server.WaitAssertion(() => SComp<ADTCargoBountyConsoleComponent>(console).NextPrintTime = TimeSpan.Zero);
        await SendBui(ADTCargoBountyConsoleUiKey.Key, new ADTBountyAcceptMessage(bounty.Id, bounty.InstanceId), firstBountyConsole);
        await Server.WaitAssertion(() =>
        {
            Assert.That(GetPrintedBountyLabels(station, bounty.Id), Has.Length.EqualTo(1));
            Assert.That(SComp<ADTCargoBountyDatabaseComponent>(station).Bounties.Single().CompletionDeadline, Is.EqualTo(deadline),
                "Replayed acceptance must not restart the deadline.");
        });

        await SendBui(ADTCargoOrderConsoleUiKey.Key, new ADTBountyPrintLabelMessage(bounty.Id, bounty.InstanceId, bounty.PromotionId, FromServer(station)), firstSupplyConsole);
        await Server.WaitAssertion(() =>
        {
            var labels = GetPrintedBountyLabels(station, bounty.Id);
            Assert.That(labels, Has.Length.EqualTo(2));
            Assert.That(labels.Select(label => SComp<MetaDataComponent>(label).EntityPrototype?.ID),
                Is.All.EqualTo("PaperCargoBountyManifest"));
            Assert.That(SComp<PaperComponent>(labels[0]).Content, Is.EqualTo(SComp<PaperComponent>(labels[1]).Content));
            Assert.That(SComp<ADTCargoBountyDatabaseComponent>(station).Bounties.Single().CompletionDeadline, Is.EqualTo(deadline),
                "Reprinting must preserve the original deadline.");
        });
        await SendBui(ADTCargoOrderConsoleUiKey.Key, new ADTBountyPrintLabelMessage(bounty.Id, bounty.InstanceId, bounty.PromotionId, FromServer(station)), firstSupplyConsole);
        await Server.WaitAssertion(() =>
        {
            Assert.That(GetPrintedBountyLabels(station, bounty.Id), Has.Length.EqualTo(2),
                "An explicit reprint still obeys the supply printer cooldown.");
            var database = SComp<ADTCargoBountyDatabaseComponent>(station);
            Assert.That(_cargo.TryAddCargoReputation(station, bounty.Corporation, -500), Is.True);
            Assert.That(_cargo.AdtTryRemoveBounty((station, database), bounty, false), Is.True);
            var history = database.History.Single();
            Assert.That(history.Reward, Is.EqualTo(bounty.Reward));
            Assert.That(history.RiskBonus, Is.EqualTo(bounty.RiskBonus));
            AssertOtherCargoReputation(station, bounty.Corporation);
            Assert.That(_cargo.GetCorporationReputation(station, bounty.Corporation), Is.EqualTo(-380));
            var next = AddRandomBountyFor(station, TestCorporation);
            AssertTimedBountyReward(next);
        });
    }

    [Test]
    public async Task AcceptanceChecksActorAccessCooldownAndUsableManifestBeforeCommitting()
    {
        var (station, console) = await SetupConsole("ADTComputerCargoBounty");
        ADTCargoBountyData bounty = default;
        var deadline = TimeSpan.Zero;
        await Server.WaitAssertion(() =>
        {
            bounty = AddTestBounty(station);
            Assert.That(bounty.CompletionDeadline, Is.Not.Null);
            deadline = bounty.CompletionDeadline!.Value;
        });
        await Activate();
        await SendBui(ADTCargoBountyConsoleUiKey.Key, new ADTBountyAcceptMessage("missing-contract", "missing-instance"));
        await Server.WaitAssertion(() =>
        {
            SEntMan.EventBus.RaiseLocalEvent(console, new ADTBountyAcceptMessage(bounty.Id, bounty.InstanceId) { UiKey = ADTCargoBountyConsoleUiKey.Key });
            Assert.That(SComp<ADTCargoBountyDatabaseComponent>(station).Bounties.Single().Accepted, Is.False);
            Assert.That(SComp<ADTCargoBountyDatabaseComponent>(station).Bounties.Single().CompletionDeadline, Is.EqualTo(deadline));
            Assert.That(GetPrintedBountyLabels(station, bounty.Id), Is.Empty);
            var reader = SEntMan.EnsureComponent<AccessReaderComponent>(console);
            _accessReader.TrySetAccesses((console, reader), new List<ProtoId<AccessLevelPrototype>> { "Cargo" });
        });
        await SendBui(ADTCargoBountyConsoleUiKey.Key, new ADTBountyAcceptMessage(bounty.Id, bounty.InstanceId));
        await Server.WaitAssertion(() =>
        {
            Assert.That(SComp<ADTCargoBountyDatabaseComponent>(station).Bounties.Single().Accepted, Is.False);
            Assert.That(SComp<ADTCargoBountyDatabaseComponent>(station).Bounties.Single().CompletionDeadline, Is.EqualTo(deadline));
            Assert.That(GetPrintedBountyLabels(station, bounty.Id), Is.Empty);
            SEntMan.RemoveComponent<AccessReaderComponent>(console);
            SComp<ADTCargoBountyConsoleComponent>(console).NextPrintTime = STiming.CurTime + TimeSpan.FromMinutes(1);
        });
        await SendBui(ADTCargoBountyConsoleUiKey.Key, new ADTBountyAcceptMessage(bounty.Id, bounty.InstanceId));
        await Server.WaitAssertion(() =>
        {
            Assert.That(SComp<ADTCargoBountyDatabaseComponent>(station).Bounties.Single().Accepted, Is.False);
            Assert.That(SComp<ADTCargoBountyDatabaseComponent>(station).Bounties.Single().CompletionDeadline, Is.EqualTo(deadline));
            Assert.That(GetPrintedBountyLabels(station, bounty.Id), Is.Empty);
            var printer = SComp<ADTCargoBountyConsoleComponent>(console);
            printer.NextPrintTime = TimeSpan.Zero;
            printer.BountyLabelId = "Paper";
        });
        await SendBui(ADTCargoBountyConsoleUiKey.Key, new ADTBountyAcceptMessage(bounty.Id, bounty.InstanceId));
        await Server.WaitAssertion(() =>
        {
            Assert.That(SComp<ADTCargoBountyDatabaseComponent>(station).Bounties.Single().Accepted, Is.False);
            Assert.That(SComp<ADTCargoBountyDatabaseComponent>(station).Bounties.Single().CompletionDeadline, Is.EqualTo(deadline));
            Assert.That(GetPrintedBountyLabels(station, bounty.Id), Is.Empty);
            Assert.That(SComp<ADTCargoBountyConsoleComponent>(console).NextPrintTime, Is.EqualTo(TimeSpan.Zero));
            SComp<ADTCargoBountyConsoleComponent>(console).BountyLabelId = "PaperCargoBountyManifest";
        });
        await SendBui(ADTCargoBountyConsoleUiKey.Key, new ADTBountyAcceptMessage(bounty.Id, bounty.InstanceId));
        await Server.WaitAssertion(() =>
        {
            var accepted = SComp<ADTCargoBountyDatabaseComponent>(station).Bounties.Single();
            Assert.That(accepted.Accepted, Is.True);
            Assert.That(accepted.CompletionDeadline, Is.EqualTo(deadline));
            Assert.That(GetPrintedBountyLabels(station, bounty.Id), Has.Length.EqualTo(1));
        });
    }

    [Test]
    public async Task AcceptedContractCanBeFrozenAndCompletedFromSupply()
    {
        var (station, _) = await SetupConsole("ADTComputerCargoBounty");
        var bountyConsole = Target!.Value;
        ADTCargoBountyData bounty = default;
        EntityUid crate = default;
        EntityUid otherStation = default;
        var initialDeadline = TimeSpan.Zero;
        await Server.WaitAssertion(() =>
        {
            bounty = AddTestBounty(station);
            Assert.That(bounty.CompletionDeadline, Is.Not.Null);
            initialDeadline = bounty.CompletionDeadline!.Value;
            otherStation = CreateStation();
        });
        await Activate();
        var supplyConsole = await SetupAdditionalConsole("ADTComputerCargoOrders", ADTCargoOrderConsoleUiKey.Key);
        var secondSupplyConsole = await SetupAdditionalConsole("ADTComputerCargoOrders", ADTCargoOrderConsoleUiKey.Key);
        NetEntity[] supplyConsoles = [supplyConsole, secondSupplyConsole];
        await SendBui(ADTCargoBountyConsoleUiKey.Key, new ADTBountyAcceptMessage(bounty.Id, bounty.InstanceId), bountyConsole);
        await Server.WaitAssertion(() => bounty = SComp<ADTCargoBountyDatabaseComponent>(station).Bounties.Single());
        await AssertContractViews([bountyConsole], supplyConsoles, bounty, active: true);
        await Server.WaitAssertion(() =>
        {
            var label = GetPrintedBountyLabels(station, bounty.Id).Single();
            crate = CreateCrateWithLabel(label);
            Assert.That(_cargo.AdtIsBountyComplete(crate, out _), Is.True,
                "The paper issued by acceptance must remain a working cargo bounty label.");
        });

        await SendBui(ADTCargoOrderConsoleUiKey.Key, new ADTBountyFreezeMessage(bounty.Id, bounty.InstanceId, FromServer(station)), supplyConsole);
        await Server.WaitAssertion(() =>
        {
            var database = SComp<ADTCargoBountyDatabaseComponent>(station);
            var frozen = database.Bounties.Single();
            Assert.That(frozen.Id, Is.EqualTo(bounty.Id));
            Assert.That(frozen.Accepted, Is.True);
            Assert.That(frozen.CompletionDeadline, Is.EqualTo(initialDeadline + database.FreezeDuration));
            Assert.That(frozen.RiskBonus, Is.EqualTo(bounty.RiskBonus));
            Assert.That(frozen.Reward, Is.EqualTo(bounty.Reward));
            Assert.That(database.NextFreezeTime, Is.GreaterThan(STiming.CurTime));
            Assert.That(database.History, Is.Empty);
            Assert.That(_cargo.GetCorporationReputation(station, TestCorporation), Is.Zero);
            bounty = frozen;
        });
        await AssertContractViews([bountyConsole], supplyConsoles, bounty, active: true, freezeCooldown: true);

        await SendBui(ADTCargoOrderConsoleUiKey.Key, new ADTBountyFreezeMessage(bounty.Id, bounty.InstanceId, FromServer(station)), secondSupplyConsole);
        await Server.WaitAssertion(() =>
        {
            var database = SComp<ADTCargoBountyDatabaseComponent>(station);
            Assert.That(database.Bounties.Single().CompletionDeadline, Is.EqualTo(bounty.CompletionDeadline),
                "The shared freeze cooldown must block a second freeze from another supply console.");
        });

        await Server.WaitAssertion(() => RaiseSold(station, crate));
        await RunUntilSynced();
        await Server.WaitAssertion(() =>
        {
            var database = SComp<ADTCargoBountyDatabaseComponent>(station);
            var history = database.History.Single();
            Assert.That(history.Id, Is.EqualTo(bounty.Id));
            Assert.That(history.Corporation, Is.EqualTo(bounty.Corporation));
            Assert.That(history.Result, Is.EqualTo(ADTCargoBountyHistoryData.BountyResult.Completed));
            Assert.That(history.ReputationChange, Is.EqualTo(bounty.ReputationReward));
            Assert.That(history.Reward, Is.EqualTo(bounty.Reward));
            Assert.That(history.RiskBonus, Is.EqualTo(bounty.RiskBonus));
            Assert.That(database.Bounties, Has.Count.EqualTo(1));
            Assert.That(database.Bounties.Single().Id, Is.Not.EqualTo(bounty.Id));
            Assert.That(database.Bounties.Single().Accepted, Is.False);
            Assert.That(database.Bounties.Single().CompletionDeadline, Is.Not.Null,
                "A replacement contract must start its own timer on creation.");
            Assert.That(_cargo.GetCorporationReputation(station, bounty.Corporation), Is.EqualTo(bounty.ReputationReward));
            AssertOtherCargoReputation(station, bounty.Corporation);
            Assert.That(_cargo.GetCorporationReputation(otherStation, TestCorporation), Is.Zero);
            Assert.That(_cargo.AdtTryRemoveBounty((station, database), bounty, false), Is.False);
            RaiseSold(station, crate);
            Assert.That(database.History, Has.Count.EqualTo(1));
            Assert.That(_cargo.GetCorporationReputation(station, bounty.Corporation), Is.EqualTo(bounty.ReputationReward));
        });
        await AssertContractViews([bountyConsole], supplyConsoles, bounty, active: false, freezeCooldown: true);
        await SendBui(ADTCargoOrderConsoleUiKey.Key, new ADTBountyPrintLabelMessage(bounty.Id, bounty.InstanceId, bounty.PromotionId, FromServer(station)), supplyConsole);
        await Server.WaitAssertion(() => Assert.That(GetPrintedBountyLabels(station, bounty.Id), Has.Length.EqualTo(1),
            "A completed contract can no longer be reprinted."));
    }

    [TestCase(0, -120)]
    [TestCase(-500, -120)]
    [TestCase(1200, -120)]
    public async Task AcceptedBountyExpiresOnceWithoutRewardingItsOldLabel(int initialReputation, int expectedChange)
    {
        var (station, console) = await SetupConsole("ADTComputerCargoBounty");
        ADTCargoBountyData bounty = default;
        ADTCargoBountyData otherBounty = default;
        EntityUid otherStation = default;
        EntityUid crate = default;
        var deadline = TimeSpan.Zero;
        var balance = 0;
        await Server.WaitAssertion(() =>
        {
            var database = SComp<ADTCargoBountyDatabaseComponent>(station);
            database.Group = TimedBountyGroup;
            database.MaxBounties = 1;
            Assert.That(_cargo.AdtTryAddBounty(station, TimedBountyPrototype), Is.True);
            bounty = database.Bounties.Single();
            Assert.That(bounty.Accepted, Is.False);
            Assert.That(bounty.CompletionDeadline, Is.Not.Null, "The deadline must start when the request appears.");
            Assert.That(bounty.TimeLimit, Is.InRange(
                TimeSpan.FromMinutes(CargoSystem.BountyMinTimeMinutes),
                TimeSpan.FromMinutes(CargoSystem.BountyMaxTimeMinutes)));
            Assert.That(bounty.CompletionDeadline!.Value, Is.InRange(
                STiming.CurTime + TimeSpan.FromMinutes(CargoSystem.BountyMinTimeMinutes),
                STiming.CurTime + TimeSpan.FromMinutes(CargoSystem.BountyMaxTimeMinutes)));
            if (initialReputation != 0)
                Assert.That(_cargo.TryAddCargoReputation(station, TestCorporation, initialReputation), Is.True);
            balance = _cargo.GetBalanceFromAccount(station, CargoAccount);

            otherStation = CreateStation();
            var otherDatabase = SComp<ADTCargoBountyDatabaseComponent>(otherStation);
            otherDatabase.Group = TimedBountyGroup;
            otherDatabase.MaxBounties = 1;
            Assert.That(_cargo.AdtTryAddBounty(otherStation, TimedBountyPrototype), Is.True);
            otherBounty = otherDatabase.Bounties.Single();
        });
        await Activate();
        await Server.WaitAssertion(() =>
        {
            var database = SComp<ADTCargoBountyDatabaseComponent>(station);
            bounty = database.Bounties.Single() with
            {
                ReputationReward = 120,
                TimeLimit = TimeSpan.FromSeconds(5),
                CompletionDeadline = STiming.CurTime + TimeSpan.FromSeconds(5),
            };
            database.Bounties[0] = bounty;
            deadline = bounty.CompletionDeadline!.Value;
        });

        await SendBui(ADTCargoBountyConsoleUiKey.Key, new ADTBountyAcceptMessage(bounty.Id, bounty.InstanceId));
        await Server.WaitAssertion(() =>
        {
            var accepted = SComp<ADTCargoBountyDatabaseComponent>(station).Bounties.Single();
            Assert.That(accepted.Accepted, Is.True);
            Assert.That(accepted.CompletionDeadline, Is.EqualTo(deadline),
                "Accepting a contract must keep its initial deadline.");
            bounty = accepted;
            var label = GetPrintedBountyLabels(station, bounty.Id).Single();
            crate = CreateCrateWithLabel(label);
            Assert.That(_cargo.AdtIsBountyComplete(crate, out _), Is.True);
        });
        await RunSeconds(1);
        await Server.WaitAssertion(() =>
        {
            var database = SComp<ADTCargoBountyDatabaseComponent>(station);
            Assert.That(STiming.CurTime, Is.LessThan(deadline));
            Assert.That(database.Bounties.Single(), Is.EqualTo(bounty));
            Assert.That(database.History, Is.Empty);
            Assert.That(_cargo.GetCorporationReputation(station, TestCorporation), Is.EqualTo(initialReputation));
        });

        await RunSeconds(5);
        await Server.WaitAssertion(() =>
        {
            var database = SComp<ADTCargoBountyDatabaseComponent>(station);
            var history = database.History.Single();
            Assert.That(STiming.CurTime, Is.GreaterThan(deadline));
            Assert.That(history.Id, Is.EqualTo(bounty.Id));
            Assert.That(history.Bounty, Is.EqualTo(bounty.Bounty));
            Assert.That(history.Corporation, Is.EqualTo(bounty.Corporation));
            Assert.That(history.Result, Is.EqualTo(ADTCargoBountyHistoryData.BountyResult.Failed));
            Assert.That((int) history.Result, Is.EqualTo(2));
            Assert.That(history.ReputationChange, Is.EqualTo(expectedChange));
            Assert.That(history.Timestamp, Is.InRange(deadline, STiming.CurTime));
            Assert.That(database.Bounties, Has.Count.EqualTo(1));
            Assert.That(database.Bounties.Single().Id, Is.Not.EqualTo(bounty.Id));
            Assert.That(database.Bounties.Single().Accepted, Is.False);
            Assert.That(database.Bounties.Single().CompletionDeadline, Is.Not.Null,
                "The replacement request must also have a deadline.");
            Assert.That(_cargo.GetCorporationReputation(station, TestCorporation), Is.EqualTo(initialReputation + expectedChange));
            AssertOtherCargoReputation(station, bounty.Corporation);
            Assert.That(history.Reward, Is.EqualTo(bounty.Reward));
            Assert.That(history.RiskBonus, Is.EqualTo(bounty.RiskBonus));
            Assert.That(_cargo.GetCorporationReputation(otherStation, TestCorporation), Is.Zero);
            var otherDatabase = SComp<ADTCargoBountyDatabaseComponent>(otherStation);
            Assert.That(otherDatabase.Bounties.Single(), Is.EqualTo(otherBounty));
            Assert.That(otherDatabase.History, Is.Empty);
            Assert.That(_cargo.AdtIsBountyComplete(crate, out _), Is.False);
            Assert.That(_cargo.AdtTryRemoveBounty((station, database), bounty, true), Is.False);
            RaiseSold(station, crate);
            Assert.That(database.History, Has.Count.EqualTo(1));
            Assert.That(_cargo.GetCorporationReputation(station, TestCorporation), Is.EqualTo(initialReputation + expectedChange));
            Assert.That(_cargo.GetBalanceFromAccount(station, CargoAccount), Is.EqualTo(balance));
        });
        await RunSeconds(6);
        await Server.WaitAssertion(() =>
        {
            var database = SComp<ADTCargoBountyDatabaseComponent>(station);
            Assert.That(database.History, Has.Count.EqualTo(1), "Later updates must not repeat the failure penalty.");
            Assert.That(database.Bounties.Single().CompletionDeadline, Is.Not.Null);
            Assert.That(_cargo.GetCorporationReputation(station, TestCorporation), Is.EqualTo(initialReputation + expectedChange));
            Assert.That(SComp<ADTCargoBountyDatabaseComponent>(otherStation).History, Is.Empty);
        });
        await RunUntilSynced();
        await Client.WaitAssertion(() =>
        {
            Assert.That(CUiSys.TryGetUiState<ADTCargoBountyConsoleState>(ToClientUid(console), ADTCargoBountyConsoleUiKey.Key, out var state), Is.True);
            Assert.That(state!.Bounties.All(data => data.Id != bounty.Id), Is.True);
            Assert.That(state.History.Single().Result, Is.EqualTo(ADTCargoBountyHistoryData.BountyResult.Failed));
            Assert.That(state.History.Single().ReputationChange, Is.EqualTo(expectedChange));
        });
    }

    [Test]
    public async Task ExpiredUnacceptedBountyIsReplacedWithoutReputationPenalty()
    {
        var (station, console) = await SetupConsole("ADTComputerCargoBounty");
        ADTCargoBountyData bounty = default;
        var deadline = TimeSpan.Zero;
        await Server.WaitAssertion(() =>
        {
            var database = SComp<ADTCargoBountyDatabaseComponent>(station);
            database.Group = TimedBountyGroup;
            database.MaxBounties = 1;
            Assert.That(_cargo.AdtTryAddBounty(station, TimedBountyPrototype), Is.True);
            bounty = database.Bounties.Single();
            Assert.That(bounty.Accepted, Is.False);
            Assert.That(bounty.CompletionDeadline, Is.Not.Null);
            Assert.That(_cargo.TryAddCargoReputation(station, TestCorporation, 120), Is.True);
        });
        await Activate();
        await Server.WaitAssertion(() =>
        {
            var database = SComp<ADTCargoBountyDatabaseComponent>(station);
            bounty = database.Bounties.Single() with
            {
                ReputationReward = 120,
                TimeLimit = TimeSpan.FromSeconds(5),
                CompletionDeadline = STiming.CurTime + TimeSpan.FromSeconds(5),
            };
            database.Bounties[0] = bounty;
            deadline = bounty.CompletionDeadline!.Value;
        });
        await RunSeconds(6);
        await Server.WaitAssertion(() =>
        {
            var database = SComp<ADTCargoBountyDatabaseComponent>(station);
            Assert.That(STiming.CurTime, Is.GreaterThan(deadline));
            Assert.That(database.History, Is.Empty, "An expired unaccepted request must not create failure history.");
            Assert.That(database.Bounties, Has.Count.EqualTo(1));
            var replacement = database.Bounties.Single();
            Assert.That(replacement.Id, Is.Not.EqualTo(bounty.Id));
            Assert.That(replacement.Accepted, Is.False);
            Assert.That(replacement.CompletionDeadline, Is.Not.Null);
            Assert.That(replacement.CompletionDeadline!.Value, Is.GreaterThan(STiming.CurTime));
            Assert.That(_cargo.GetCorporationReputation(station, TestCorporation), Is.EqualTo(120));
            Assert.That(_cargo.AdtTryRemoveBounty((station, database), bounty, false), Is.False);
            Assert.That(database.History, Is.Empty);
        });
        await RunUntilSynced();
        await Client.WaitAssertion(() =>
        {
            Assert.That(CUiSys.TryGetUiState<ADTCargoBountyConsoleState>(ToClientUid(console), ADTCargoBountyConsoleUiKey.Key, out var state), Is.True);
            Assert.That(state!.Bounties.All(data => data.Id != bounty.Id), Is.True);
            Assert.That(state.History, Is.Empty);
        });
    }

    [Test]
    public async Task ExpiredUnacceptedBountiesRecycleIdentifiers()
    {
        EntityUid station = default;
        (List<int> Pool, List<int> Saved) pool = default;
        await Server.WaitAssertion(() =>
        {
            station = CreateStation();
            var database = SComp<ADTCargoBountyDatabaseComponent>(station);
            database.Group = TimedBountyGroup;
            database.MaxBounties = 1;
            pool = OverrideBountyIdPool(42);
            Assert.That(_cargo.AdtTryAddBounty(station, TimedBountyPrototype), Is.True);
            Assert.That(pool.Pool, Is.Empty);
            Assert.That(database.Bounties.Single().Id, Is.EqualTo("NT042"));
        });

        try
        {
            var previous = default(ADTCargoBountyData);
            for (var cycle = 0; cycle < 3; cycle++)
            {
                await Server.WaitAssertion(() =>
                {
                    var database = SComp<ADTCargoBountyDatabaseComponent>(station);
                    previous = database.Bounties.Single();
                    Assert.That(previous.Accepted, Is.False);
                    Assert.That(previous.Id, Is.EqualTo("NT042"));
                    database.Bounties[0] = previous with
                    {
                        TimeLimit = TimeSpan.FromSeconds(5),
                        CompletionDeadline = STiming.CurTime - TimeSpan.FromSeconds(1),
                    };
                });
                await RunTicks(2);
                await Server.WaitAssertion(() =>
                {
                    var database = SComp<ADTCargoBountyDatabaseComponent>(station);
                    Assert.That(database.Bounties, Has.Count.EqualTo(1));
                    var replacement = database.Bounties.Single();
                    Assert.That(replacement.Id, Is.EqualTo("NT042"));
                    Assert.That(replacement.InstanceId, Is.Not.EqualTo(previous.InstanceId));
                    Assert.That(replacement.Accepted, Is.False);
                    Assert.That(replacement.CompletionDeadline, Is.GreaterThan(STiming.CurTime));
                    Assert.That(pool.Pool, Is.Empty);
                });
            }
        }
        finally
        {
            await Server.WaitAssertion(() =>
            {
                var database = SComp<ADTCargoBountyDatabaseComponent>(station);
                database.MaxBounties = 0;
                database.Bounties.Clear();
                RestoreBountyIdPool(pool);
            });
        }
    }

    [Test]
    public async Task EmptyIdentifierPoolSkipsBountyCreationWithoutInvalidIds()
    {
        await Server.WaitAssertion(() =>
        {
            var station = CreateStation();
            var database = SComp<ADTCargoBountyDatabaseComponent>(station);
            database.Group = TimedBountyGroup;
            database.MaxBounties = 1;
            var vanillaDatabase = SComp<StationCargoBountyDatabaseComponent>(station);
            var pool = OverrideBountyIdPool();
            try
            {
                Assert.That(_cargo.AdtTryAddBounty(station, TimedBountyPrototype), Is.False);
                _cargo.AdtFillBountyDatabase(station);
                Assert.That(database.Bounties, Is.Empty);

                vanillaDatabase.MaxBounties = 1;
                Assert.That(_cargo.TryAddBounty(station, TimedBountyPrototype), Is.False);
                Assert.That(vanillaDatabase.Bounties, Is.Empty);

                pool.Pool.Add(500);
                Assert.That(_cargo.AdtTryAddBounty(station, TimedBountyPrototype), Is.True);
                var created = database.Bounties.Single();
                Assert.That(created.Id, Is.EqualTo("NT500"));
                Assert.That(created.InstanceId, Is.Not.Empty);
            }
            finally
            {
                database.MaxBounties = 0;
                database.Bounties.Clear();
                vanillaDatabase.MaxBounties = 0;
                vanillaDatabase.Bounties.Clear();
                RestoreBountyIdPool(pool);
            }
        });
    }

    [Test]
    public async Task StaleManifestDoesNotCompleteReplacementWithSameId()
    {
        await Server.WaitAssertion(() =>
        {
            var station = CreateStation();
            var database = SComp<ADTCargoBountyDatabaseComponent>(station);
            var pool = OverrideBountyIdPool(42);
            try
            {
                var replacement = CompleteTestBountyAndGetReplacement(station, out _, out var oldCrate);
                replacement = AcceptTestBounty(station, replacement);

                var reputation = _cargo.GetCorporationReputation(station, TestCorporation);
                Assert.That(_cargo.AdtIsBountyComplete(oldCrate, out _), Is.False);
                RaiseSold(station, oldCrate);
                Assert.That(database.History, Has.Count.EqualTo(1));
                Assert.That(_cargo.GetCorporationReputation(station, TestCorporation), Is.EqualTo(reputation));
                Assert.That(database.Bounties.Single(), Is.EqualTo(replacement),
                    "The old manifest must not complete the replacement contract.");

                var (replacementCrate, _) = CreateBountyCrate(station, replacement, attachLabel: true, papers: 2);
                RaiseSold(station, replacementCrate);
                Assert.That(database.History, Has.Count.EqualTo(2));
                Assert.That(database.History.Last().Result, Is.EqualTo(ADTCargoBountyHistoryData.BountyResult.Completed));
                Assert.That(_cargo.GetCorporationReputation(station, TestCorporation),
                    Is.EqualTo(reputation + replacement.ReputationReward));
            }
            finally
            {
                database.MaxBounties = 0;
                database.Bounties.Clear();
                RestoreBountyIdPool(pool);
            }
        });
    }

    [Test]
    public async Task StaleBountyUiMessagesDoNotModifyReplacementInstance()
    {
        var (station, console) = await SetupConsole("ADTComputerCargoBounty");
        var bountyConsole = Target!.Value;
        ADTCargoBountyData oldBounty = default;
        ADTCargoBountyData replacement = default;
        EntityUid otherStation = default;
        (List<int> Pool, List<int> Saved) pool = default;
        await Server.WaitAssertion(() =>
        {
            pool = OverrideBountyIdPool(42);
            replacement = CompleteTestBountyAndGetReplacement(station, out var completed, out _);
            oldBounty = completed;
            otherStation = CreateStation();
        });

        await Activate();
        var supplyConsole = await SetupAdditionalConsole("ADTComputerCargoOrders", ADTCargoOrderConsoleUiKey.Key);
        try
        {
            await SendBui(ADTCargoBountyConsoleUiKey.Key,
                new ADTBountyAcceptMessage(oldBounty.Id, oldBounty.InstanceId), bountyConsole);
            await SendBui(ADTCargoOrderConsoleUiKey.Key,
                new ADTBountyPrintLabelMessage(oldBounty.Id, oldBounty.InstanceId,
                    oldBounty.PromotionId, FromServer(station)), supplyConsole);
            await SendBui(ADTCargoOrderConsoleUiKey.Key,
                new ADTBountyFreezeMessage(oldBounty.Id, oldBounty.InstanceId, FromServer(station)), supplyConsole);
            await Server.WaitAssertion(() =>
            {
                var database = SComp<ADTCargoBountyDatabaseComponent>(station);
                Assert.That(database.Bounties.Single(), Is.EqualTo(replacement),
                    "Stale UI commands must not modify the replacement contract.");
                Assert.That(SComp<ADTCargoBountyConsoleComponent>(console).NextPrintTime, Is.EqualTo(TimeSpan.Zero));
                Assert.That(database.NextFreezeTime, Is.EqualTo(TimeSpan.Zero));
                replacement = AcceptTestBounty(station, replacement);
            });

            await SendBui(ADTCargoOrderConsoleUiKey.Key,
                new ADTBountyPrintLabelMessage(oldBounty.Id, oldBounty.InstanceId,
                    oldBounty.PromotionId, FromServer(station)), supplyConsole);
            await SendBui(ADTCargoOrderConsoleUiKey.Key,
                new ADTBountyFreezeMessage(replacement.Id, replacement.InstanceId, FromServer(otherStation)), supplyConsole);
            await Server.WaitAssertion(() =>
            {
                var database = SComp<ADTCargoBountyDatabaseComponent>(station);
                Assert.That(database.Bounties.Single(), Is.EqualTo(replacement));
                Assert.That(database.NextFreezeTime, Is.EqualTo(TimeSpan.Zero),
                    "Stale and foreign-station freeze commands must not consume the freeze cooldown.");
                Assert.That(SEntMan.GetEntities().Any(entity =>
                    SEntMan.TryGetComponent<ADTCargoBountyLabelComponent>(entity, out var label) &&
                    label.InstanceId == replacement.InstanceId), Is.False,
                    "A stale print command must not create a manifest for the replacement contract.");
            });

            await SendBui(ADTCargoOrderConsoleUiKey.Key,
                new ADTBountyFreezeMessage(replacement.Id, replacement.InstanceId, FromServer(station)), supplyConsole);
            await Server.WaitAssertion(() =>
            {
                var database = SComp<ADTCargoBountyDatabaseComponent>(station);
                var frozen = database.Bounties.Single();
                Assert.That(frozen.Id, Is.EqualTo(replacement.Id));
                Assert.That(frozen.CompletionDeadline, Is.EqualTo(replacement.CompletionDeadline + database.FreezeDuration),
                    "A matching UI command must still be able to freeze the active contract.");
                Assert.That(database.NextFreezeTime, Is.GreaterThan(STiming.CurTime));
            });
        }
        finally
        {
            await Server.WaitAssertion(() =>
            {
                var database = SComp<ADTCargoBountyDatabaseComponent>(station);
                database.MaxBounties = 0;
                database.Bounties.Clear();
                RestoreBountyIdPool(pool);
            });
        }
    }

    [Test]
    public async Task VanillaBountyIdentifiersAreReleasedAndRefilled()
    {
        await Server.WaitAssertion(() =>
        {
            var station = CreateStation();
            var adtStation = CreateStation();
            var vanillaDatabase = SComp<StationCargoBountyDatabaseComponent>(station);
            var adtDatabase = SComp<ADTCargoBountyDatabaseComponent>(adtStation);
            var pool = OverrideBountyIdPool(42);
            try
            {
                vanillaDatabase.Group = VanillaBountyGroup;
                vanillaDatabase.MaxBounties = 1;
                adtDatabase.MaxBounties = 1;

                Assert.That(_cargo.AdtTryAddBounty(adtStation, BountyPrototype), Is.True);
                var adtBounty = adtDatabase.Bounties.Single();
                Assert.That(adtBounty.Id, Is.EqualTo("NT042"));
                Assert.That(pool.Pool, Is.Empty);

                Assert.That(_cargo.TryAddBounty(station, BountyPrototype), Is.False,
                    "A vanilla database must not create a contract when the shared identifier pool is empty.");
                Assert.That(vanillaDatabase.Bounties, Is.Empty);

                adtDatabase.MaxBounties = 0;
                Assert.That(_cargo.AdtTryRemoveBounty((adtStation, adtDatabase), adtBounty, true), Is.True);
                Assert.That(vanillaDatabase.Bounties, Has.Count.EqualTo(1),
                    "Releasing an ADT identifier must refill an underfilled vanilla database.");
                var first = vanillaDatabase.Bounties.Single();
                Assert.That(first.Id, Is.EqualTo("NT042"));
                Assert.That(pool.Pool, Is.Empty);

                Assert.That(_cargo.TryRemoveBounty((station, vanillaDatabase), first, true), Is.True);
                Assert.That(vanillaDatabase.Bounties, Has.Count.EqualTo(1),
                    "Removing a vanilla contract must return its identifier and refill the database.");
                var second = vanillaDatabase.Bounties.Single();
                Assert.That(second.Id, Is.EqualTo("NT042"));

                _cargo.RerollBountyDatabase((station, vanillaDatabase));
                Assert.That(vanillaDatabase.Bounties, Has.Count.EqualTo(1),
                    "Rerolling a vanilla database must return removed identifiers and refill it.");
                Assert.That(vanillaDatabase.Bounties.Single().Id, Is.EqualTo("NT042"));
                Assert.That(pool.Pool, Is.Empty);
            }
            finally
            {
                adtDatabase.MaxBounties = 0;
                adtDatabase.Bounties.Clear();
                vanillaDatabase.MaxBounties = 0;
                vanillaDatabase.Bounties.Clear();
                RestoreBountyIdPool(pool);
            }
        });
    }

    [Test]
    public async Task AutomaticOrderKeepsVanillaBehaviorForLockedCorporateProduct()
    {
        var (station, console) = await SetupConsole();
        await SetupPallet();
        await Server.WaitAssertion(() =>
        {
            var product = GetLockedMarketProduct(console);
            var orders = SComp<StationCargoOrderDatabaseComponent>(station);
            var existingEntities = SEntMan.GetEntities().ToHashSet();
            SComp<StationBankAccountComponent>(station).Accounts[CargoAccount] = 1_000_000;
            Assert.That(_cargo.CanOrderCorporateProduct(station, product), Is.False);
            Assert.That(_cargo.AddAndApproveOrder(station, product, 1, "Test requester", "Reputation test",
                "Test approver", orders, CargoAccount, (station, SComp<StationDataComponent>(station))), Is.True);
            var order = orders.AllOrders.Single();
            Assert.That(order.Product.Id, Is.EqualTo(product.ID));
            Assert.That(order.Approved, Is.True);
            Assert.That(order.OrderQuantity, Is.EqualTo(1));
            Assert.That(order.NumDispatched, Is.EqualTo(order.OrderQuantity));
            Assert.That(SEntMan.GetEntities().Count(entity => !existingEntities.Contains(entity) &&
                SComp<MetaDataComponent>(entity).EntityPrototype?.ID == product.Product.Id), Is.EqualTo(1),
                "The automatic order must spawn one locked corporate product on a working pallet.");
            Assert.That(_cargo.GetBalanceFromAccount(station, CargoAccount), Is.EqualTo(1_000_000));
        });
    }

    [Test]
    public async Task VanillaAndAdtOrdersUseIndependentUiRoutesOnTheSameStation()
    {
        var (station, adtConsole) = await SetupConsole();
        var adtTarget = Target!.Value;
        CargoProductPrototype locked = default!;
        await Server.WaitAssertion(() => locked = GetLockedMarketProduct(adtConsole));
        await Activate();
        var vanillaTarget = await SetupAdditionalConsole("ComputerCargoOrders", CargoConsoleUiKey.Orders);
        await Server.WaitAssertion(() =>
        {
            var vanillaConsole = SEntMan.GetEntity(vanillaTarget);
            Assert.That(_station.GetOwningStation(vanillaConsole), Is.EqualTo(station));
            Assert.That(SEntMan.HasComponent<ADTCargoOrderConsoleComponent>(vanillaConsole), Is.False);
            Assert.That(SUiSys.HasUi(adtConsole, CargoConsoleUiKey.Orders), Is.False);
            Assert.That(SUiSys.HasUi(vanillaConsole, ADTCargoOrderConsoleUiKey.Key), Is.False);
        });
        await Client.WaitAssertion(() =>
        {
            Assert.That(CUiSys.TryGetUiState<ADTCargoConsoleInterfaceState>(ToClientUid(adtConsole), ADTCargoOrderConsoleUiKey.Key, out _), Is.True);
            Assert.That(CUiSys.TryGetUiState<CargoConsoleInterfaceState>(CEntMan.GetEntity(vanillaTarget), CargoConsoleUiKey.Orders, out _), Is.True);
            Assert.That(TryGetBui(ADTCargoOrderConsoleUiKey.Key, out var adtBui, adtTarget), Is.True);
            Assert.That(adtBui!.GetType().Name, Is.EqualTo("ADTCargoOrderConsoleBoundUserInterface"));
            Assert.That(TryGetBui(CargoConsoleUiKey.Orders, out var vanillaBui, vanillaTarget), Is.True);
            Assert.That(vanillaBui!.GetType().Name, Is.EqualTo("CargoOrderConsoleBoundUserInterface"));
        });

        await SendBui(ADTCargoOrderConsoleUiKey.Key, new CargoConsoleAddOrderMessage("Requester", "ADT locked", locked.ID, 1), adtTarget);
        await Server.WaitAssertion(() => Assert.That(SComp<StationCargoOrderDatabaseComponent>(station).AllOrders, Is.Empty));
        await SendBui(CargoConsoleUiKey.Orders, new CargoConsoleAddOrderMessage("Requester", "Vanilla request", locked.ID, 1), vanillaTarget);
        await Server.WaitAssertion(() =>
        {
            var request = SComp<StationCargoOrderDatabaseComponent>(station).AllOrders.Single();
            Assert.That(request.Product.Id, Is.EqualTo(locked.ID));
            Assert.That(request.Approved, Is.False);
            Assert.That(_cargo.CanOrderCorporateProduct(station, locked), Is.False,
                "Opening an ADT console must not add corporate restrictions to a vanilla console on the same station.");
        });
    }

    [Test]
    public async Task VanillaAndAdtBountiesKeepSeparateUiMessagesAndDatabases()
    {
        var (station, adtConsole) = await SetupConsole("ADTComputerCargoBounty");
        var adtTarget = Target!.Value;
        ADTCargoBountyData adtBounty = default;
        CargoBountyData vanillaBounty = default;
        var deadline = TimeSpan.Zero;
        await Server.WaitAssertion(() =>
        {
            adtBounty = AddTestBounty(station);
            Assert.That(adtBounty.CompletionDeadline, Is.Not.Null);
            deadline = adtBounty.CompletionDeadline!.Value;
            var vanillaDatabase = SComp<StationCargoBountyDatabaseComponent>(station);
            vanillaDatabase.Group = VanillaBountyGroup;
            vanillaDatabase.MaxBounties = 1;
            Assert.That(_cargo.TryAddBounty(station, BountyPrototype), Is.True);
            vanillaBounty = vanillaDatabase.Bounties.Single();
        });
        await Activate();
        var vanillaTarget = await SetupAdditionalConsole("ComputerCargoBounty", CargoConsoleUiKey.Bounty);
        await Server.WaitAssertion(() =>
        {
            var vanillaConsole = SEntMan.GetEntity(vanillaTarget);
            Assert.That(_station.GetOwningStation(vanillaConsole), Is.EqualTo(station));
            Assert.That(SEntMan.HasComponent<CargoBountyConsoleComponent>(adtConsole), Is.False);
            Assert.That(SEntMan.HasComponent<ADTCargoBountyConsoleComponent>(vanillaConsole), Is.False);
            Assert.That(SUiSys.HasUi(adtConsole, CargoConsoleUiKey.Bounty), Is.False);
            Assert.That(SUiSys.HasUi(vanillaConsole, ADTCargoBountyConsoleUiKey.Key), Is.False);
        });
        await Client.WaitAssertion(() =>
        {
            Assert.That(CUiSys.TryGetUiState<ADTCargoBountyConsoleState>(ToClientUid(adtConsole), ADTCargoBountyConsoleUiKey.Key, out var adtState), Is.True);
            Assert.That(adtState!.Bounties.Single().Id, Is.EqualTo(adtBounty.Id));
            Assert.That(CUiSys.TryGetUiState<CargoBountyConsoleState>(CEntMan.GetEntity(vanillaTarget), CargoConsoleUiKey.Bounty, out var vanillaState), Is.True);
            Assert.That(vanillaState!.Bounties.Single().Id, Is.EqualTo(vanillaBounty.Id));
            Assert.That(TryGetBui(ADTCargoBountyConsoleUiKey.Key, out var adtBui, adtTarget), Is.True);
            Assert.That(adtBui!.GetType().Name, Is.EqualTo("ADTCargoBountyConsoleBoundUserInterface"));
            Assert.That(TryGetBui(CargoConsoleUiKey.Bounty, out var vanillaBui, vanillaTarget), Is.True);
            Assert.That(vanillaBui!.GetType().Name, Is.EqualTo("CargoBountyConsoleBoundUserInterface"));
        });

        await SendBui(ADTCargoBountyConsoleUiKey.Key, new BountySkipMessage(vanillaBounty.Id), adtTarget);
        await SendBui(CargoConsoleUiKey.Bounty, new ADTBountyFreezeMessage(adtBounty.Id, adtBounty.InstanceId, FromServer(station)), vanillaTarget);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SComp<ADTCargoBountyDatabaseComponent>(station).Bounties.Single().CompletionDeadline, Is.EqualTo(deadline));
            Assert.That(SComp<ADTCargoBountyDatabaseComponent>(station).NextFreezeTime, Is.EqualTo(TimeSpan.Zero));
            Assert.That(SComp<StationCargoBountyDatabaseComponent>(station).Bounties.Single(), Is.EqualTo(vanillaBounty));
            Assert.That(SComp<ADTCargoBountyDatabaseComponent>(station).History, Is.Empty);
            Assert.That(SComp<StationCargoBountyDatabaseComponent>(station).History, Is.Empty);
        });
        await SendBui(CargoConsoleUiKey.Bounty, new BountySkipMessage(vanillaBounty.Id), vanillaTarget);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SComp<StationCargoBountyDatabaseComponent>(station).History.Single().Id, Is.EqualTo(vanillaBounty.Id));
            Assert.That(SComp<ADTCargoBountyDatabaseComponent>(station).History, Is.Empty);
        });
        await SendBui(ADTCargoBountyConsoleUiKey.Key, new ADTBountyFreezeMessage(adtBounty.Id, adtBounty.InstanceId, FromServer(station)), adtTarget);
        await Server.WaitAssertion(() =>
        {
            var adtDatabase = SComp<ADTCargoBountyDatabaseComponent>(station);
            Assert.That(adtDatabase.Bounties.Single(), Is.EqualTo(adtBounty with
            {
                CompletionDeadline = deadline + adtDatabase.FreezeDuration,
            }));
            Assert.That(adtDatabase.NextFreezeTime, Is.GreaterThan(STiming.CurTime));
            Assert.That(adtDatabase.History, Is.Empty);
            Assert.That(SComp<StationCargoBountyDatabaseComponent>(station).History, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public async Task RequestUiRejectsLockedProductThenAcceptsItAfterUnlock()
    {
        var (station, console) = await SetupConsole();
        CargoProductPrototype locked = default!;
        CargoProductPrototype regular = default!;
        var balance = 0;
        var unlockedReputation = 0;
        await Server.WaitAssertion(() =>
        {
            locked = GetLockedMarketProduct(console);
            regular = _cargo.GetAvailableProducts((console, SComp<CargoOrderConsoleComponent>(console)))
                .Select(id => SProtoMan.Index(id)).First(p => _cargo.CanOrderCorporateProduct(station, p));
            balance = _cargo.GetBalanceFromAccount(station, CargoAccount);
            Assert.That(_cargo.CanOrderCorporateProduct(station, regular), Is.True);
        });

        await Activate();
        Assert.That(IsUiOpen(ADTCargoOrderConsoleUiKey.Key), Is.True);
        await SendBui(ADTCargoOrderConsoleUiKey.Key, new CargoConsoleAddOrderMessage("Requester", "Control", regular.ID, 1));
        await Server.WaitAssertion(() =>
        {
            Assert.That(SComp<StationCargoOrderDatabaseComponent>(station).AllOrders.Single().Product.Id, Is.EqualTo(regular.ID));
            Assert.That(SUiSys.TryGetUiState<ADTCargoConsoleInterfaceState>(console, ADTCargoOrderConsoleUiKey.Key, out var state), Is.True);
            Assert.That(state!.Products, Does.Contain(new ProtoId<CargoProductPrototype>(locked.ID)),
                "Locked products remain visible as catalogue previews.");
        });

        await SendBui(ADTCargoOrderConsoleUiKey.Key, new CargoConsoleAddOrderMessage("Requester", "Locked", locked.ID, 1));
        await Server.WaitAssertion(() =>
        {
            Assert.That(SComp<StationCargoOrderDatabaseComponent>(station).AllOrders.Count(), Is.EqualTo(1));
            Assert.That(_cargo.GetBalanceFromAccount(station, CargoAccount), Is.EqualTo(balance));
            Unlock(station, locked);
            unlockedReputation = SProtoMan.Index(locked.Corporation!.Value).GetThreshold(locked.RequiredReputationLevel);
        });
        await RunUntilSynced();
        await Client.WaitAssertion(() =>
        {
            Assert.That(CUiSys.TryGetUiState<ADTCargoConsoleInterfaceState>(ToClientUid(console), ADTCargoOrderConsoleUiKey.Key, out var state), Is.True);
            Assert.That(state!.Reputation[locked.Corporation!.Value], Is.EqualTo(unlockedReputation));
        });

        await SendBui(ADTCargoOrderConsoleUiKey.Key, new CargoConsoleAddOrderMessage("Requester", "Unlocked", locked.ID, 1));
        await Server.WaitAssertion(() =>
        {
            var orders = SComp<StationCargoOrderDatabaseComponent>(station).AllOrders.ToArray();
            Assert.That(orders, Has.Length.EqualTo(2));
            Assert.That(orders.Single(o => o.Product.Id == locked.ID).Approved, Is.False);
            Assert.That(_cargo.GetBalanceFromAccount(station, CargoAccount), Is.EqualTo(balance));
        });
    }

    [Test]
    public async Task ApprovalUiRechecksPersistedRequestAndOnlyChargesAfterUnlock()
    {
        var (station, console) = await SetupConsole();
        var idCard = await PlaceInHands("PassengerIDCard");
        CargoProductPrototype product = default!;
        CargoOrderData request = default!;
        await Server.WaitAssertion(() =>
        {
            Assert.That(_idCards.TryChangeFullName(SEntMan.GetEntity(idCard), "Cargo Approver"), Is.True);
            product = GetLockedMarketProduct(console);
            var orders = SComp<StationCargoOrderDatabaseComponent>(station);
            request = new CargoOrderData(++orders.NumOrdersCreated, product.ID, 1, "Requester", "Persisted request", CargoAccount);
            orders.Orders[CargoAccount].Add(request);
            SComp<StationBankAccountComponent>(station).Accounts[CargoAccount] = 1_000_000;
        });
        await SetupPallet();
        await Activate();
        Assert.That(IsUiOpen(ADTCargoOrderConsoleUiKey.Key), Is.True);
        await SendBui(ADTCargoOrderConsoleUiKey.Key, new CargoConsoleApproveOrderMessage(request.OrderId));
        await Server.WaitAssertion(() =>
        {
            Assert.That(request.Approved, Is.False);
            Assert.That(request.Approver, Is.Null, "A locked request must be rejected before approver/fulfillment side effects.");
            Assert.That(request.NumDispatched, Is.Zero);
            Assert.That(SComp<StationCargoOrderDatabaseComponent>(station).AllOrders.Single(), Is.SameAs(request));
            Assert.That(_cargo.GetBalanceFromAccount(station, CargoAccount), Is.EqualTo(1_000_000));
            Unlock(station, product);
        });

        await SendBui(ADTCargoOrderConsoleUiKey.Key, new CargoConsoleApproveOrderMessage(request.OrderId));
        await Server.WaitAssertion(() =>
        {
            Assert.That(request.Approved, Is.True);
            Assert.That(request.Approver, Is.Not.Null);
            Assert.That(request.NumDispatched, Is.EqualTo(1));
            Assert.That(SComp<StationCargoOrderDatabaseComponent>(station).AllOrders, Is.Empty);
            Assert.That(_cargo.GetBalanceFromAccount(station, CargoAccount), Is.LessThan(1_000_000));
        });
    }

    [Test]
    public async Task PaperRequestIsRetainedWhenLockedAndConsumedAfterUnlock()
    {
        var (station, console) = await SetupConsole();
        var paper = await PlaceInHands("Paper");
        var slipUid = SEntMan.GetEntity(paper);
        CargoProductPrototype product = default!;
        var balance = 0;
        await Server.WaitAssertion(() =>
        {
            product = GetLockedMarketProduct(console);
            var slip = SEntMan.EnsureComponent<CargoSlipComponent>(slipUid);
            slip.Product = product.ID;
            slip.OrderQuantity = 1;
            slip.Requester = "Requester";
            slip.Reason = "Paper reputation test";
            slip.Account = CargoAccount;
            balance = _cargo.GetBalanceFromAccount(station, CargoAccount);
        });

        await Interact();
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.Deleted(slipUid), Is.False);
            Assert.That(SEntMan.IsQueuedForDeletion(slipUid), Is.False);
            Assert.That(HandSys.GetActiveItem((SPlayer, Hands)), Is.EqualTo(slipUid));
            Assert.That(SComp<StationCargoOrderDatabaseComponent>(station).AllOrders, Is.Empty);
            Assert.That(_cargo.GetBalanceFromAccount(station, CargoAccount), Is.EqualTo(balance));
            Unlock(station, product);
        });

        await Interact();
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.Deleted(slipUid) || SEntMan.IsQueuedForDeletion(slipUid), Is.True);
            Assert.That(HandSys.GetActiveItem((SPlayer, Hands)), Is.Null);
            var order = SComp<StationCargoOrderDatabaseComponent>(station).AllOrders.Single();
            Assert.That(order.Product.Id, Is.EqualTo(product.ID));
            Assert.That(order.OrderQuantity, Is.EqualTo(1));
            Assert.That(order.Approved, Is.False);
            Assert.That(_cargo.GetBalanceFromAccount(station, CargoAccount), Is.EqualTo(balance));
        });
    }

    [Test]
    public async Task ExplicitBountyCorporationIsPreservedForRepeatedContracts()
    {
        await Server.WaitAssertion(() =>
        {
            var station = CreateStation();
            var database = SComp<ADTCargoBountyDatabaseComponent>(station);
            database.MaxBounties = 2;

            _cargo.AdtFillBountyDatabase(station);

            Assert.That(database.Bounties, Has.Count.EqualTo(2));
            Assert.That(database.Bounties.All(bounty => bounty.Corporation == TestCorporation), Is.True);
            Assert.That(SProtoMan.Index<CargoBountyPrototype>(BountyPrototype).Corporation, Is.EqualTo(TestCorporation));
        });
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task ProductionCorporationContractsUseTimedRiskAndConfiguredPenalties(bool atPrototypeMaximum)
    {
        await Server.WaitAssertion(() =>
        {
            var corporations = GetCorporations();
            var productionCorporations = corporations.Where(prototype => prototype.ID != TestCorporation.Id).ToArray();
            Assert.That(productionCorporations, Is.Not.Empty);
            foreach (var corporation in productionCorporations)
            {
                var station = CreateStation();
                var otherStation = CreateStation();
                var reputation = SEntMan.EnsureComponent<StationCargoReputationComponent>(station);
                reputation.CorporationSettings.TryGetValue(corporation.ID, out var settings);
                var bounty = AddAcceptedRandomBountyFor(station, corporation.ID);
                AssertTimedBountyReward(bounty);

                if (atPrototypeMaximum)
                    SetReputation(station, corporation.ID, corporation.MaxReputation);
                var before = corporations.ToDictionary(prototype => prototype.ID,
                    prototype => _cargo.GetCorporationReputation(station, prototype.ID));
                var reward = Math.Max(0, bounty.ReputationReward);
                var penalty = settings != null && float.IsFinite(settings.ReputationPenaltyMultiplier) && settings.ReputationPenaltyMultiplier > 0f
                    ? (int) Math.Clamp(Math.Round((double) reward * settings.ReputationPenaltyMultiplier), 0d, int.MaxValue)
                    : 0;
                var expected = corporations.ToDictionary(prototype => prototype.ID, prototype =>
                {
                    var change = 0;
                    if (prototype.ID == corporation.ID)
                        change = reward;
                    else if (settings != null && !settings.PenaltyExemptCorporations.Contains(prototype.ID) &&
                             (settings.PenalizeOtherCorporations || settings.PenalizedCorporations.Contains(prototype.ID)))
                        change = -penalty;

                    return ExpectedReputationAfter(station, prototype, before[prototype.ID], change);
                });
                var (crate, _) = CreateBountyCrate(station, bounty, attachLabel: true, papers: 2);
                var database = SComp<ADTCargoBountyDatabaseComponent>(station);
                for (var replay = 0; replay < 2; replay++)
                {
                    RaiseSold(station, crate);
                    Assert.That(database.History, Has.Count.EqualTo(1), corporation.ID);
                    var history = database.History.Single();
                    Assert.That(history.Id, Is.EqualTo(bounty.Id), corporation.ID);
                    Assert.That(history.Corporation, Is.EqualTo(bounty.Corporation), corporation.ID);
                    Assert.That(history.Result, Is.EqualTo(ADTCargoBountyHistoryData.BountyResult.Completed), corporation.ID);
                    Assert.That(history.ReputationChange, Is.EqualTo(expected[corporation.ID] - before[corporation.ID]), corporation.ID);
                    Assert.That(history.Reward, Is.EqualTo(bounty.Reward), corporation.ID);
                    Assert.That(history.RiskBonus, Is.EqualTo(bounty.RiskBonus), corporation.ID);
                    foreach (var target in corporations)
                        Assert.That(_cargo.GetCorporationReputation(station, target.ID), Is.EqualTo(expected[target.ID]), target.ID);
                    AssertInitialCargoReputation(otherStation);
                    Assert.That(_cargo.AdtTryRemoveBounty((station, database), bounty, false), Is.False, corporation.ID);
                }
            }
        });
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task ConfiguredPenaltyMultiplierTargetsAndExemptionsApplyToTestCorporation(bool penalizeAllOthers)
    {
        await Server.WaitAssertion(() =>
        {
            var corporations = GetCorporations();
            var otherCorporations = corporations.Where(prototype => prototype.ID != TestCorporation.Id).ToArray();
            Assert.That(otherCorporations, Has.Length.GreaterThanOrEqualTo(2));
            ProtoId<CargoCorporationPrototype> explicitTarget = otherCorporations[0].ID;
            ProtoId<CargoCorporationPrototype> exempt = otherCorporations[1].ID;
            var station = CreateStation();
            foreach (var corporation in corporations)
                SetReputation(station, corporation.ID, 0);
            var before = corporations.ToDictionary(prototype => prototype.ID,
                prototype => _cargo.GetCorporationReputation(station, prototype.ID));
            var reputation = SEntMan.EnsureComponent<StationCargoReputationComponent>(station);
            reputation.CorporationSettings[TestCorporation] = new CargoCorporationContractSettings
            {
                ReputationPenaltyMultiplier = 0.5f,
                PenalizeOtherCorporations = penalizeAllOthers,
                PenalizedCorporations = new() { explicitTarget, exempt, TestCorporation },
                PenaltyExemptCorporations = new() { exempt },
            };
            var bounty = AddAcceptedRandomBountyFor(station, TestCorporation);
            var expectedRisk = AssertTimedBountyReward(bounty);
            var expected = corporations.ToDictionary(prototype => prototype.ID, prototype =>
            {
                var targeted = prototype.ID != exempt.Id && (penalizeAllOthers || prototype.ID == explicitTarget.Id);
                var change = prototype.ID == TestCorporation.Id ? 120 : targeted ? -60 : 0;
                return ExpectedReputationAfter(station, prototype, before[prototype.ID], change);
            });
            var (crate, _) = CreateBountyCrate(station, bounty, attachLabel: true, papers: 2);
            var database = SComp<ADTCargoBountyDatabaseComponent>(station);
            for (var replay = 0; replay < 2; replay++)
            {
                RaiseSold(station, crate);
                foreach (var corporation in corporations)
                    Assert.That(_cargo.GetCorporationReputation(station, corporation.ID), Is.EqualTo(expected[corporation.ID]), corporation.ID);
                Assert.That(database.History, Has.Count.EqualTo(1));
                var history = database.History.Single();
                Assert.That(history.Corporation, Is.EqualTo(TestCorporation));
                Assert.That(history.ReputationChange, Is.EqualTo(120));
                Assert.That(history.Reward, Is.EqualTo(bounty.Reward));
                Assert.That(history.RiskBonus, Is.EqualTo(expectedRisk));
                Assert.That(_cargo.AdtTryRemoveBounty((station, database), bounty, false), Is.False);
            }
        });
    }

    [Test]
    public async Task StoredTimedRiskRewardIsCreditedByPalletSaleOnce()
    {
        var (station, _) = await SetupPalletConsole();
        ADTCargoBountyData bounty = default;
        EntityUid crate = default;
        var balance = 0;
        await Server.WaitAssertion(() =>
        {
            bounty = AddAcceptedRandomBountyFor(station, TestCorporation);
            AssertTimedBountyReward(bounty);

            (crate, _) = CreateBountyCrate(station, bounty, attachLabel: true, papers: 2);
            PlaceOnSellPallet(crate);
            balance = _cargo.GetBalanceFromAccount(station, CargoAccount);
        });

        await Activate();
        Assert.That(IsUiOpen(CargoPalletConsoleUiKey.Sale), Is.True);
        for (var sale = 0; sale < 2; sale++)
        {
            await SendBui(CargoPalletConsoleUiKey.Sale, new CargoPalletSellMessage());
            await Server.WaitAssertion(() =>
            {
                Assert.That(SEntMan.Deleted(crate), Is.True);
                Assert.That(_cargo.GetBalanceFromAccount(station, CargoAccount), Is.EqualTo(balance + bounty.Reward));
                Assert.That(_cargo.GetCorporationReputation(station, TestCorporation), Is.EqualTo(120));
                var database = SComp<ADTCargoBountyDatabaseComponent>(station);
                Assert.That(database.History, Has.Count.EqualTo(1));
                var history = database.History.Single();
                Assert.That(history.Id, Is.EqualTo(bounty.Id));
                Assert.That(history.Corporation, Is.EqualTo(TestCorporation));
                Assert.That(history.Result, Is.EqualTo(ADTCargoBountyHistoryData.BountyResult.Completed));
                Assert.That(history.ReputationChange, Is.EqualTo(120));
                Assert.That(history.Reward, Is.EqualTo(bounty.Reward));
                Assert.That(history.RiskBonus, Is.EqualTo(bounty.RiskBonus));
            });
        }
    }

    [Test]
    public async Task ExpiredBountyLabelPreventsSellingPreparedCargoWithoutCredit()
    {
        var (station, _) = await SetupPalletConsole();
        EntityUid crate = default;
        ADTCargoBountyData bounty = default;
        var balance = 0;
        await Server.WaitAssertion(() =>
        {
            bounty = AddAcceptedRandomBountyFor(station, TestCorporation);
            (crate, _) = CreateBountyCrate(station, bounty, attachLabel: true, papers: 2);
            PlaceOnSellPallet(crate);
            var database = SComp<ADTCargoBountyDatabaseComponent>(station);
            database.Bounties[0] = bounty with
            {
                TimeLimit = TimeSpan.FromSeconds(1),
                CompletionDeadline = STiming.CurTime - TimeSpan.FromSeconds(1),
            };
            balance = _cargo.GetBalanceFromAccount(station, CargoAccount);
        });

        await RunSeconds(1);
        await Activate();
        Assert.That(IsUiOpen(CargoPalletConsoleUiKey.Sale), Is.True);
        await SendBui(CargoPalletConsoleUiKey.Sale, new CargoPalletSellMessage());
        await Server.WaitAssertion(() =>
        {
            var database = SComp<ADTCargoBountyDatabaseComponent>(station);
            Assert.That(database.History.Single().Result, Is.EqualTo(ADTCargoBountyHistoryData.BountyResult.Failed));
            Assert.That(SEntMan.Deleted(crate), Is.False,
                "An expired labelled crate must stay on the pallet instead of being sold without credit.");
            Assert.That(_cargo.GetBalanceFromAccount(station, CargoAccount), Is.EqualTo(balance),
                "A rejected contract must not turn prepared cargo into a normal market sale.");
        });
    }

    [Test]
    public async Task TimedReputationRewardRangesFollowContractTime()
    {
        await Server.WaitAssertion(() =>
        {
            var minTime = CargoSystem.BountyMinTimeMinutes;
            Assert.That(CargoSystem.GetCargoBountyReputationRange(minTime), Is.EqualTo((110, 120)));
            Assert.That(CargoSystem.GetCargoBountyReputationRange(minTime + 1), Is.EqualTo((110, 120)));
            Assert.That(CargoSystem.GetCargoBountyReputationRange(minTime + 2), Is.EqualTo((100, 110)));
            Assert.That(CargoSystem.GetCargoBountyReputationRange(minTime + 3), Is.EqualTo((90, 100)));
            Assert.That(CargoSystem.GetCargoBountyReputationRange(minTime + 4), Is.EqualTo((80, 90)));
            for (var time = CargoSystem.RiskBonusZeroMinutes; time <= CargoSystem.BountyMaxTimeMinutes; time++)
                Assert.That(CargoSystem.GetCargoBountyReputationRange(time), Is.EqualTo((10, 60)));
        });
    }

    [Test]
    public async Task TimedRiskRewardSaturatesAtIntMaxWithoutOverflow()
    {
        await Server.WaitAssertion(() =>
        {
            var prototype = SProtoMan.Index<CargoBountyPrototype>(MaxRewardBountyPrototype);
            var minTime = TimeSpan.FromMinutes(CargoSystem.BountyMinTimeMinutes);
            var (timedReward, timedRiskBonus) = CargoSystem.GetCargoBountyReward(
                prototype, CargoSystem.BountyMinTimeMinutes);
            Assert.That(minTime, Is.LessThan(TimeSpan.FromMinutes(CargoSystem.RiskBonusZeroMinutes)));
            Assert.That(timedRiskBonus, Is.EqualTo(ExpectedRiskBonus(minTime)));
            Assert.That(timedRiskBonus, Is.GreaterThan(0f));
            Assert.That(timedReward, Is.EqualTo(int.MaxValue));

            var station = CreateStation();
            var database = SComp<ADTCargoBountyDatabaseComponent>(station);
            database.Group = MaxRewardBountyGroup;
            database.MaxBounties = 1;
            Assert.That(_cargo.AdtTryAddBounty(station, MaxRewardBountyPrototype), Is.True);
            var bounty = database.Bounties.Single();
            Assert.That(bounty.Reward, Is.EqualTo(int.MaxValue));
            Assert.That(bounty.RiskBonus, Is.EqualTo(ExpectedRiskBonus(bounty.TimeLimit)));
            Assert.That(bounty.RiskBonus, Is.InRange(0f, 0.5f));
        });
    }

    [Test]
    public async Task UnspecifiedCorporationIsAssignedPerInstanceWithoutChangingPrototype()
    {
        await Server.WaitAssertion(() =>
        {
            var prototype = SProtoMan.Index<CargoBountyPrototype>(RandomBountyPrototype);
            Assert.That(prototype.Corporation, Is.Null);
            var corporations = SProtoMan.EnumeratePrototypes<CargoCorporationPrototype>()
                .Select(corporation => new ProtoId<CargoCorporationPrototype>(corporation.ID)).ToArray();
            Assert.That(corporations, Has.Length.GreaterThan(1));
            var station = CreateStation();
            var database = SComp<ADTCargoBountyDatabaseComponent>(station);
            database.Group = RandomBountyGroup;
            database.MaxBounties = corporations.Length + 1;

            _cargo.AdtFillBountyDatabase(station);

            Assert.That(database.Bounties, Has.Count.EqualTo(database.MaxBounties));
            Assert.That(database.Bounties.All(bounty => bounty.Bounty.Id == RandomBountyPrototype), Is.True);
            foreach (var bounty in database.Bounties)
                AssertTimedReputationReward(bounty);
            Assert.That(database.Bounties.All(bounty =>
                bounty.TimeLimit >= TimeSpan.FromMinutes(CargoSystem.BountyMinTimeMinutes) &&
                bounty.TimeLimit <= TimeSpan.FromMinutes(CargoSystem.BountyMaxTimeMinutes)), Is.True);
            Assert.That(database.Bounties.Select(bounty => bounty.Corporation).Distinct(), Is.SubsetOf(corporations));
            Assert.That(database.Bounties.Take(corporations.Length).Select(bounty => bounty.Corporation),
                Is.EquivalentTo(corporations), "Reuse the same bounty prototype with different unrepresented corporations.");
            Assert.That(prototype.Corporation, Is.Null, "Assignment must never mutate the shared prototype.");
            Assert.That(prototype.Reward, Is.EqualTo(100));
        });
    }

    [Test]
    public async Task RandomCorporationIsRetainedInManifestClientStateHistoryAndReward()
    {
        var (station, console) = await SetupConsole("ADTComputerCargoBounty");
        ADTCargoBountyData bounty = default;
        EntityUid crate = default;
        var initialReputation = 0;
        await Server.WaitAssertion(() =>
        {
            bounty = AddAcceptedRandomBountyFor(station, TestCorporation);
            var corporation = SProtoMan.Index(bounty.Corporation);
            initialReputation = corporation.InitialReputation;
            EntityUid label;
            (crate, label) = CreateBountyCrate(station, bounty, attachLabel: true, papers: 2);
            var content = SComp<PaperComponent>(label).Content;
            Assert.That(content, Does.Contain(_localization.GetString("bounty-manifest-header", ("id", bounty.Id))));
            Assert.That(content, Does.Contain(_localization.GetString("bounty-console-manifest-reward", ("reward", bounty.Reward))));
            var duplicateLabel = SEntMan.SpawnEntity("PaperCargoBountyManifest", MapData.GridCoords);
            _cargo.AdtSetupBountyLabel(duplicateLabel, station, bounty);
            Assert.That(SComp<PaperComponent>(duplicateLabel).Content, Is.EqualTo(content));
        });

        await Activate();
        Assert.That(IsUiOpen(ADTCargoBountyConsoleUiKey.Key), Is.True);
        await RunUntilSynced();
        await Client.WaitAssertion(() =>
        {
            Assert.That(CUiSys.TryGetUiState<ADTCargoBountyConsoleState>(ToClientUid(console), ADTCargoBountyConsoleUiKey.Key, out var state), Is.True);
            Assert.That(state!.Bounties.Single(data => data.Id == bounty.Id).Corporation, Is.EqualTo(bounty.Corporation));
        });
        await Server.WaitAssertion(() =>
        {
            RaiseSold(station, crate);
            var database = SComp<ADTCargoBountyDatabaseComponent>(station);
            Assert.That(database.History.Single().Corporation, Is.EqualTo(bounty.Corporation));
            Assert.That(database.History.Single().Result, Is.EqualTo(ADTCargoBountyHistoryData.BountyResult.Completed));
            Assert.That(database.History.Single().ReputationChange, Is.EqualTo(120));
            foreach (var corporation in SProtoMan.EnumeratePrototypes<CargoCorporationPrototype>())
            {
                Assert.That(_cargo.GetCorporationReputation(station, corporation.ID),
                    Is.EqualTo(corporation.InitialReputation + (corporation.ID == bounty.Corporation.Id ? 120 : 0)), corporation.ID);
            }
            RaiseSold(station, crate);
            Assert.That(_cargo.GetCorporationReputation(station, bounty.Corporation), Is.EqualTo(initialReputation + 120));
            Assert.That(database.History, Has.Count.EqualTo(1));
            Assert.That(SProtoMan.Index<CargoBountyPrototype>(RandomBountyPrototype).Corporation, Is.Null);
        });
        await RunUntilSynced();
        await Client.WaitAssertion(() =>
        {
            Assert.That(CUiSys.TryGetUiState<ADTCargoBountyConsoleState>(ToClientUid(console), ADTCargoBountyConsoleUiKey.Key, out var state), Is.True);
            Assert.That(state!.Bounties.All(data => data.Id != bounty.Id), Is.True);
            Assert.That(state.History.Single().Corporation, Is.EqualTo(bounty.Corporation));
            Assert.That(state.History.Single().ReputationChange, Is.EqualTo(120));
        });
    }

    [Test]
    public async Task RandomBountiesPreferUnrepresentedCorporationsOnFillAndRefill()
    {
        await Server.WaitAssertion(() =>
        {
            var available = SProtoMan.EnumeratePrototypes<CargoBountyPrototype>()
                .Where(b => b.Group == "StationBounty").ToArray();
            var corporations = available.Any(bounty => bounty.Corporation == null)
                ? SProtoMan.EnumeratePrototypes<CargoCorporationPrototype>()
                    .Select(corporation => new ProtoId<CargoCorporationPrototype>(corporation.ID)).ToArray()
                : available.Select(bounty => bounty.Corporation!.Value).Distinct().ToArray();
            Assert.That(corporations.Length, Is.GreaterThan(1), "Diversity requires several eligible corporations.");
            var station = CreateStation();
            var database = SComp<ADTCargoBountyDatabaseComponent>(station);
            database.Group = "StationBounty";
            database.MaxBounties = corporations.Length;

            _cargo.AdtFillBountyDatabase(station);
            AssertDiverseBounties(database);
            var removed = database.Bounties[0];
            Assert.That(_cargo.AdtTryRemoveBounty((station, database), removed, true), Is.True);
            _cargo.AdtFillBountyDatabase(station);
            AssertDiverseBounties(database);
            Assert.That(corporations.All(c => _cargo.GetCorporationReputation(station, c) == SProtoMan.Index(c).InitialReputation), Is.True);
        });
    }

    [Test]
    public async Task ProductionReputationPrototypesHaveUsableThresholdsAndRequirements()
    {
        await Server.WaitAssertion(() =>
        {
            var corporations = GetCorporations();
            Assert.That(corporations, Is.Not.Empty, "No corporation prototypes were loaded.");
            var station = CreateStation();
            var reputation = SEntMan.EnsureComponent<StationCargoReputationComponent>(station);
            foreach (var corporation in corporations)
            {
                Assert.That(corporation.ReputationThresholds, Is.Not.Empty, corporation.ID);
                Assert.That(corporation.RelationshipNames, Is.Not.Empty, corporation.ID);
                Assert.That(corporation.InitialReputation,
                    Is.InRange(corporation.MinReputation, corporation.MaxReputation), corporation.ID);
                Assert.That(corporation.MinLevel, Is.LessThanOrEqualTo(0), corporation.ID);
                Assert.That(corporation.MaxLevel, Is.GreaterThanOrEqualTo(0), corporation.ID);
                Assert.That(corporation.GetThreshold(0), Is.Zero, corporation.ID);
                Assert.That(corporation.RelationshipNames.All(name => _localization.HasString(name)), Is.True, corporation.ID);
                for (var i = 1; i < corporation.ReputationThresholds.Count; i++)
                {
                    Assert.That(corporation.ReputationThresholds[i], Is.GreaterThan(corporation.ReputationThresholds[i - 1]), corporation.ID);
                }
            }

            var products = SProtoMan.EnumeratePrototypes<CargoProductPrototype>().Where(p => p.Corporation != null).ToArray();
            Assert.That(products, Is.Not.Empty, "No corporate production products were loaded.");
            foreach (var product in products)
            {
                Assert.That(SProtoMan.Resolve(product.Corporation!.Value, out var corporation), Is.True, product.ID);
                Assert.That(product.RequiredReputationLevel, Is.InRange(corporation!.MinLevel, corporation.MaxLevel), product.ID);
            }

            foreach (var (corporation, settings) in reputation.CorporationSettings)
            {
                Assert.That(SProtoMan.Resolve(corporation, out _), Is.True, corporation.Id);
                foreach (var target in settings.PenalizedCorporations.Concat(settings.PenaltyExemptCorporations))
                    Assert.That(SProtoMan.Resolve(target, out _), Is.True, target.Id);
            }
            foreach (var bounty in SProtoMan.EnumeratePrototypes<CargoBountyPrototype>())
            {
                if (bounty.Corporation is { } corporation)
                    Assert.That(SProtoMan.Resolve(corporation, out _), Is.True, bounty.ID);
            }
        });
    }

    [Test]
    public async Task BaseLevelSuppliesRemainAvailableAtMinimumReputation()
    {
        await Server.WaitAssertion(() =>
        {
            var station = CreateStation();
            var products = SProtoMan.EnumeratePrototypes<CargoProductPrototype>()
                .Where(product => product.Corporation != null)
                .ToLookup(product => product.Corporation!.Value.Id);
            var checkedProducts = 0;
            foreach (var corporation in SProtoMan.EnumeratePrototypes<CargoCorporationPrototype>())
            {
                SetReputation(station, corporation.ID, corporation.MinReputation);
                foreach (var product in products[corporation.ID].Where(product => product.RequiredReputationLevel == corporation.MinLevel))
                {
                    Assert.That(_cargo.CanOrderCorporateProduct(station, product), Is.True, product.ID);
                    checkedProducts++;
                }
            }
            Assert.That(checkedProducts, Is.GreaterThan(0), "No base-level corporate supplies were loaded.");
        });
    }

    [TestCase(1)]
    [TestCase(2)]
    public async Task PalletAppraisalAndSaleInOneTickKeepOneRewardPerContract(int copies)
    {
        var (station, console) = await SetupPalletConsole();
        await Server.WaitAssertion(() =>
        {
            var bounty = AddAcceptedTestBounty(station);
            var crates = new List<EntityUid>();
            var extraValue = 0d;
            for (var i = 0; i < copies; i++)
            {
                var (crate, label) = CreateBountyCrate(station, bounty, attachLabel: true, papers: 2);
                if (i > 0)
                {
                    var manifest = SComp<ADTCargoBountyLabelComponent>(label);
                    manifest.AssociatedStationId = null;
                    extraValue += _pricing.GetPrice(crate);
                    manifest.AssociatedStationId = station;
                }
                PlaceOnSellPallet(crate);
                crates.Add(crate);
            }

            var balance = _cargo.GetBalanceFromAccount(station, CargoAccount);
            var tick = STiming.CurTick;
            for (var i = 0; i < 2; i++)
            {
                SEntMan.EventBus.RaiseLocalEvent(console, new CargoPalletAppraiseMessage());
                Assert.That(SUiSys.TryGetUiState<CargoPalletConsoleInterfaceState>(console, CargoPalletConsoleUiKey.Sale, out var state), Is.True);
                Assert.That(state!.Appraisal, Is.EqualTo((int) (bounty.Reward + extraValue)));
                Assert.That(state.Count, Is.EqualTo(copies));
            }

            SEntMan.EventBus.RaiseLocalEvent(console, new CargoPalletSellMessage());
            Assert.That(STiming.CurTick, Is.EqualTo(tick));
            Assert.That(crates.All(crate => SEntMan.Deleted(crate)), Is.True);
            Assert.That(_cargo.GetBalanceFromAccount(station, CargoAccount), Is.EqualTo(balance + bounty.Reward + (int) Math.Round(extraValue)));
            Assert.That(_cargo.GetCorporationReputation(station, TestCorporation), Is.EqualTo(bounty.ReputationReward));
            var database = SComp<ADTCargoBountyDatabaseComponent>(station);
            Assert.That(database.History, Has.Count.EqualTo(1));
            Assert.That(database.History.Single().Id, Is.EqualTo(bounty.Id));
        });
    }

    [Test]
    public async Task SellingSeveralContractsTogetherFinishesAndRefillsEverySlot()
    {
        await Server.WaitAssertion(() =>
        {
            var station = CreateStation();
            var first = AddAcceptedTestBounty(station);
            var database = SComp<ADTCargoBountyDatabaseComponent>(station);
            database.MaxBounties = 2;
            Assert.That(_cargo.AdtTryAddBounty(station, BountyPrototype), Is.True);
            var second = AcceptTestBounty(station, database.Bounties.Single(bounty => bounty.Id != first.Id));
            var (firstCrate, _) = CreateBountyCrate(station, first, attachLabel: true, papers: 2);
            var (secondCrate, _) = CreateBountyCrate(station, second, attachLabel: true, papers: 2);

            RaiseSold(station, firstCrate, secondCrate);
            Assert.That(database.History.Select(bounty => bounty.Id), Is.EquivalentTo(new[] { first.Id, second.Id }));
            Assert.That(database.History.All(bounty => bounty.Result == ADTCargoBountyHistoryData.BountyResult.Completed), Is.True);
            Assert.That(_cargo.GetCorporationReputation(station, TestCorporation), Is.EqualTo(first.ReputationReward + second.ReputationReward));
            Assert.That(database.Bounties, Has.Count.EqualTo(2));
            Assert.That(database.Bounties.All(bounty => bounty.Id != first.Id && bounty.Id != second.Id), Is.True);

            RaiseSold(station, firstCrate, secondCrate);
            Assert.That(database.History, Has.Count.EqualTo(2));
            Assert.That(_cargo.GetCorporationReputation(station, TestCorporation), Is.EqualTo(first.ReputationReward + second.ReputationReward));
        });
    }

    private void SetReputation(EntityUid station, ProtoId<CargoCorporationPrototype> corporation, int value)
    {
        var reputation = SEntMan.EnsureComponent<StationCargoReputationComponent>(station);
        reputation.CompletedPromotions.UnionWith(SProtoMan.Index(corporation).Promotions.Select(promotion => promotion.Bounty.Id));
        var current = _cargo.GetCorporationReputation(station, corporation);
        while (current != value)
        {
            var change = (int) Math.Clamp((long) value - current, int.MinValue, int.MaxValue);
            Assert.That(_cargo.TryAddCargoReputation(station, corporation, change), Is.True, corporation.Id);
            current = _cargo.GetCorporationReputation(station, corporation);
        }
        Assert.That(current, Is.EqualTo(value), corporation.Id);
    }

    private void AssertOtherCargoReputation(EntityUid station, ProtoId<CargoCorporationPrototype> excluded)
    {
        foreach (var corporation in SProtoMan.EnumeratePrototypes<CargoCorporationPrototype>())
        {
            if (corporation.ID != excluded.Id)
                Assert.That(_cargo.GetCorporationReputation(station, corporation.ID), Is.EqualTo(corporation.InitialReputation), corporation.ID);
        }
    }

    private void AssertInitialCargoReputation(EntityUid station)
    {
        foreach (var corporation in SProtoMan.EnumeratePrototypes<CargoCorporationPrototype>())
            Assert.That(_cargo.GetCorporationReputation(station, corporation.ID), Is.EqualTo(corporation.InitialReputation), corporation.ID);
    }

    private int ExpectedReputationAfter(EntityUid station, CargoCorporationPrototype corporation, int current, int amount)
    {
        return (int) Math.Clamp((long) current + amount, int.MinValue, int.MaxValue);
    }

    private static float ExpectedRiskBonus(TimeSpan timeLimit)
    {
        var timeMinutes = (int) timeLimit.TotalMinutes;
        return Math.Clamp((CargoSystem.RiskBonusZeroMinutes - timeMinutes) * 0.1f, 0f, 0.5f);
    }

    private static int ExpectedReward(CargoBountyPrototype bounty, float riskBonus)
    {
        return (int) Math.Clamp(Math.Round((double) bounty.Reward * (1d + riskBonus)), 0d, int.MaxValue);
    }

    private float AssertTimedBountyReward(ADTCargoBountyData bounty)
    {
        var expectedRisk = ExpectedRiskBonus(bounty.TimeLimit);
        Assert.That(bounty.RiskBonus, Is.EqualTo(expectedRisk), bounty.Corporation.Id);
        Assert.That(bounty.Reward, Is.EqualTo(ExpectedReward(SProtoMan.Index(bounty.Bounty), expectedRisk)),
            $"The effective reward for {bounty.Id} must match its risk bonus.");
        return expectedRisk;
    }

    private static void AssertTimedReputationReward(ADTCargoBountyData bounty)
    {
        var (min, max) = CargoSystem.GetCargoBountyReputationRange((int) bounty.TimeLimit.TotalMinutes);
        Assert.That(bounty.ReputationReward, Is.InRange(min, max),
            $"The reputation reward for {bounty.Id} must match its {bounty.TimeLimit.TotalMinutes:0}-minute deadline.");
    }

    private (List<int> Pool, List<int> Saved) OverrideBountyIdPool(params int[] ids)
    {
        var pool = _nameIdentifier.CurrentIds[BountyIdGroup];
        var saved = pool.ToList();
        pool.Clear();
        pool.AddRange(ids);
        return (pool, saved);
    }

    private static void RestoreBountyIdPool((List<int> Pool, List<int> Saved) state)
    {
        state.Pool.Clear();
        state.Pool.AddRange(state.Saved);
    }

    private CargoCorporationPrototype[] GetCorporations()
    {
        return SProtoMan.EnumeratePrototypes<CargoCorporationPrototype>()
            .OrderBy(prototype => prototype.ID, StringComparer.Ordinal)
            .ToArray();
    }

    private async Task<NetEntity> SetupAdditionalConsole(string prototype, Enum key)
    {
        var console = await Spawn(prototype);
        await Server.WaitAssertion(() =>
        {
            ToggleNeedPower(console);
            var uid = SEntMan.GetEntity(console);
            SEntMan.RemoveComponent<AccessReaderComponent>(uid);
            Assert.That(SUiSys.TryOpenUi(uid, key, SPlayer), Is.True);
        });
        await RunUntilSynced();
        await Client.WaitAssertion(() => Assert.That(TryGetBui(key, out _, console), Is.True));
        return console;
    }

    private EntityUid[] GetPrintedBountyLabels(EntityUid station, string bountyId)
    {
        return SEntMan.GetEntities().Where(entity =>
            SEntMan.TryGetComponent<ADTCargoBountyLabelComponent>(entity, out var label) &&
            label.AssociatedStationId == station && label.Id == bountyId).ToArray();
    }

    private async Task AssertContractViews(NetEntity[] bountyConsoles, NetEntity[] supplyConsoles,
        ADTCargoBountyData bounty, bool active, bool freezeCooldown = false)
    {
        await RunUntilSynced();
        await Client.WaitAssertion(() =>
        {
            foreach (var console in bountyConsoles)
            {
                Assert.That(CUiSys.TryGetUiState<ADTCargoBountyConsoleState>(CEntMan.GetEntity(console), ADTCargoBountyConsoleUiKey.Key, out var state), Is.True);
                Assert.That(state!.Bounties.Any(data => data.Id == bounty.Id), Is.EqualTo(active));
                if (active)
                    Assert.That(state.Bounties.Single(data => data.Id == bounty.Id), Is.EqualTo(bounty));
                if (freezeCooldown)
                    Assert.That(state.NextFreezeTime, Is.GreaterThan(CTiming.CurTime));
            }

            foreach (var console in supplyConsoles)
            {
                Assert.That(CUiSys.TryGetUiState<ADTCargoConsoleInterfaceState>(CEntMan.GetEntity(console), ADTCargoOrderConsoleUiKey.Key, out var state), Is.True);
                Assert.That(state!.AcceptedBounties.Any(data => data.Id == bounty.Id), Is.EqualTo(active));
                if (active)
                    Assert.That(state.AcceptedBounties.Single(data => data.Id == bounty.Id), Is.EqualTo(bounty));
                if (freezeCooldown)
                    Assert.That(state.NextFreezeTime, Is.GreaterThan(CTiming.CurTime));
            }
        });
    }

    private EntityUid CreateStation()
    {
        return SEntMan.SpawnEntity(StationPrototype, MapData.MapCoords);
    }

    private async Task<(EntityUid Station, EntityUid Console)> SetupConsole(string prototype = "ADTComputerCargoOrders")
    {
        EntityUid station = default;
        await Server.WaitPost(() =>
        {
            station = CreateStation();
            _station.AddGridToStation(station, MapData.Grid);
        });
        await SetTile(Plating, grid: MapData.Grid);
        await SpawnTarget(prototype);
        var console = SEntMan.GetEntity(Target!.Value);
        await Server.WaitAssertion(() =>
        {
            ToggleNeedPower();
            SEntMan.RemoveComponent<AccessReaderComponent>(console);
            Assert.That(_station.GetOwningStation(console), Is.EqualTo(station));
            Assert.That(SComp<ActorComponent>(SPlayer).PlayerSession, Is.SameAs(ServerSession));
        });
        await RunTicks(1);
        return (station, console);
    }

    private CargoProductPrototype GetLockedMarketProduct(EntityUid console)
    {
        var station = _station.GetOwningStation(console);
        Assert.That(station, Is.Not.Null);
        var products = _cargo.GetAvailableProducts((console, SComp<CargoOrderConsoleComponent>(console)))
            .Select(id => SProtoMan.Index(id))
            .Where(p => p.Group == "market" && p.Corporation != null && p.Cost > 0 &&
                !_cargo.CanOrderCorporateProduct(station!.Value, p))
            .OrderBy(p => p.RequiredReputationLevel).ThenBy(p => p.ID).ToArray();
        Assert.That(products, Is.Not.Empty, "No eligible locked corporate product exists in the production market.");
        return products[0];
    }

    private void Unlock(EntityUid station, CargoProductPrototype product)
    {
        var corporation = product.Corporation!.Value;
        var threshold = SProtoMan.Index(corporation).GetThreshold(product.RequiredReputationLevel);
        SetReputation(station, corporation, threshold);
        Assert.That(_cargo.CanOrderCorporateProduct(station, product), Is.True);
    }

    private async Task SetupPallet(string prototype = "CargoPalletBuy")
    {
        for (var x = 0; x <= 4; x++)
        {
            var tileCoords = MapData.GridCoords.Offset(new Vector2(x + 0.5f, 0.5f));
            await SetTile(Plating, SEntMan.GetNetCoordinates(tileCoords), MapData.Grid);
        }

        var coords = SellPalletCoords;
        await Server.WaitAssertion(() =>
        {
            SEntMan.EnsureComponent<TradeStationComponent>(MapData.Grid);
            var pallet = SEntMan.SpawnEntity(prototype, coords);
            Assert.That(Transform.AnchorEntity((pallet, null, null), coords), Is.True);
        });
        await RunTicks(5);
    }

    private EntityCoordinates SellPalletCoords => MapData.GridCoords.Offset(new Vector2(4.5f, 0.5f));

    private void PlaceOnSellPallet(EntityUid entity)
    {
        Transform.SetCoordinates(entity, SellPalletCoords);
    }

    private async Task<(EntityUid Station, EntityUid Console)> SetupPalletConsole()
    {
        var (station, console) = await SetupConsole("ComputerPalletConsole");
        await SetupPallet("CargoPalletSell");
        await Server.WaitAssertion(() => SComp<StationBankAccountComponent>(station).PrimaryCut = 1);
        return (station, console);
    }

    private ADTCargoBountyData AddRandomBountyFor(EntityUid station, ProtoId<CargoCorporationPrototype> corporation)
    {
        var database = SComp<ADTCargoBountyDatabaseComponent>(station);
        database.Group = RandomBountyGroup;
        database.MaxBounties = SProtoMan.EnumeratePrototypes<CargoCorporationPrototype>().Count();
        _cargo.AdtFillBountyDatabase(station);
        var bounty = database.Bounties.Single(data => data.Corporation == corporation);
        AssertTimedReputationReward(bounty);
        bounty = bounty with { ReputationReward = 120 };
        database.Bounties.Clear();
        database.Bounties.Add(bounty);
        database.MaxBounties = 1;
        return bounty;
    }

    private ADTCargoBountyData AddTestBounty(EntityUid station)
    {
        var database = SComp<ADTCargoBountyDatabaseComponent>(station);
        database.MaxBounties = 1;
        Assert.That(_cargo.AdtTryAddBounty(station, BountyPrototype), Is.True);
        var bounty = database.Bounties.Single();
        AssertTimedReputationReward(bounty);
        database.Bounties[0] = bounty with { ReputationReward = 120 };
        return database.Bounties[0];
    }

    private ADTCargoBountyData AddAcceptedTestBounty(EntityUid station)
    {
        return AcceptTestBounty(station, AddTestBounty(station));
    }

    private ADTCargoBountyData AddAcceptedRandomBountyFor(EntityUid station, ProtoId<CargoCorporationPrototype> corporation)
    {
        return AcceptTestBounty(station, AddRandomBountyFor(station, corporation));
    }

    private ADTCargoBountyData AcceptTestBounty(EntityUid station, ADTCargoBountyData bounty)
    {
        var database = SComp<ADTCargoBountyDatabaseComponent>(station);
        var index = database.Bounties.FindIndex(data => data.InstanceId == bounty.InstanceId);
        Assert.That(index, Is.GreaterThanOrEqualTo(0));
        var accepted = database.Bounties[index] with { Accepted = true };
        database.Bounties[index] = accepted;
        return accepted;
    }

    private ADTCargoBountyData CompleteTestBountyAndGetReplacement(EntityUid station,
        out ADTCargoBountyData completed, out EntityUid crate)
    {
        var database = SComp<ADTCargoBountyDatabaseComponent>(station);
        completed = AddAcceptedTestBounty(station);
        crate = CreateBountyCrate(station, completed, attachLabel: true, papers: 2).Crate;
        RaiseSold(station, crate);
        Assert.That(database.History, Has.Count.EqualTo(1));
        Assert.That(database.History.Single().Result, Is.EqualTo(ADTCargoBountyHistoryData.BountyResult.Completed));
        var replacement = database.Bounties.Single();
        Assert.That(replacement.Id, Is.EqualTo(completed.Id));
        Assert.That(replacement.InstanceId, Is.Not.EqualTo(completed.InstanceId));
        return replacement;
    }

    private (EntityUid Crate, EntityUid Label) CreateBountyCrate(EntityUid station, ADTCargoBountyData bounty,
        bool attachLabel = true, int papers = 2)
    {
        var label = SEntMan.SpawnEntity("PaperCargoBountyManifest", MapData.GridCoords);
        _cargo.AdtSetupBountyLabel(label, station, bounty);
        Assert.That(SComp<ADTCargoBountyLabelComponent>(label).AssociatedStationId, Is.EqualTo(station));
        Assert.That(SComp<ADTCargoBountyLabelComponent>(label).Id, Is.EqualTo(bounty.Id));
        var crate = attachLabel ? CreateCrateWithLabel(label, papers) : CreateCrate(papers);
        return (crate, label);
    }

    private EntityUid CreateCrateWithLabel(EntityUid label, int papers = 2)
    {
        var crate = CreateCrate(papers);
        var slot = SComp<PaperLabelComponent>(crate).LabelSlot;
        Assert.That(_slots.TryInsert(crate, slot, label, null), Is.True);
        Assert.That(slot.Item, Is.EqualTo(label), "The manifest must actually be attached to the crate.");
        return crate;
    }

    private EntityUid CreateCrate(int papers = 2)
    {
        var crate = SEntMan.SpawnEntity("CrateGenericSteel", MapData.GridCoords);
        for (var i = 0; i < papers; i++)
            InsertPaper(crate);
        return crate;
    }

    private void InsertPaper(EntityUid crate)
    {
        var paper = SEntMan.SpawnEntity("Paper", MapData.GridCoords);
        Assert.That(_storage.Insert(paper, crate), Is.True);
    }

    private void RaiseSold(EntityUid station, params EntityUid[] entities)
    {
        var ev = new EntitySoldEvent(new HashSet<EntityUid>(entities), station);
        SEntMan.EventBus.RaiseEvent(EventSource.Local, ref ev);
    }

    private void AssertDiverseBounties(ADTCargoBountyDatabaseComponent database)
    {
        Assert.That(database.Bounties, Has.Count.EqualTo(database.MaxBounties));
        var corporations = database.Bounties.Select(b => b.Corporation).ToArray();
        Assert.That(corporations.Distinct().Count(), Is.EqualTo(database.MaxBounties),
            "A corporation was repeated while an unrepresented corporation still had an eligible contract.");
    }
}
