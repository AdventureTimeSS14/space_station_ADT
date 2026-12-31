#nullable enable

using System;
using System.Linq;
using System.Numerics;
using Content.Client.ADT.Silicons.StationAiOverhaul.UI;
using Content.IntegrationTests.Tests.Interaction;
using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Localization;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests.ADT;

[TestFixture]
public sealed class StationAiOverhaulProjectWindowTest : InteractionTest
{
    private async Task<AiProjectsWindow> OpenProjects(AiProjectsUpdateMessage view, Vector2? size = null)
    {
        await Client.WaitPost(() =>
        {
            var window = new AiProjectsWindow();
            if (size is { } initialSize)
                window.SetSize = initialSize;
            window.Panel.UpdateState(view);
            window.OpenCentered();
        });
        await RunTicks(2);
        return GetWindow<AiProjectsWindow>();
    }

    private async Task SelectBranch(AiProjectPanel panel, AiProjectBranch branch)
    {
        await Client.WaitPost(() => panel.Branches.CurrentTab = (int) branch);
        await RunTicks(2);
        Assert.That(panel.Tree.VisibleInTree, Is.True);
    }

    private async Task Refresh(AiProjectPanel panel, AiProjectsUpdateMessage view)
    {
        await Client.WaitPost(() => panel.UpdateState(view));
        await RunTicks(2);
    }

    protected override async Task TearDown()
    {
        await Client.WaitPost(() =>
        {
            if (TryFindWindow<AiProjectsWindow>(out var window))
                window.Close();
        });
        await base.TearDown();
    }

    private void CheckTextFits(Label label)
    {
        var font = label.FontOverride ?? (label.TryGetStyleProperty<Font>(Label.StylePropertyFont, out var style)
            ? style : UiMan.ThemeDefaults.LabelFont);
        var width = 0;
        foreach (var rune in label.Text!.EnumerateRunes())
            width += font.GetCharMetrics(rune, label.UIScale)?.Advance ?? 0;
        Assert.That(width, Is.Positive, label.Text);
        var size = label.Size * label.UIScale;
        Assert.That(size.X, Is.GreaterThanOrEqualTo(width - 0.001f), label.Text);
        Assert.That(size.Y, Is.GreaterThanOrEqualTo(font.GetHeight(label.UIScale) - 0.001f), label.Text);
    }

    private void CheckVisibleText(Control parent)
    {
        var previousEnd = 0;
        foreach (var child in parent.Children)
        {
            if (!child.Visible)
                continue;

            if (child is Label { Text.Length: > 0 } label)
                CheckTextFits(label);

            var name = child is Label text ? text.Text : child.Name;
            Assert.That(child.PixelRect.Left, Is.GreaterThanOrEqualTo(0), name);
            Assert.That(child.PixelRect.Right, Is.LessThanOrEqualTo(parent.PixelWidth), name);
            if (parent is BoxContainer box)
            {
                var vertical = box.Orientation == BoxContainer.LayoutOrientation.Vertical;
                var rect = child.PixelRect;
                Assert.That(vertical ? rect.Top : rect.Left, Is.GreaterThanOrEqualTo(previousEnd), name);
                previousEnd = vertical ? rect.Bottom : rect.Right;
            }
            CheckVisibleText(child);
        }
    }

    private void CheckProjectLayout(AiProjectPanel panel, Vector2 size)
    {
        panel.Measure(size);
        panel.Arrange(UIBox2.FromDimensions(Vector2.Zero, size));
        var tree = panel.Tree;
        Assert.That(tree.GlobalRect.Left, Is.GreaterThanOrEqualTo(panel.GlobalRect.Left));
        Assert.That(tree.GlobalRect.Right, Is.LessThanOrEqualTo(panel.Details.GlobalRect.Left));
        Assert.That(panel.Details.GlobalRect.Right, Is.LessThanOrEqualTo(panel.GlobalRect.Right));
        Assert.That(panel.Details.GlobalRect.Encloses(panel.Preview.GlobalRect), Is.True);
        Assert.That(panel.Preview.Size, Is.EqualTo(new Vector2(48, 48)));
        Assert.That(panel.Preview.TextureScale, Is.EqualTo(new Vector2(2, 2)));
        CheckVisibleText(panel);
        CheckLinks(panel);
        var bottom = tree.GlobalPixelRect.Top;
        foreach (var id in tree.Projects)
        {
            var row = tree[id];
            Assert.That(row.Icon.Size, Is.EqualTo(new Vector2(24, 24)), id.ToString());
            Assert.That(row.Icon.Texture?.Size, Is.EqualTo(new Vector2i(24, 24)), id.ToString());
            Assert.That(row.GlobalPixelRect.Top, Is.GreaterThanOrEqualTo(bottom));
            bottom = row.GlobalPixelRect.Bottom;
            Assert.That(bottom, Is.LessThanOrEqualTo(tree.GlobalPixelRect.Bottom));
            Assert.That(row.GlobalRect.Encloses(row.Icon.GlobalRect), Is.True, id.ToString());
            Assert.That(row.Icon.GlobalPixelRect.Right, Is.LessThan(row.Title.GlobalPixelRect.Left));
            Assert.That(row.Number.GlobalPixelRect.Right, Is.LessThan(row.Icon.GlobalPixelRect.Left));
            Assert.That(row.Title.GlobalPixelRect.Right, Is.LessThan(row.Status.GlobalPixelRect.Left));
            Assert.That(row.Status.GlobalPixelRect.Right, Is.LessThanOrEqualTo(row.GlobalPixelRect.Right));
        }
    }

