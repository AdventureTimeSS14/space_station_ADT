using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.Client.ADT.Medical.CrewMonitoring;
using Content.Client.ADT.Silicons.StationAiOverhaul;
using Content.IntegrationTests.Tests.Interaction;
using Content.Shared.ADT.Medical.CrewMonitoring;
using Content.Shared.ADT.Medical.SuitSensors;
using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Content.Shared.Silicons.StationAi;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Input;

namespace Content.IntegrationTests.Tests.ADT;

[TestFixture]
public sealed class StationAiOverhaulExtensionsWindowTest : InteractionTest
{
    private StationAiExtensionWindow _window = default!;
    private readonly List<StationAiExtensionMessage> _messages = new();

    private static IEnumerable<Control> Descendants(Control parent)
    {
        foreach (var child in parent.Children)
        {
            yield return child;
            foreach (var descendant in Descendants(child))
                yield return descendant;
        }
    }

    private Button FindButton(string key) => Descendants(_window).OfType<Button>().Single(b => b.Text == Client.ResolveDependency<ILocalizationManager>().GetString(key));

    private TabContainer Pages => Descendants(_window).OfType<TabContainer>().Single();

    private StationAiExtensionWindow.ProjectPage Page(AiProjectId project) =>
        Pages.Children.OfType<StationAiExtensionWindow.ProjectPage>().Single(page => page.Project == project);

    private async Task SelectPage(AiProjectId page)
    {
        await Client.WaitPost(() => Pages.CurrentTab = Page(page).GetPositionInParent());
        await AssertPageLayout(page);
    }

    private async Task AssertPageLayout(AiProjectId page)
    {
        await RunTicks(2);
        await Client.WaitAssertion(() =>
        {
            Assert.That(Page(page).VisibleInTree, Is.True);
            Assert.That(TabContainer.GetTabVisible(Page(page)), Is.True);
            foreach (var control in Descendants(_window).Where(c => c.VisibleInTree && c is Button or LineEdit or OptionButton))
            {
                var outer = _window.GlobalRect;
                var rect = control.GlobalRect;
                Assert.That(rect.Left >= outer.Left - 0.01f && rect.Right <= outer.Right + 0.01f &&
                            rect.Top >= outer.Top - 0.01f && rect.Bottom <= outer.Bottom + 0.01f, Is.True,
                    $"Page {page}, {(control as Button)?.Text ?? control.GetType().Name}: {rect}, window: {outer}");
            }
        });
    }

    [Test]
    public async Task MonitorWatchReflectsOnlyConfirmedTargets()
    {
        await Server.WaitPost(() =>
        {
            SEntMan.EnsureComponent<StationAiHeldComponent>(SPlayer);
            var display = SEntMan.EnsureComponent<StationAiSensorDisplayComponent>(SPlayer);
            display.CanTrack = true;
            SEntMan.Dirty(SPlayer, display);
        });
        await RunUntilSynced();
        ADTCrewMonitoringWindow monitor = default!;
        Button watch = default!;
        var requests = new List<(NetEntity, bool)>();
        var target = new NetEntity(42);
        await Client.WaitAssertion(() =>
        {
            monitor = new ADTCrewMonitoringWindow { OnAiWatch = (uid, medical) => requests.Add((uid, medical)) };
            var sensor = new ADTSuitSensorStatus(target, target, "Patient", "Doctor", "JobIconMedicalDoctor", [])
                { IsAlive = true, Mode = ADTSuitSensorMode.SensorVitals };
            var state = new ADTCrewMonitoringState([sensor], false, true, "", "", "", false, false, hasScanned: true);
            monitor.ShowSensors(state, CPlayer, null);
            monitor.OpenCentered();
            watch = Descendants(monitor).OfType<Button>().Single(b => b.Text == Loc.GetString("adt-ai-watch-camera"));
        });
        await RunTicks(2);
        await ClickControl(watch);
        await Client.WaitAssertion(() =>
        {
            Assert.That(requests, Is.EqualTo(new[] { (target, false) }));
            Assert.That(watch.Pressed, Is.False);
            var display = CEntMan.GetComponent<StationAiSensorDisplayComponent>(CPlayer);
            display.Tracked.Add(target);
            monitor.UpdateAiWatch(display);
            Assert.That(watch.Pressed, Is.True);
            monitor.UpdateAiWatch(null);
            Assert.That(watch.Visible, Is.False);
            monitor.Close();
        });
    }

