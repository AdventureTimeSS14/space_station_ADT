using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.Client.ADT.Research.UI;
using Content.IntegrationTests.Tests.Interaction;
using Content.Server.Lathe;
using Content.Server.Materials;
using Content.Server.Research.Systems;
using Content.Shared.Access.Components;
using Content.Shared.Access.Systems;
using Content.Shared.ADT.Research;
using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Content.Shared.Lathe;
using Content.Shared.Research.Components;
using Content.Shared.Research.Prototypes;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Map;

namespace Content.IntegrationTests.Tests.ADT;

[TestFixture]
public sealed class StationAiOverhaulResearchTest : InteractionTest
{
    private const string Prefix = "ADTStationAi";
    private const ResearchConsoleUiKey Key = ResearchConsoleUiKey.Key;

    private async Task<EntityUid> SpawnMachine(string prototype, int x)
    {
        var coords = SEntMan.GetNetCoordinates(MapData.GridCoords.Offset(new Vector2(x + 0.5f, 0.5f)));
        await SetTile(Plating, coords, MapData.Grid);
        var machine = await Spawn(prototype, coords);
        await Server.WaitPost(() => ToggleNeedPower(machine));
        return SEntMan.GetEntity(machine);
    }

    private async Task<EntityUid> OpenResearchConsole()
    {
        var server = await SpawnMachine("ResearchAndDevelopmentServer", 2);
        await SpawnTarget("ComputerResearchAndDevelopment");
        await Server.WaitAssertion(() =>
        {
            ToggleNeedPower();
            Assert.That(SUiSys.HasUi(STarget!.Value, StationAiProgramUiKey.Projects), Is.False);
            SEntMan.EnsureComponent<AccessComponent>(SPlayer);
            Assert.That(SEntMan.System<SharedAccessSystem>().TrySetTags(SPlayer, ["Research"]), Is.True);
            Assert.That(SComp<ResearchClientComponent>(STarget!.Value).Server, Is.EqualTo(server));
        });
        await RunTicks(2);
        await Activate();
        await RunUntilSynced();
        Assert.That(IsUiOpen(Key), Is.True);
        return server;
    }