    private static void CheckLinks(AiProjectPanel panel)
    {
        var bottom = panel.Links.GlobalRect.Top;
        foreach (var control in panel.Links.Children)
        {
            Assert.That(control.GlobalRect.Top, Is.GreaterThanOrEqualTo(bottom));
            bottom = control.GlobalRect.Bottom;
            if (control is not Button button)
                continue;
            Assert.That(button.Height, Is.GreaterThanOrEqualTo(34f), button.Text);
            Assert.That(button.GlobalRect.Right, Is.LessThanOrEqualTo(panel.Details.GlobalRect.Right), button.Text);
        }
        Assert.That(bottom, Is.LessThanOrEqualTo(panel.Links.GlobalRect.Bottom + 0.01f), panel.Tree.Selected.ToString());
    }

    [Test]
    public async Task ProjectsStayHiddenUntilTheFirstStateArrives()
    {
        await Client.WaitAssertion(() =>
        {
            using var panel = new AiProjectPanel(CProtoMan);
            Assert.That(panel.Tree.Projects.All(id => !panel.Tree[id].Visible), Is.True);
            panel.Search.SetText("#001", invokeEvent: true);
            Assert.That(panel.Empty.Visible, Is.True);
            Assert.That(panel.Details.Visible, Is.False);
            panel.UpdateState(new AiProjectsUpdateMessage());
            Assert.That(panel.FindControl<Label>("ProcessorLabel").Text, Is.Not.Null.And.Not.Empty);
            Assert.That(panel.FindControl<Label>("MemoryLabel").Text, Is.Not.Null.And.Not.Empty);
        });
    }

    [TestCase(920, 570)]
    [TestCase(1260, 775)]
    public async Task ResearchTimerFitsWhenProgressChangesWithoutResizing(int width, int height)
    {
        var catalog = AiProjects.Load(SProtoMan);
        var diagnostics = catalog.Values.Single(def => def.ID == "GridInventory").Number;
        var view = new AiProjectsUpdateMessage { Resources = new() { Cpu = 1, Ram = 1 } };
        foreach (var (id, def) in catalog)
            view.Projects.Add(new AiProjectView(id, 0, def.Cost, true, false, false, 0, 0, 2, true));

        var window = await OpenProjects(view, new Vector2(width, height));
        var size = window.Size;
        var panel = window.Panel;
        await SelectBranch(panel, AiProjectBranch.General);
        await ClickControl(panel.Tree[diagnostics]);
        Assert.That(panel.TimeLeft.Text, Is.Null.Or.Empty);
        await CheckProgress(0, 50, "00:20:00");
        await CheckProgress(129, 50, "00:15:42");
        Assert.That(panel.ProgressPercent.Text, Is.EqualTo("21 %"));
        await CheckProgress(129, 0, null);
        await CheckProgress(129, 50, "00:15:42");
        await CheckProgress(129, 0, null);
        await ClickControl(panel.Tree[AiProjectId.Shock]);
        await CheckProgress(0, 1, "3.11:20:00");
        await CheckProgress(1, 0, null);
        await SelectBranch(panel, AiProjectBranch.Core);
        await ClickControl(panel.Tree[AiProjectId.Examine]);
        await CheckProgress(399, 100, "01:00:01");
        await CheckProgress(400, 100, "01:00:00");
        await CheckProgress(3999, 100, "00:00:01");
        await CheckProgress(4000, 100, "00:00:00");
        Assert.That(panel.ProgressPercent.Text, Is.EqualTo("100 %"));

        async Task CheckProgress(int progress, int share, string? time)
        {
            var index = view.Projects.FindIndex(p => p.Id == panel.Tree.Selected);
            view.Projects[index] = view.Projects[index] with { Progress = progress, Allocation = share };
            view.Resources.UsedCpuPercent = view.Projects.Sum(p => p.Allocation);
            await Refresh(panel, new AiProjectsUpdateMessage { Resources = view.Resources, Projects = [view.Projects[index]] });
            await Client.WaitAssertion(() =>
            {
                Assert.That(window.Size, Is.EqualTo(size));
                Assert.That(panel.TimeLeft.Text, Is.EqualTo(time ?? Loc.GetString("adt-ai-research-paused")));
                Assert.That(panel.ProgressText.GlobalPixelRect.Right, Is.LessThan(panel.TimeLeft.GlobalPixelRect.Left));
                Assert.That(panel.TimeLeft.GlobalPixelRect.Bottom, Is.LessThan(panel.ProgressPercent.GlobalPixelRect.Top));
                Assert.That(panel.Progress.GlobalRect.Right, Is.LessThan(panel.ProgressPercent.GlobalRect.Left));
                Assert.That(panel.ProgressPercent.GlobalRect.Right, Is.LessThanOrEqualTo(panel.Details.GlobalRect.Right));
                Assert.That(panel.Progress.Width, Is.Positive);
                CheckVisibleText(panel);
            });
        }
    }