    [Test]
    public async Task EveryExtensionControlSendsItsOwnCommandAndHandlesEmptyState()
    {
        _messages.Clear();
        var bot = new NetEntity(42);
        var otherBot = new NetEntity(43);
        var state = new StationAiExtensionState
        {
            CanBank = true,
            CanSpeak = true,
            CanReadLaws = true,
            SelectingBot = true,
            Dormant = true,
            Reserve = 200,
            Jobs = [AiProjectId.MedicalHud],
            Bots = new() { { bot, "Test bot" }, { otherBot, "Other bot" } },
            Laws = new() { string.Join(" ", Enumerable.Repeat("Long law change", 120)) },
        };
        await Client.WaitPost(() =>
        {
            _window = new StationAiExtensionWindow { SetSize = new Vector2(560, 500) };
            _window.OnCommand += _messages.Add;
            _window.ShowState(state);
            _window.OpenCentered();
        });
        await SelectPage(AiProjectId.ComputeBank);
        await ClickControl(FindButton("adt-ai-bank-spend"));
        await SelectPage(AiProjectId.DispatchBot);
        var otherBotButton = Descendants(_window).OfType<Button>().Single(b => b.Text == "Other bot");
        await ClickControl(otherBotButton);
        await ClickControl(otherBotButton);
        await Client.WaitAssertion(() => Assert.That(otherBotButton.Pressed, Is.True));
        await Client.WaitPost(() => _window.ShowState(state));
        await Client.WaitAssertion(() =>
        {
            Assert.That(Page(AiProjectId.DispatchBot).VisibleInTree, Is.True);
            Assert.That(otherBotButton.Pressed, Is.True);
            state.Bots[otherBot] = "Renamed bot";
            _window.ShowState(state);
            var renamed = Descendants(_window).OfType<Button>().Single(b => b.Text == "Renamed bot");
            Assert.That(renamed.Pressed, Is.True);
        });
        await ClickControl(FindButton("adt-ai-bot-send"));
        await SelectPage(AiProjectId.CameraSpeech);
        await Client.WaitPost(() => Descendants(_window).OfType<LineEdit>().Single().SetText("Camera message", invokeEvent: true));
        await RunTicks(1);
        await ClickControl(FindButton("adt-ai-camera-speak"));
        await Client.WaitPost(() => Descendants(_window).OfType<LineEdit>().Single().SetText("Entered with keyboard", invokeEvent: true));
        await Client.WaitPost(() => Descendants(_window).OfType<LineEdit>().Single().GrabKeyboardFocus());
        await ClickControl(Descendants(_window).OfType<LineEdit>().Single(), EngineKeyFunctions.TextSubmit);
        await ClickControl(FindButton("adt-ai-wake"));
        await Client.WaitPost(() =>
        {
            state.UiRevision++;
            state.RequestedPage = AiProjectId.LawHistory;
            _window.ShowState(state);
        });
        await AssertPageLayout(AiProjectId.LawHistory);
        await Client.WaitAssertion(() =>
        {
            var laws = Descendants(_window).OfType<ScrollContainer>().Single(s => s.VisibleInTree);
            Assert.That(laws.HScrollEnabled, Is.False);
            Assert.That(Descendants(laws).OfType<HScrollBar>().Single().Visible, Is.False);
            Assert.That(_messages.Select(m => m.Command), Is.EqualTo(new[]
            {
                StationAiExtensionCommand.Spend, StationAiExtensionCommand.Dispatch,
                StationAiExtensionCommand.Speak, StationAiExtensionCommand.Speak, StationAiExtensionCommand.Wake,
            }));
            Assert.That(_messages[0].Project, Is.EqualTo(AiProjectId.MedicalHud));
            Assert.That(_messages[1].Target, Is.EqualTo(otherBot));
            Assert.That(_messages[2].Text, Is.EqualTo("Camera message"));
            Assert.That(_messages[3].Text, Is.EqualTo("Entered with keyboard"));
            _window.ShowState(new StationAiExtensionState { UiRevision = state.UiRevision, SelectingBot = true, CanBank = true });
            Assert.That(Page(AiProjectId.ComputeBank).VisibleInTree, Is.True);
            Assert.That(TabContainer.GetTabVisible(Page(AiProjectId.LawHistory)), Is.False);
            Assert.That(FindButton("adt-ai-bot-send").Disabled, Is.True);
            Assert.That(FindButton("adt-ai-bank-spend").Disabled, Is.True);
            _window.ShowState(new StationAiExtensionState());
            Assert.That(Pages.Visible, Is.False);
            Assert.That(Descendants(_window).OfType<Label>().Any(l => l.VisibleInTree && l.Text == Loc.GetString("adt-ai-systems-empty")), Is.True);
            _window.Close();
        });
    }
}