    private static void CheckPanelAlignment(ResearchConsoleMenu menu)
    {
        var tree = menu.ResearchesContainer.GlobalRect;
        var details = menu.DetailsPanel.GlobalRect;
        var toolbar = menu.Toolbar.GlobalRect;
        var tabs = menu.DisciplinesContainer.Children.ToArray();
        Assert.That(details.Top, Is.EqualTo(tree.Top).Within(0.01f));
        Assert.That(details.Bottom, Is.EqualTo(tree.Bottom).Within(0.01f));
        Assert.That(tree.Left, Is.EqualTo(toolbar.Left).Within(0.01f));
        Assert.That(details.Right, Is.EqualTo(toolbar.Right).Within(0.01f));
        Assert.That(tabs.First().GlobalRect.Left, Is.EqualTo(tree.Left).Within(0.01f));
        Assert.That(tabs.Last().GlobalRect.Right, Is.EqualTo(details.Right).Within(0.01f));
        Assert.That(details.Left - tree.Right, Is.EqualTo(8f).Within(0.01f));
        Assert.That(menu.ResearchesContainer.Children.Single().GlobalRect, Is.EqualTo(tree));
        Assert.That(menu.DetailsPanel.Width, Is.EqualTo(340f).Within(0.01f));
        Assert.That(tree.Width, Is.GreaterThan(details.Width * 1.5f));

        foreach (var tab in tabs)
        {
            Assert.That(tab.GlobalRect.Top, Is.EqualTo(tabs[0].GlobalRect.Top).Within(0.01f));
            Assert.That(tab.GlobalRect.Bottom, Is.EqualTo(tabs[0].GlobalRect.Bottom).Within(0.01f));
            Assert.That(tab.Width, Is.EqualTo(tabs[0].Width).Within(0.01f));
        }
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task HardwareUnlocksFitOnFirstSelectionWithoutResizing(bool compact)
    {
        await OpenResearchConsole();
        var menu = GetWindow<ResearchConsoleMenu>();
        if (compact)
        {
            await Client.WaitPost(() => menu.SetSize = new Vector2(1004, 580));
            await RunTicks(2);
        }
        var size = menu.Size;
        var branch = CProtoMan.EnumeratePrototypes<TechnologyPrototype>()
            .Where(tech => tech.ID.StartsWith(Prefix, StringComparison.Ordinal))
            .OrderByDescending(tech => tech.ID == Prefix + "Architecture").ToArray();
        Assert.That(branch, Is.Not.Empty);
        foreach (var tech in branch)
        {
            await Client.WaitPost(() => menu.SelectTech(tech, menu.List[tech.ID]));
            await RunTicks(2);
            await Client.WaitAssertion(() =>
            {
                CheckPanelAlignment(menu);
                var panel = menu.InfoContainer.Children.OfType<TechnologyInfoPanel>().Single();
                Assert.That(menu.Size, Is.EqualTo(size), tech.ID);
                Assert.That(menu.InfoContainer.GlobalPixelRect.Right, Is.LessThanOrEqualTo(menu.GlobalPixelRect.Right), tech.ID);
                Assert.That(panel.GlobalPixelRect.Left, Is.GreaterThanOrEqualTo(menu.InfoContainer.GlobalPixelRect.Left), tech.ID);
                Assert.That(panel.GlobalPixelRect.Right, Is.LessThanOrEqualTo(menu.InfoContainer.GlobalPixelRect.Right), tech.ID);
                Assert.That(panel.UnlocksScroll.Height, Is.Positive, tech.ID);
                Assert.That(panel.UnlocksContainer.Width, Is.Positive, tech.ID);
                Assert.That(panel.UnlocksContainer.Children.Count(), Is.EqualTo(tech.RecipeUnlocks.Count + tech.GenericUnlocks.Count), tech.ID);
                foreach (var item in panel.UnlocksContainer.Children)
                {
                    Assert.That(item.GlobalPixelRect.Right, Is.LessThanOrEqualTo(panel.GlobalPixelRect.Right), tech.ID);
                    Assert.That(item.Height, Is.Positive, tech.ID);
                    if (item is not RichTextLabel label)
                        continue;

                    Assert.That(label.GlobalPixelRect.Right, Is.LessThanOrEqualTo(panel.UnlocksScroll.GlobalPixelRect.Right), tech.ID);
                    Assert.That(label.GlobalPixelRect.Bottom, Is.LessThanOrEqualTo(panel.UnlocksScroll.GlobalPixelRect.Bottom), tech.ID);
                    if (tech.ID == Prefix + "Architecture")
                    {
                        var lineHeight = UiMan.ThemeDefaults.LabelFont.GetHeight(label.UIScale) / label.UIScale;
                        Assert.That(label.Height, Is.GreaterThan(lineHeight), tech.ID);
                    }
                }
            });
        }
        await CloseBui(Key);
    }

    [TestCase(1004, 580)]
    [TestCase(1260, 850)]
    public async Task AllBranchesKeepAlignedPanelsWhenSelectingTechnologies(int width, int height)
    {
        await OpenResearchConsole();
        var menu = GetWindow<ResearchConsoleMenu>();
        await Client.WaitPost(() => menu.SetSize = new Vector2(width, height));
        await RunTicks(2);
        var size = menu.Size;
        foreach (var tab in menu.DisciplinesContainer.Children.OfType<Button>().ToArray())
        {
            await ClickControl(tab);
            var branch = CProtoMan.EnumeratePrototypes<TechnologyPrototype>()
                .Where(tech => tech.Discipline == menu.CurrentDiscipline && menu.List.ContainsKey(tech.ID)).ToArray();
            Assert.That(branch, Is.Not.Empty, tab.Text);
            TechnologyPrototype[] selections = [];
            await Client.WaitPost(() => selections =
            [
                branch.MaxBy(tech => tech.RecipeUnlocks.Count + tech.GenericUnlocks.Count)!,
                branch.MaxBy(tech => tech.RequiredTech.Count)!,
                branch.MaxBy(tech => Loc.GetString(tech.Name).Length)!,
            ]);
            foreach (var tech in selections.Distinct())
            {
                await Client.WaitPost(() => menu.SelectTech(tech, menu.List[tech.ID]));
                await RunTicks(2);
                await Client.WaitAssertion(() =>
                {
                    CheckPanelAlignment(menu);
                    Assert.That(menu.Size, Is.EqualTo(size), tech.ID);
                    var panel = menu.InfoContainer.Children.OfType<TechnologyInfoPanel>().Single();
                    var bounds = menu.InfoContainer.GlobalRect;
                    var panelBounds = panel.GlobalRect;
                    Assert.That(panelBounds.Left, Is.GreaterThanOrEqualTo(bounds.Left - 0.01f), tech.ID);
                    Assert.That(panelBounds.Top, Is.GreaterThanOrEqualTo(bounds.Top - 0.01f), tech.ID);
                    Assert.That(panelBounds.Right, Is.LessThanOrEqualTo(bounds.Right + 0.01f), tech.ID);
                    Assert.That(panelBounds.Bottom, Is.LessThanOrEqualTo(bounds.Bottom + 0.01f), tech.ID);
                    Assert.That(panel.UnlocksScroll.Height, Is.GreaterThan(100f), tech.ID);
                    Assert.That(panel.UnlocksScroll.GlobalRect.Bottom, Is.LessThanOrEqualTo(panel.GlobalRect.Bottom), tech.ID);
                    foreach (var item in panel.UnlocksContainer.Children)
                    {
                        Assert.That(item.Height, Is.Positive, tech.ID);
                        Assert.That(item.GlobalRect.Left, Is.GreaterThanOrEqualTo(panel.GlobalRect.Left), tech.ID);
                        Assert.That(item.GlobalRect.Right, Is.LessThanOrEqualTo(panel.GlobalRect.Right), tech.ID);
                    }
                });
            }
        }
        await CloseBui(Key);
    }

    [Test]
    public async Task PointUpdatesPreserveResearchControlsAndRefreshAccess()
    {
        await OpenResearchConsole();
        var menu = GetWindow<ResearchConsoleMenu>();
        await Client.WaitAssertion(() =>
        {
            var dragContainer = menu.FindControl<Control>("DragContainer");
            var tech = dragContainer.Children.OfType<ResearchConsoleItem>().First().Prototype;
            var researches = new Dictionary<string, ResearchAvailablity>(menu.List)
            {
                [tech.ID] = ResearchAvailablity.Unavailable,
            };
            var initial = new ResearchConsoleBoundInterfaceState(0, researches);
            menu.UpdatePanels(initial);
            menu.UpdateInformationPanel(initial);
            menu.SelectTech(tech, ResearchAvailablity.Unavailable);
            var panel = menu.InfoContainer.Children.OfType<TechnologyInfoPanel>().Single();
            var tabs = menu.DisciplinesContainer.Children.ToArray();
            var cards = dragContainer.Children.ToArray();
            var tiers = menu.FindControl<BoxContainer>("TierDisplayContainer");
            var indicators = tiers.Children.ToArray();
            Assert.That(indicators, Is.Not.Empty);
            var points = menu.FindControl<RichTextLabel>("ResearchAmountLabel");
            var previousPoints = points.Text;
            var update = new ResearchConsoleBoundInterfaceState(initial.Points + 1, new(researches));
            menu.UpdatePanels(update);
            menu.UpdateInformationPanel(update);
            Assert.That(menu.DisciplinesContainer.Children, Is.EqualTo(tabs));
            Assert.That(dragContainer.Children, Is.EqualTo(cards));
            Assert.That(tiers.Children, Is.EqualTo(indicators));
            Assert.That(menu.InfoContainer.Children.Single(), Is.SameAs(panel));
            Assert.That(points.Text, Is.Not.EqualTo(previousPoints));
            Assert.That(panel.FindControl<Button>("ResearchButton").Disabled, Is.True);

            var unlocked = new ResearchConsoleBoundInterfaceState(tech.Cost, new(researches)
            {
                [tech.ID] = ResearchAvailablity.Available,
            });
            menu.UpdatePanels(unlocked);
            menu.UpdateInformationPanel(unlocked);
            Assert.That(menu.DisciplinesContainer.Children, Is.EqualTo(tabs));
            Assert.That(tiers.Children, Is.EqualTo(indicators));
            panel = menu.InfoContainer.Children.OfType<TechnologyInfoPanel>().Single();
            var research = panel.FindControl<Button>("ResearchButton");
            Assert.That(research.Disabled, Is.False);
            var access = CEntMan.System<SharedAccessSystem>();
            var tags = CEntMan.GetComponent<AccessComponent>(CPlayer).Tags.ToArray();
            try
            {
                Assert.That(access.TrySetTags(CPlayer, []), Is.True);
                menu.UpdatePanels(unlocked);
                menu.UpdateInformationPanel(unlocked);
                Assert.That(menu.InfoContainer.Children.Single(), Is.SameAs(panel));
                Assert.That(research.Disabled, Is.True);
                Assert.That(research.ToolTip, Is.EqualTo(Loc.GetString("research-console-no-access-popup")));
            }
            finally
            {
                access.TrySetTags(CPlayer, tags);
                menu.UpdateInformationPanel(unlocked);
            }
            Assert.That(research.Disabled, Is.False);
            Assert.That(research.ToolTip, Is.Null);
        });
        await CloseBui(Key);
    }

    [Test]
    public async Task ResearchPurchasesUnlockHardwareOnTheCorrectLathes()
    {
        var server = await OpenResearchConsole();
        var console = STarget!.Value;
        var circuit = await SpawnMachine("CircuitImprinter", 3);
        var protolathe = await SpawnMachine("Protolathe", 4);
        var research = SEntMan.System<ResearchSystem>();
        var lathe = SEntMan.System<LatheSystem>();
        var storage = SEntMan.System<MaterialStorageSystem>();
        string[] circuits = ["Cpu", "ServerMachineCircuitboard", "CpuAdvanced", "CpuBluespace", "CpuExperimental", "OverclockerMachineCircuitboard"];
        string[] parts = ["Ram", "Rack", "RamAdvanced", "RamSuper", "RamBluespace"];

        void VerifyRecipes(EntityUid uid, string[] expected)
        {
            var recipes = lathe.GetAvailableRecipes(uid, SComp<LatheComponent>(uid));
            var hardware = recipes.Select(id => id.Id).Where(id => id.StartsWith(Prefix, StringComparison.Ordinal));
            Assert.That(hardware, Is.EquivalentTo(expected.Select(id => Prefix + id)));
        }

        await Server.WaitAssertion(() =>
        {
            VerifyRecipes(circuit, circuits[..2]);
            VerifyRecipes(protolathe, parts[..2]);
            Assert.That(lathe.CanProduce(protolathe, Prefix + "Rack"), Is.False);
            research.ModifyServerPoints(server, 114000);
            Assert.That(research.UnlockTechnology(console, Prefix + "Systems", SPlayer), Is.False);
            Assert.That(research.UnlockTechnology(console, "AlternativeResearch", SPlayer), Is.True);
            Assert.That(research.UnlockTechnology(console, Prefix + "CpuAdvanced", SPlayer), Is.False);
            Assert.That(research.UnlockTechnology(console, Prefix + "Systems", SPlayer), Is.True);
            Assert.That(research.UnlockTechnology(console, Prefix + "RamSuper", SPlayer), Is.False);
            Assert.That(research.UnlockTechnology(console, Prefix + "CpuExperimental", SPlayer), Is.False);
        });

        await SendBui(Key, new ConsoleUnlockTechnologyMessage(Prefix + "CpuAdvanced"));
        await SendBui(Key, new ConsoleUnlockTechnologyMessage(Prefix + "CpuAdvanced"));
        await Client.WaitAssertion(() =>
        {
            var menu = GetWindow<ResearchConsoleMenu>();
            Assert.That(menu.List[Prefix + "CpuAdvanced"], Is.EqualTo(ResearchAvailablity.Researched));
            Assert.That(menu.List[Prefix + "CpuSlot2"], Is.EqualTo(ResearchAvailablity.Available));
            menu.SelectTech(CProtoMan.Index<TechnologyPrototype>(Prefix + "CpuSlot2"), ResearchAvailablity.Available);
            var panel = menu.InfoContainer.Children.OfType<TechnologyInfoPanel>().Single();
            Assert.That(panel.UnlocksContainer.Children.OfType<RichTextLabel>().Count(), Is.EqualTo(1));
            Assert.That(panel.MissingRequirements.Visible, Is.False);
            var bluespace = CProtoMan.Index<TechnologyPrototype>(Prefix + "CpuBluespace");
            menu.SelectTech(bluespace, menu.List[bluespace.ID]);
            panel = menu.InfoContainer.Children.OfType<TechnologyInfoPanel>().Single();
            var storage = CProtoMan.Index(bluespace.RequiredTech.Single(id => id.Id == "BluespaceStorage"));
            Assert.That(panel.MissingRequirements.Visible, Is.True);
            Assert.That(panel.MissingRequirements.Text, Does.Contain(Loc.GetString(CProtoMan.Index(storage.Discipline).Name)));
        });

        await Server.WaitAssertion(() =>
        {
            var points = SComp<ResearchServerComponent>(server);
            Assert.That(points.Points, Is.EqualTo(90000));
            VerifyRecipes(circuit, circuits[..3]);
            void Buy(string id, bool expected = true) =>
                Assert.That(research.UnlockTechnology(console, Prefix + id, SPlayer), Is.EqualTo(expected), id);

            Buy("CpuBluespace", false);
            Buy("RamAdvanced");
            Buy("RamSuper");
            Buy("RamBluespace", false);
            Buy("CpuSlot2");
            Buy("Architecture", false);
            Buy("RamSlot2");
            Buy("CpuSlot3", false);
            Buy("RamSlot3", false);
            Buy("Architecture");
            Buy("BluespaceArchitecture", false);
            Buy("CpuSlot3");
            Buy("RamSlot3");
            Buy("CpuSlot4", false);
            Buy("RamSlot4", false);
            research.AddTechnology(server, "BluespaceStorage");
            Buy("CpuBluespace");
            Buy("RamBluespace");
            Buy("BluespaceArchitecture");
            Buy("CpuSlot4");
            Buy("RamSlot4");
            VerifyRecipes(circuit, circuits[..4]);
            research.ModifyServerPoints(server, -1);
            Buy("CpuExperimental", false);
            research.ModifyServerPoints(server, 1);
            Buy("CpuExperimental");
            Assert.That(points.Points, Is.Zero);

            foreach (var (uid, ids) in new[] { (circuit, circuits), (protolathe, parts) })
            {
                VerifyRecipes(uid, ids);
                foreach (var id in ids)
                {
                    var recipe = SProtoMan.Index<LatheRecipePrototype>(Prefix + id);
                    Assert.That(recipe.Materials, Is.Not.Empty);
                    foreach (var (material, amount) in recipe.Materials)
                        Assert.That(storage.TryChangeMaterialAmount(uid, material, amount), Is.True, material.Id);
                    Assert.That(lathe.TryAddToQueue(uid, recipe, 1), Is.True, id);
                }
                Assert.That(lathe.TryStartProducing(uid), Is.True);
                foreach (var id in ids)
                {
                    lathe.FinishProducing(uid);
                    Assert.That(SEntMan.GetEntities().Any(item => SComp<MetaDataComponent>(item).EntityPrototype?.ID == Prefix + id), Is.True, id);
                }
            }
        });
        await CloseBui(Key);
    }
}