    [TestCase(1260, 775)]
    [TestCase(920, 570)]
    public async Task ProjectDetailsFitWhenSwitchingWithoutResizing(int width, int height)
    {
        var view = new AiProjectsUpdateMessage { Resources = new() { Cpu = 1.2f, Ram = 1 } };
        foreach (var (id, def) in AiProjects.Load(SProtoMan))
            view.Projects.Add(new AiProjectView(id, 0, def.Cost, true, false, false, 0, 0, 2, true));

        var window = await OpenProjects(view, new Vector2(width, height));
        var panel = window.Panel;
        Assert.That(panel.Width, Is.InRange(width - 40f, (float) width));
        await SelectBranch(panel, AiProjectBranch.Borg);
        await ClickControl(panel.Tree[AiProjectId.BorgMaintenance]);
        var borg = view.Projects.FindIndex(p => p.Id == AiProjectId.BorgMaintenance);
        foreach (var share in new[] { 25, 0 })
        {
            view.Resources.UsedCpuPercent = share;
            view.Projects[borg] = view.Projects[borg] with { Progress = 8, Allocation = share };
            await Refresh(panel, view);
            Assert.That(panel.TimeLeft.Text, Is.Not.Null.And.Not.Empty);
            Assert.That(panel.TimeLeft.Height, Is.Positive);
            Assert.That(panel.ProgressText.GlobalRect.Right, Is.LessThan(panel.TimeLeft.GlobalRect.Left));
            Assert.That(panel.TimeLeft.GlobalRect.Bottom, Is.LessThan(panel.ProgressPercent.GlobalRect.Top));
            Assert.That(panel.TimeLeft.GlobalRect.Bottom, Is.LessThan(panel.AllocationRow.GlobalRect.Top));
            var definitions = AiProjects.Load(SProtoMan);
            var children = definitions.Values.Count(d => d.Requires?.Id == definitions[AiProjectId.BorgMaintenance].ID);
            Assert.That(panel.Links.Children.OfType<Button>().Count(), Is.EqualTo(children));
            CheckLinks(panel);
        }

        foreach (var branch in new[] { AiProjectBranch.General, AiProjectBranch.Core, AiProjectBranch.Borg })
        {
            await SelectBranch(panel, branch);
            foreach (var id in panel.Tree.Projects)
            {
                var row = panel.Tree[id];
                var name = row.Definition.ID;
                await ClickControl(row);
                Assert.That(panel.Tree.Selected, Is.EqualTo(id), name);
                await Client.WaitAssertion(() => CheckVisibleText(panel.Details));
                Assert.That(panel.Description.DesiredSize.Y, Is.Positive, name);
                Assert.That(panel.Description.Height, Is.EqualTo(panel.Description.DesiredSize.Y).Within(0.01f), name);
                Assert.That(panel.Description.GlobalRect.Bottom, Is.LessThan(panel.Work.GlobalRect.Top), name);
                Assert.That(panel.Work.GlobalRect.Bottom, Is.LessThan(panel.AllocationRow.GlobalRect.Top), name);
                if (panel.Links.Visible)
                {
                    Assert.That(panel.AllocationRow.GlobalRect.Bottom, Is.LessThan(panel.Links.GlobalRect.Top), name);
                    CheckLinks(panel);
                }
                if (name == "BorgInductiveFeed")
                    Assert.That(row.Description, Does.Match("0[.,]1(?![0-9])"));
                if (name == "ScienceYield")
                    Assert.That(row.Description, Does.Match("0[.,]15(?![0-9])"));
            }
        }

        await ClickControl(panel.Tree[AiProjectId.BorgMaintenance]);
        view.Projects[borg] = view.Projects[borg] with { Researched = true, CanAllocate = false };
        await Refresh(panel, view);
        Assert.That(panel.Work.Visible, Is.False);
        Assert.That(panel.AllocationRow.Visible, Is.False);
        Assert.That(panel.Description.GlobalRect.Bottom, Is.LessThan(panel.Links.GlobalRect.Top));
        CheckLinks(panel);

        await SelectBranch(panel, AiProjectBranch.Core);
        await Client.WaitPost(() =>
        {
            var area = (ScrollContainer) panel.Branches.GetChild((int) AiProjectBranch.Core);
            area.VScrollTarget = 0;
            area.VScroll = 0;
        });
        await RunTicks(2);
        await ClickControl(panel.Tree[AiProjectId.MedicalHud]);
        Assert.That(panel.Tree.Selected, Is.EqualTo(AiProjectId.MedicalHud));
        var program = view.Projects.FindIndex(p => p.Id == AiProjectId.MedicalHud);
        foreach (var running in new[] { false, true })
        {
            view.Projects[program] = view.Projects[program] with { Researched = true, CanAllocate = false, Running = running };
            await Refresh(panel, view);
            Assert.That(panel.High.VisibleInTree, Is.True);
            await Client.WaitAssertion(() => CheckVisibleText(panel));
        }
    }

    [Test]
    public async Task ProjectFiltersAndAllocationDraftSurviveProgressUpdates()
    {
        var catalog = AiProjects.Load(SProtoMan);
        var view = new AiProjectsUpdateMessage { Resources = new() { Cpu = 1, Ram = 1 } };
        foreach (var (id, def) in catalog)
            view.Projects.Add(new AiProjectView(id, 0, def.Cost, def.Requires == null, false, false, 0, 0, 2, def.Requires == null));
        var panel = (await OpenProjects(view)).Panel;
        var projects = new System.Collections.Generic.List<AiProjectId>();
        foreach (var branch in new[] { AiProjectBranch.General, AiProjectBranch.Borg, AiProjectBranch.Core })
        {
            await SelectBranch(panel, branch);
            await Client.WaitAssertion(() =>
            {
                Assert.That(catalog[panel.Tree.Selected].Branch, Is.EqualTo(branch));
                CheckProjectLayout(panel, new Vector2(900, 570));
                CheckProjectLayout(panel, new Vector2(1240, 720));
                foreach (var id in panel.Tree.Projects)
                {
                    panel.Search.SetText($"#{catalog[id].Index:000}", invokeEvent: true);
                    Assert.That(panel.Tree.Selected, Is.EqualTo(id));
                    Assert.That(panel.Preview.Texture, Is.SameAs(panel.Tree[id].Icon.Texture), catalog[id].ID);
                    Assert.That(panel.Preview.Texture?.Size, Is.EqualTo(new Vector2i(24, 24)), catalog[id].ID);
                    var expectedLinks = catalog.Values.Count(p => p.Requires?.Id == catalog[id].ID)
                                        + (catalog[id].Requires == null ? 0 : 1);
                    Assert.That(panel.Links.Children.OfType<Button>().Count(), Is.EqualTo(expectedLinks));
                    foreach (var size in new[] { new Vector2(900, 570), new Vector2(1240, 720) })
                    {
                        panel.Measure(size);
                        panel.Arrange(UIBox2.FromDimensions(Vector2.Zero, size));
                        CheckLinks(panel);
                    }
                }
                panel.Search.SetText(string.Empty, invokeEvent: true);
            });
            projects.AddRange(panel.Tree.Projects);
            foreach (var id in panel.Tree.Projects)
            {
                Assert.That(panel.Tree[id].Number.Text, Is.EqualTo($"#{catalog[id].Index:000}"));
                Assert.That(panel.Tree[id].Status.Text, Is.Not.Null.And.Not.Empty);
                if (catalog[id].Requires is { } parent)
                    Assert.That(panel.Tree.Projects, Does.Contain(SProtoMan.Index(parent).Number));
            }
            if (branch == AiProjectBranch.Borg)
                Assert.That(panel.Tree.Projects, Is.SupersetOf(new[] { AiProjectId.BorgMaintenance, AiProjectId.BorgEfficiency }));
        }
        Assert.That(projects, Is.EquivalentTo(catalog.Keys));
        await Client.WaitAssertion(() =>
        {
            panel.Search.SetText("#004", invokeEvent: true);
            Assert.That(panel.Tree.Selected, Is.EqualTo(AiProjectId.Examine));
            Assert.That(panel.Tree.Projects.Count(id => panel.Tree[id].Visible), Is.EqualTo(1));
            panel.Search.SetText("#999", invokeEvent: true);
            Assert.That(panel.Empty.Visible, Is.True);
            Assert.That(panel.Details.Visible, Is.False);
        });
        await ClickControl(panel.ClearSearch);
        Assert.That(panel.Search.Text, Is.Empty);
        Assert.That(panel.Details.Visible, Is.True);
        await ClickControl(panel.Active);
        Assert.That(panel.Empty.Visible, Is.True);
        Assert.That(panel.Details.Visible, Is.False);
        await SelectBranch(panel, AiProjectBranch.General);
        Assert.That(panel.Details.Visible, Is.False);
        await SelectBranch(panel, AiProjectBranch.Core);
        await ClickControl(panel.Available);
        Assert.That(panel.Details.Visible, Is.True);
        Assert.That(panel.Tree[AiProjectId.Examine].Visible, Is.False);
        await Client.WaitPost(() => panel.Search.SetText("002", invokeEvent: true));
        await ClickControl(panel.Tree[AiProjectId.MedicalHud]);
        await ClickControl(panel.Links.Children.OfType<Button>().First());
        Assert.That(panel.Search.Text, Is.Empty);
        Assert.That(panel.All.Pressed, Is.True);
        Assert.That(panel.Tree.Selected, Is.EqualTo(AiProjectId.Examine));
        Assert.That(panel.Tree[AiProjectId.Examine].Pressed, Is.True);
        Assert.That(panel.AllocationRow.Visible, Is.False);
        await ClickControl(panel.Links.Children.OfType<Button>().First());
        Assert.That(panel.Tree.Selected, Is.EqualTo(AiProjectId.MedicalHud));
        var medical = panel.Tree[AiProjectId.MedicalHud];
        await ClickControl(medical);
        await Client.WaitAssertion(() => Assert.That(medical.Title.Text, Is.EqualTo(Loc.GetString(catalog[AiProjectId.MedicalHud].Name))));
        Assert.That(panel.AllocationRow.Visible, Is.True);
        await ClickControl(panel.Quarter);
        for (var i = 0; i < 10; i++)
            await ClickControl(panel.More);
        var index = view.Projects.FindIndex(p => p.Id == AiProjectId.MedicalHud);
        view.Projects[index] = view.Projects[index] with { Progress = 250 };
        await Refresh(panel, view);
        Assert.That(medical.Pressed, Is.True);
        Assert.That(panel.Tree.Selected, Is.EqualTo(AiProjectId.MedicalHud));
        Assert.That(panel.Progress.GetAsRatio(), Is.EqualTo(0.25f));
        Assert.That(panel.ProgressPercent.Text, Is.EqualTo("25 %"));
        Assert.That(panel.Allocation, Is.EqualTo(35));

        var camera = view.Projects.FindIndex(p => p.Id == AiProjectId.CameraSpeed);
        foreach (var (used, expected) in new[] { (20, 35), (80, 20) })
        {
            view.Resources.UsedCpuPercent = used;
            view.Projects[camera] = view.Projects[camera] with { Allocation = used };
            await Refresh(panel, view);
            Assert.That(panel.Tree.Selected, Is.EqualTo(AiProjectId.MedicalHud));
            Assert.That(panel.Allocation, Is.EqualTo(expected));
            Assert.That(panel.More.Disabled, Is.EqualTo(used + expected == 100));
        }
    }
}
