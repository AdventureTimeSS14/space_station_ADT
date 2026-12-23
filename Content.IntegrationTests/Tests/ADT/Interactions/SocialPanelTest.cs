using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.Client.ADT.Actions;
using Content.Client.ADT.Interactions.UI;
using Content.Client.ADT.UserData;
using Content.Client.Emoting;
using Content.Client.UserInterface.Systems.Actions.Controls;
using Content.Client.UserInterface.Systems.Actions.Widgets;
using Content.Client.UserInterface.Systems.Chat;
using Content.Client.UserInterface.Systems.MenuBar.Widgets;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.IntegrationTests.Tests.Helpers;
using Content.IntegrationTests.Tests.Interaction;
using Content.Server.ADT.Body;
using Content.Server.ADT.Interactions;
using Content.Server.Administration.Logs;
using Content.Server.Chat.Systems;
using Content.Server.Doors.Systems;
using Content.Shared.Actions;
using Content.Shared.ADT.Actions.Events;
using Content.Shared.ADT.CCVar;
using Content.Shared.ADT.Components.PickupHumans;
using Content.Shared.ADT.Emoting;
using Content.Shared.ADT.Interactions;
using Content.Shared.ADT.Systems.PickupHumans;
using Content.Shared.Body;
using Content.Shared.Chat;
using Content.Shared.Chat.Prototypes;
using Content.Shared.Cluwne;
using Content.Shared.Database;
using Content.Shared.Doors.Components;
using Content.Shared.Emoting;
using Content.Shared.Hands.Components;
using Content.Shared.Humanoid;
using Content.Shared.Input;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Mind;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Speech;
using Content.Shared.Speech.EntitySystems;
using Content.Shared.Storage.EntitySystems;
using Content.Shared.Stunnable;
using Robust.Client.GameObjects;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Components;
using Robust.Shared.ContentPack;
using Robust.Shared.GameObjects;
using Robust.Shared.Input;
using Robust.Shared.Maths;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using ClientInteractions = Content.Client.ADT.Interactions.SocialInteractionSystem;
using ServerSocialPanelEui = Content.Server.ADT.Interactions.SocialPanelEui;

namespace Content.IntegrationTests.Tests.ADT.Interactions;

public abstract class SocialPanelTestBase : InteractionTest
{
    private const float FullListPanelHeight = 6000;

    [SidedDependency(Side.Client)] protected readonly ClientInteractions Social = null!;
    [SidedDependency(Side.Server)] private readonly SharedVisualBodySystem _body = null!;

    protected override string PlayerPrototype => "MobHuman";
    protected SocialPanelWindow Panel { get; private set; } = default!;
    protected SocialActionList Rows { get; private set; } = default!;
    protected int ActionDelayTicks => (int) Math.Ceiling(Social.Rules.ActionCooldown.TotalSeconds / TickPeriod);
    protected int RefreshTicks => (int) Math.Ceiling(Social.Rules.CheckInterval.TotalSeconds / TickPeriod) + 5;
    protected string LastEmote => EmoteMessages(Player).Last();

    protected IEnumerable<string> EmoteMessages(NetEntity? sender = null) =>
        UiMan.GetUIController<ChatUIController>().History
            .Where(e => e.Msg.Channel == ChatChannel.Emotes && (sender == null || e.Msg.SenderEntity == sender))
            .Select(e => e.Msg.Message);

    protected async Task OpenPanel(bool viaEmotesMenu = false, NetEntity? target = null, int ticks = 5)
    {
        var key = viaEmotesMenu ? ContentKeyFunctions.OpenEmotesMenu : ContentKeyFunctions.OpenSocialPanel;
        await PressKey(key, coordinates: target is { } uid ? NetPosition(uid) : null, cursorEntity: target);
        await RunTicks(ticks);
        Panel = GetWindow<SocialPanelWindow>();
        Rows = Panel.FindControl<SocialActionList>("Rows");
        await Client.WaitPost(() => Panel.SetHeight = FullListPanelHeight);
        await RunTicks(2);
    }

    protected Button? FindAction(string key) =>
        TryGetControlFromChildren<Button>(b => b.Name == key, Rows, out var button) ? button : null;

    protected Button GetAction(string key) =>
        FindAction(key) ?? throw new AssertionException($"Missing social action '{key}'");

    protected ContainerButton RowButton(string key, string name) =>
        GetControlFromChildren<ContainerButton>(b => b.Name == name, GetAction(key).Parent!, recursive: false);

    protected async Task ClickAction(string key, int ticks = 5)
    {
        await ClickControl(GetAction(key));
        await RunTicks(ticks);
    }

    protected static CustomInteraction CustomAction(string name, string message) =>
        new() { Id = Guid.NewGuid().ToString("N"), Name = name, Message = message };

    protected void ApplyPreferences(SocialPreferencesEvent settings)
    {
        var uid = ToServer(settings.User);
        var comp = SEntMan.GetComponent<SocialPanelComponent>(uid);
        SEntMan.System<SocialInteractionSystem>().ApplyPreferences((uid, comp), settings);
    }

    protected string OwnActionKey(string name) => SocialPanelState.OwnPrefix + Social.Actions.Single(a => a.Name == name).Id;

    protected Task AddTouchAction() => Client.WaitPost(() =>
    {
        Social.Actions.Add(CustomAction("Touch", "USER touches TARGET."));
        Assert.That(Social.Save(true), Is.True);
    });

    protected void SetParts(EntityUid uid, bool tail, bool wings) => _body.ApplyMarkings(uid, new()
    {
        ["Torso"] = new()
        {
            [HumanoidVisualLayers.Tail] = tail ? [new("LizardTailSmooth", 2)] : [],
            [HumanoidVisualLayers.Wings] = wings ? [new("MothWingsFan", 1)] : [],
        },
    });
}

[TestOf(typeof(SocialInteractionSystem))]
public sealed class SocialPanelTest : SocialPanelTestBase
{
    private const string CarryAction = "CarryPrincess";

    private sealed partial class PanelEmoteListener : TestListenerSystem<EmoteAttemptEvent>
    {
    }

    private sealed partial class PanelRangeListener : TestListenerSystem<InRangeOverrideEvent>
    {
    }

    [SidedDependency(Side.Server)] private readonly SharedActionsSystem _actions = null!;
    [SidedDependency(Side.Server)] private readonly SharedEntityStorageSystem _storage = null!;
    [SidedDependency(Side.Server)] private readonly PickupHumansSystem _pickup = null!;

    private int EmoteCount => EmoteMessages(Player).Count();
    private Button SaveButton => Panel.FindControl<Button>("SaveButton");
    private TextEdit Message => Panel.FindControl<TextEdit>("Message");

    private bool HasAction(string key) => FindAction(key) != null;
    private IEnumerable<string?> ActionKeys => Buttons(Rows).Select(button => button.Name);

    private static IEnumerable<Button> Buttons(Control root)
    {
        foreach (var child in root.Children)
        {
            if (child is Button button)
                yield return button;
            foreach (var nested in Buttons(child))
                yield return nested;
        }
    }
    private bool HasActionsWithPrefix(string prefix) =>
        TryGetControlFromChildren<Button>(b => b.Name?.StartsWith(prefix, StringComparison.Ordinal) == true, Rows, out _);

    private Task ClickPanel(string name) => ClickControl(Panel.FindControl<BaseButton>(name));

    private async Task<NetEntity> OpenTargetPanel(string prototype = "MobHuman")
    {
        var target = await SpawnTarget(prototype);
        await OpenPanel();
        return target;
    }

    private async Task OpenNamedPanel()
    {
        var target = await SpawnTarget("MobHuman");
        await Server.WaitPost(() =>
        {
            var metadata = SEntMan.System<MetaDataSystem>();
            metadata.SetEntityName(SPlayer, "Alex");
            metadata.SetEntityName(ToServer(target), "Robin");
        });
        await RunTicks(5);
        await OpenPanel();
    }

    private async Task ReattachPlayer(bool viaMind = false)
    {
        await Server.WaitPost(() => Server.PlayerMan.SetAttachedEntity(ServerSession, null));
        await RunTicks(5);
        Assert.That(TryFindWindow<SocialPanelWindow>(out _), Is.False);
        if (viaMind)
            await Server.WaitPost(() => SEntMan.System<SharedMindSystem>().ControlMob(ServerSession!.UserId, SPlayer));
        else
            await Server.WaitPost(() => Server.PlayerMan.SetAttachedEntity(ServerSession, SPlayer));
        await RunTicks(8);
    }

    private async Task OpenCustomEditor()
    {
        await ClickPanel("CustomTab");
        await ClickPanel("Create");
    }

    private Task SetMessage(string text, string? name = null) => Client.WaitPost(() =>
    {
        if (name != null)
            Panel.FindControl<LineEdit>("ActionName").SetText(name, true);
        var editor = Message;
        editor.CursorPosition = new TextEdit.CursorPos(editor.TextLength, default);
        editor.SelectionStart = default;
        editor.InsertAtCursor(text);
    });

    [Test]
    public async Task EmotesKeyTargetsSelfAndSharesTheHudButton()
    {
        await SpawnTarget("MobHuman");
        await OpenPanel(viaEmotesMenu: true);
        var salute = GetAction("emote:Salute");
        Assert.That(HasAction("Salute"), Is.False);

        var initial = EmoteCount;
        await Client.WaitPost(() => CEntMan.System<ADTActionOrderSystem>().SetRemoved(EmotesMenuSystem.EmoteBindActionProtoId, true));
        await ClickControl(salute, EngineKeyFunctions.UIRightClick);
        await RunTicks(5);
        NetEntity binding = default;
        await Server.WaitPost(() =>
        {
            var bound = _actions.GetActions(SPlayer).Single(a => _actions.GetEvent(a) is PlayEmoteActionEvent { Key: "emote:Salute" });
            binding = SEntMan.GetNetEntity(bound.Owner);
        });
        var bar = GetWidget<ActionsBar>();
        var button = GetControlFromChildren<ActionButton>(b => b.Action?.Owner == ToClient(binding), bar);
        Assert.That(button.VisibleInTree, Is.True);
        Assert.That(EmoteCount, Is.EqualTo(initial));
        await ClickControl(salute);
        await RunTicks(5);
        Assert.That(EmoteCount, Is.EqualTo(initial + 1));

        await ClickWidgetControl<GameTopMenuBar>("EmotesButton");
        await RunTicks(5);
        Assert.That(TryFindWindow<SocialPanelWindow>(out _), Is.False);
        await ClickWidgetControl<GameTopMenuBar>("EmotesButton");
        await RunTicks(5);
        Assert.That(GetWindow<SocialPanelWindow>().IsOpen, Is.True);
        await PressKey(ContentKeyFunctions.OpenEmotesMenu);
        await RunTicks(5);
        Assert.That(TryFindWindow<SocialPanelWindow>(out _), Is.False);

        await OpenPanel();
        Assert.That(HasAction("Salute"), Is.True);
        Assert.That(HasActionsWithPrefix(SocialPanelState.EmotePrefix), Is.False);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task IdlePanelDoesNotRebuildActions(bool self)
    {
        var target = ToServer(await SpawnTarget("MobHuman"));
        await Server.WaitPost(() =>
        {
            SEntMan.EnsureComponent<TestListenerComponent>(SPlayer);
            SEntMan.EnsureComponent<BreathingImmunityComponent>(SPlayer);
        });
        await OpenPanel(self, ticks: 40);
        int RangeChecks() => GetEvents<InRangeOverrideEvent>(SPlayer, ev => ev.Target == target).Count();
        var previous = RangeChecks();
        var checks = GetEvents<EmoteAttemptEvent>(SPlayer).Count();
        Assert.That(checks, Is.Positive);
        var ticks = (int) Math.Ceiling(Social.Rules.CheckInterval.TotalSeconds / TickPeriod);
        await RunTicks(5 * ticks);
        Assert.That(Panel.IsOpen, Is.True);
        Assert.That(GetEvents<EmoteAttemptEvent>(SPlayer).Count(), Is.EqualTo(checks));
        var ranges = RangeChecks() - previous;
        TestContext.Out.WriteLine($"Idle panel (self={self}): {ranges} range checks in {5 * ticks} ticks");
        if (self)
            Assert.That(ranges, Is.Zero);
        else
            Assert.That(ranges, Is.InRange(4, 5));
    }

    [Test]
    public async Task EmotesFollowSpeechPermissionsWhileOpen()
    {
        async Task ChangeGrants(Action<List<ProtoId<EmotePrototype>>> change)
        {
            await Server.WaitPost(() =>
            {
                var grants = SEntMan.GetComponent<SpeechComponent>(SPlayer).AllowedEmotes.ToList();
                change(grants);
                SEntMan.System<SpeechSystem>().SetAllowedEmotes(SPlayer, grants);
            });
            await RunTicks(40);
        }

        await OpenPanel(target: Player);
        Assert.That(HasAction("emote:Laugh"), Is.True);
        Assert.That(HasAction("emote:Flip"), Is.True);
        Assert.That(HasAction("emote:CatMeow"), Is.False);
        Assert.That(HasAction("emote:Squish"), Is.False);
        await ChangeGrants(grants => grants.AddRange(["Squish", "ADTCelecernEarFlick"]));
        Assert.That(HasAction("emote:ADTCelecernEarFlick"), Is.False);
        Assert.That(HasAction("emote:Squish"), Is.True);
        await ChangeGrants(grants => grants.Remove("Squish"));
        Assert.That(HasAction("emote:Squish"), Is.False);
    }

    [Test]
    public async Task ClosedLockerBlocksRangedActions()
    {
        var target = await OpenTargetPanel();
        var wave = GetAction("HandWave");
        var locker = await Spawn("LockerSteel");
        await Server.WaitPost(() => Assert.That(_storage.Insert(ToServer(target), ToServer(locker)), Is.True));
        var initial = EmoteCount;
        await ClickControl(wave);
        await RunTicks(40);
        Assert.That(EmoteCount, Is.EqualTo(initial));
        Assert.That(TryFindWindow<SocialPanelWindow>(out _), Is.False);
    }

    [Test]
    public async Task ManualCooldownIsSharedAcrossActions()
    {
        await OpenTargetPanel();
        var initial = EmoteCount;
        await ClickControl(GetAction("HandWave"));
        await ClickAction("HeadPat");
        Assert.That(EmoteCount, Is.EqualTo(initial + 1));
        await RunTicks(ActionDelayTicks);
        await ClickAction("HeadPat");
        Assert.That(EmoteCount, Is.EqualTo(initial + 2));
    }

    [TestCase("WallSolid")]
    [TestCase("AirlockGlass")]
    public async Task ObstructionStopsRangedActionsAndPreventsReopening(string obstacle)
    {
        var target = await SpawnTarget("MobHuman", FromServer(MapData.GridCoords.Offset(new Vector2(2.5f, 0.5f))));
        await OpenPanel(target: target);
        var wave = GetAction("HandWave");
        var delivered = EmoteCount;
        await Spawn(obstacle, FromServer(MapData.GridCoords.Offset(new Vector2(1.5f, 0.5f))));
        await ClickControl(wave);
        await RunTicks(75);
        Assert.That(EmoteCount, Is.EqualTo(delivered));
        Assert.That(TryFindWindow<SocialPanelWindow>(out _), Is.False);
        await PressKey(ContentKeyFunctions.OpenSocialPanel, coordinates: NetPosition(target));
        await RunTicks(5);
        Assert.That(TryFindWindow<SocialPanelWindow>(out _), Is.False);
    }

    [TestCase("Handshake")]
    [TestCase(CarryAction)]
    public async Task PendingInteractionRequiresReachablePartner(string action)
    {
        var target = await OpenTargetPanel();
        await ClickAction(action);
        var handshake = action == "Handshake";
        if (handshake)
            Assert.That(SEntMan.HasComponent<PendingGestureComponent>(SPlayer), Is.True);
        else
            Assert.That(ActiveDoAfters.Any(), Is.True);

        var locker = await Spawn("LockerSteel");
        await Server.WaitPost(() =>
        {
            var partner = ToServer(target);
            Assert.That(_storage.Insert(partner, ToServer(locker)), Is.True);
            if (!handshake)
                return;

            SEntMan.EventBus.RaiseLocalEvent(SPlayer, new InteractHandEvent(partner, SPlayer));
            Assert.That(SEntMan.HasComponent<PendingGestureComponent>(SPlayer), Is.True);
        });
        await RunTicks(40);
        Assert.That(ActiveDoAfters.Any(), Is.False);
        AssertComp<TakenHumansComponent>(false);
        Assert.That(TryFindWindow<SocialPanelWindow>(out _), Is.False);
    }

    [Test]
    public async Task ClosingAirlockClosesStationaryPanel()
    {
        var target = await SpawnTarget("MobHuman", FromServer(MapData.GridCoords.Offset(new Vector2(2.5f, 0.5f))));
        var door = await Spawn("AirlockGlass", FromServer(MapData.GridCoords.Offset(new Vector2(1.5f, 0.5f))));
        var doors = SEntMan.System<DoorSystem>();
        var state = Comp<DoorComponent>(door);
        await Server.WaitPost(() => doors.StartOpening(ToServer(door)));
        await RunTicks((int) Math.Ceiling((state.OpenTimeOne + state.OpenTimeTwo).TotalSeconds / TickPeriod) + 5);
        Assert.That(state.State, Is.EqualTo(DoorState.Open));
        await OpenPanel(target: target);
        Assert.That(HasAction("HandWave"), Is.True);

        await Server.WaitPost(() => doors.StartClosing(ToServer(door)));
        await RunTicks((int) Math.Ceiling(state.CloseTimeOne.TotalSeconds / TickPeriod) + RefreshTicks);
        Assert.That(TryFindWindow<SocialPanelWindow>(out _), Is.False);
    }

    [TestCase("Jump")]
    [TestCase("Flip")]
    [TestCase("Spin")]
    public async Task HiddenEmoteAnimatesOnlyForPerformer(string id)
    {
        await OpenPanel(viaEmotesMenu: true);
        var key = SocialPanelState.EmotePrefix + id;
        await ClickControl(RowButton(key, "Hidden"));

        var before = EmoteCount;
        var previous = SEntMan.GetComponent<AnimatedEmotesComponent>(SPlayer).EmoteTime;
        await ClickAction(key, ticks: 4);

        Assert.That(EmoteCount, Is.EqualTo(before + 1));
        Assert.That(CEntMan.System<AnimationPlayerSystem>().HasRunningAnimation(CPlayer, AnimatedEmotesSystem.EmoteAnimationKey), Is.True);
        Assert.That(SEntMan.GetComponent<AnimatedEmotesComponent>(SPlayer).EmoteTime, Is.EqualTo(previous));
    }

    [Test]
    public async Task QuickActionSharesCooldownAndCanBeUnbound()
    {
        await OpenPanel(viaEmotesMenu: true);
        var slots = GetControlFromField<ActionButtonContainer>("ActionsContainer", GetWidget<ActionsBar>());
        var salute = GetAction("emote:Salute");
        var before = EmoteCount;
        var count = slots.ChildCount;
        await ClickControl(salute, EngineKeyFunctions.UIRightClick);
        await RunTicks(6);
        Assert.That(slots.ChildCount, Is.EqualTo(count + 1));
        var quick = slots[count];
        await ClickControl(quick);
        await RunTicks(5);
        Assert.That(EmoteCount, Is.EqualTo(before + 1));
        await ClickAction("emote:Clap");
        Assert.That(EmoteCount, Is.EqualTo(before + 1));
        await RunTicks(ActionDelayTicks);
        await ClickControl(salute);
        await RunTicks(5);
        Assert.That(EmoteCount, Is.EqualTo(before + 2));
        await ClickControl(quick);
        await RunTicks(5);
        Assert.That(EmoteCount, Is.EqualTo(before + 2));
        await ClickControl(quick, EngineKeyFunctions.UIRightClick);
        await RunTicks(5);
        Assert.That(slots.ChildCount, Is.EqualTo(count));
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task ActionHeaderStaysAlignedWhenSearchHidesScrollbar(bool compact)
    {
        await OpenTargetPanel();
        await Client.WaitPost(() =>
        {
            Social.Settings.Compact = compact;
            Panel.RefreshSettings();
            Panel.SetHeight = Panel.MinHeight;
        });
        await RunTicks(3);
        var search = Panel.FindControl<LineEdit>("Search");
        var favorite = Panel.FindControl<ContainerButton>("Favorites");
        var searchIcon = Panel.FindControl<TextureRect>("SearchIcon");
        var add = Panel.FindControl<ContainerButton>("CompactButton");

        Assert.That(add.VisibleInTree, Is.EqualTo(compact));
        Assert.That(Rows.HasScrollBar, Is.True, "The full action list should show a scrollbar.");
        var key = Buttons(Rows).First().Name!;
        var text = GetAction(key).Text!;

        void AssertAligned()
        {
            Assert.That(searchIcon.GlobalRect.Center.X, Is.EqualTo(RowButton(key, "Edit").GlobalRect.Center.X));
            Assert.That(search.GlobalPosition.X, Is.EqualTo(GetAction(key).GlobalPosition.X));
            Assert.That(favorite.GlobalRect.Center.X, Is.EqualTo(RowButton(key, "Favorite").GlobalRect.Center.X));
            if (compact)
                Assert.That(add.GlobalRect.Center.X, Is.EqualTo(RowButton(key, "Hidden").GlobalRect.Center.X));
        }

        AssertAligned();
        await Client.WaitPost(() => search.SetText(text, true));
        await RunTicks(3);
        Assert.That(Rows.HasScrollBar, Is.False, "A single search result should hide the scrollbar.");
        AssertAligned();
    }

    [Test]
    public async Task ActionListBuildsOnlyVisibleRows()
    {
        await OpenTargetPanel();
        await Client.WaitPost(() =>
        {
            Panel.SetHeight = Panel.MinHeight;
            Rows.DirtyList();
        });
        await RunTicks(3);

        Assert.That(Rows.HasScrollBar, Is.True);
        var visible = Buttons(Rows).Count();
        Assert.That(visible, Is.GreaterThan(0));
        Assert.That(visible, Is.LessThan(Rows.Data.Count));
    }

    [Test]
    public async Task FilteredPetUsesSpeciesEffect()
    {
        var target = await OpenTargetPanel("MobTajaran");
        var search = Panel.FindControl<LineEdit>("Search");
        var pet = GetAction("HeadPat");
        await Client.WaitPost(() => search.SetText(pet.Text!, true));
        await RunTicks(2);
        Assert.That(FindAction("HeadPat"), Is.Not.Null);
        Assert.That(FindAction("HandWave"), Is.Null);
        await ClickControl(GetAction("HeadPat"));
        await RunTicks(5);
        await Server.WaitPost(() => Assert.That(SEntMan.GetEntities().Any(uid =>
            Meta(uid).EntityPrototype?.ID == "EffectHearts" && Xform(uid).ParentUid == ToServer(target)), Is.True));
    }

    [Test]
    public async Task PetReactionsFollowOwnBodyAndSurviveReattachment()
    {
        await SpawnTarget("MobMoth");
        await Client.WaitPost(() =>
        {
            Social.Actions.Add(CustomAction("Purr", "USER purrs."));
            Social.Actions.Add(CustomAction("Flutter", "USER flutters."));
            Assert.That(Social.Save(true), Is.True);
        });

        async Task OpenSettings()
        {
            await OpenPanel();
            await ClickPanel("SettingsTab");
        }

        OptionButton Option(string field) => Panel.FindControl<OptionButton>(field);

        async Task SelectReaction(string field, string name)
        {
            var option = Option(field);
            await ClickControl(option);
            await ClickControl(GetControlFromChildren<Button>(b => b.Text == name, option.OptionsScroll));
        }

        async Task CheckParts(bool tail, bool wings)
        {
            await Server.WaitPost(() => SetParts(SPlayer, tail, wings));
            await RunTicks(40);
            Assert.That(Option("PetReaction").VisibleInTree, Is.True);
            Assert.That(Option("PetTailReaction").VisibleInTree, Is.EqualTo(tail), "Tail reaction");
            Assert.That(Option("PetWingsReaction").VisibleInTree, Is.EqualTo(wings), "Wings reaction");
        }

        await OpenSettings();
        await CheckParts(tail: false, wings: false);
        Assert.That(HasAction("PetWings"), Is.True);
        Assert.That(HasAction("PetTail"), Is.False);
        await CheckParts(tail: true, wings: false);
        await SelectReaction("PetTailReaction", "Purr");
        await CheckParts(tail: true, wings: true);
        await SelectReaction("PetWingsReaction", "Flutter");
        await CheckParts(tail: false, wings: true);
        Assert.That(HasAction("WingTouch"), Is.True);
        Assert.That(HasAction("TailHug"), Is.False);

        await ReattachPlayer();
        await OpenSettings();
        await CheckParts(tail: true, wings: true);
        Assert.That(Option("PetReaction").SelectedId, Is.Zero);
        Assert.That(Option("PetTailReaction").SelectedId, Is.EqualTo(1));
        Assert.That(Option("PetWingsReaction").SelectedId, Is.EqualTo(2));
    }

    [Test]
    public async Task ExcludedNpcDescendantHasNoActions()
    {
        await OpenTargetPanel("MobCatCalico");
        Assert.That(TryGetControlFromChildren<Button>(_ => true, Rows, out _), Is.False);
    }

    [TestCase(2f, true)]
    [TestCase(2.5f, false)]
    public async Task ContactActionsFollowInteractionReach(float distance, bool inReach)
    {
        var coords = FromServer(ToServer(PlayerCoords).Offset(new Vector2(distance, 0)));
        var target = await SpawnTarget("MobHuman", coords);
        await AddTouchAction();
        await OpenPanel(target: target);
        foreach (var key in new[] { "Pat", "Handshake", CarryAction, OwnActionKey("Touch") })
            Assert.That(HasAction(key), Is.EqualTo(inReach), key);

        await PressKey(ContentKeyFunctions.TryPullObject, coordinates: coords);
        await RunTicks(5);
        Assert.That(Comp<PullerComponent>(Player).Pulling == ToServer(target), Is.EqualTo(inReach));
    }

    [Test]
    public async Task RangeAndMouthRequirementsRefreshWhileOpen()
    {
        var target = await OpenTargetPanel();
        Assert.That(HasAction("Handshake"), Is.True);
        Assert.That(HasAction("Cheer"), Is.True);
        Assert.That(HasAction("Pat"), Is.True);

        async Task MoveTarget(float distance)
        {
            await Server.WaitPost(() => Transform.SetCoordinates(ToServer(target), Position(SPlayer).Offset(new Vector2(distance, 0))));
            await RunTicks(40);
        }

        await MoveTarget(10f);
        Assert.That(ActionKeys, Is.EquivalentTo(new[] { "Cheer", "Salute", "HandWave", "Bird" }));

        var mask = await Spawn("ClothingMaskGas", PlayerCoords);
        await Server.WaitPost(() => Assert.That(SEntMan.System<InventorySystem>().TryEquip(SPlayer, ToServer(mask), "mask")));
        await RunTicks(40);
        Assert.That(HasAction("Cheer"), Is.False);
        var initial = EmoteCount;
        await ClickAction("HandWave");
        Assert.That(EmoteCount, Is.EqualTo(initial + 1));

        await MoveTarget(10.25f);
        Assert.That(TryFindWindow<SocialPanelWindow>(out _), Is.False);
    }

    private async Task CarryTarget(bool closePanel = false)
    {
        await ClickAction(CarryAction, ticks: 4);
        AssertComp<TakenHumansComponent>(false);
        if (closePanel)
            await Client.WaitPost(Panel.Close);
        await AwaitDoAfters();
        AssertComp<TakenHumansComponent>();
        Assert.That(HandSys.CountFreeHands(SPlayer), Is.Zero);
    }

    [Test]
    public async Task DeadTargetOnlyAllowsCarryAndClosingPanelDoesNotCancelIt()
    {
        var target = await SpawnTarget("MobHuman");
        await AddTouchAction();
        await Server.WaitPost(() => SEntMan.System<MobStateSystem>().ChangeMobState(ToServer(target), MobState.Dead));
        await RunTicks(5);
        await OpenPanel(target: target);
        Assert.That(ActionKeys, Is.EqualTo(new[] { CarryAction }));
        await CarryTarget(closePanel: true);
        Assert.That(Panel.IsOpen, Is.False);
        await Server.WaitPost(() => _pickup.DropCarriedBy(SPlayer));
    }

    [Test]
    public async Task CarryFollowsFreeAndActiveHands()
    {
        await OpenTargetPanel();
        Assert.That(HasAction(CarryAction), Is.True);
        await PlaceInHands("Pen");
        await RunTicks(RefreshTicks);
        Assert.That(HasAction(CarryAction), Is.False);
        await Drop();
        await RunTicks(RefreshTicks);
        Assert.That(HasAction(CarryAction), Is.True);

        await Server.WaitPost(() => HandSys.AddHand(SPlayer, "extra", HandLocation.Middle));
        await PlaceInHands("Pen");
        await RunTicks(RefreshTicks);
        Assert.That(HandSys.CountFreeHands(SPlayer), Is.EqualTo(2));
        Assert.That(HasAction(CarryAction), Is.False);
        await SwapHands();
        await RunTicks(RefreshTicks);
        Assert.That(HasAction(CarryAction), Is.True);
        await SwapHands(reverse: true);
        await RunTicks(RefreshTicks);
        Assert.That(HasAction(CarryAction), Is.False);
    }

    [Test]
    public async Task CarryReservesHandsUntilDropped()
    {
        await OpenTargetPanel();
        await CarryTarget();
        await Server.WaitPost(() => _pickup.DropCarriedBy(SPlayer));
        await RunTicks(4);
        AssertComp<TakenHumansComponent>(false);
        Assert.That(HandSys.CountFreeHands(SPlayer), Is.EqualTo(2));
    }

    [Test]
    public async Task EditedCarryStillRequiresTargetAndCompletesPickup()
    {
        await OpenNamedPanel();
        var carry = GetAction(CarryAction);
        await ClickControl(carry, EngineKeyFunctions.UIRightClick);
        await RunTicks(5);
        await Server.WaitPost(() =>
        {
            Assert.That(_actions.GetActions(SPlayer).Any(a => _actions.GetEvent(a) is PlayEmoteActionEvent), Is.False);
        });
        await ClickControl(RowButton(CarryAction, "Edit"));
        var name = Panel.FindControl<LineEdit>("ActionName");
        var save = SaveButton;
        Assert.That(name.Editable, Is.False);
        Assert.That(name.Text, Is.EqualTo(carry.Text));
        await SetMessage("USER lifts TARGET. / USER lifts RETARGET.");
        Assert.That(save.Disabled, Is.True);
        await SetMessage("TARGET floats.");
        Assert.That(save.Disabled, Is.True);
        await SetMessage("tArGeT is lifted by User.");
        Assert.That(save.Disabled, Is.False);
        const string expected = "Robin is lifted by Alex.";
        Assert.That(Panel.FindControl<RichTextLabel>("PreviewText").Text, Is.EqualTo(expected));
        await ClickControl(save);
        await RunTicks(5);
        await CarryTarget();
        await RunTicks(5);
        Assert.That(EmoteMessages().Count(text => text == expected), Is.EqualTo(1));
        await Server.WaitPost(() => _pickup.DropCarriedBy(SPlayer));
    }

    [Test]
    public async Task EditedEmoteSurvivesReattachmentAndResetRestoresDefault()
    {
        const string key = "emote:Salute";
        ContainerButton Edit() => RowButton(key, "Edit");
        Color PencilColor() => GetControlFromChildren<TextureRect>(Edit()).Modulate;
        async Task TypeSalute()
        {
            await Server.WaitPost(() => SEntMan.System<SharedChatSystem>().TrySendInGameICMessage(SPlayer, "salute",
                InGameICChatType.Emote, ChatTransmitRange.Normal, player: ServerSession));
            await RunTicks(5);
        }

        await OpenPanel(viaEmotesMenu: true);
        var originalColor = PencilColor();
        Assert.That(originalColor, Is.Not.EqualTo(Color.Gold));
        await ClickControl(Edit());
        await SetMessage("USER salutes with a flourish.");
        await ClickControl(SaveButton);
        Assert.That(PencilColor(), Is.EqualTo(Color.Gold));
        await RunTicks(5);

        await ReattachPlayer(viaMind: true);
        await OpenPanel(viaEmotesMenu: true);
        var before = EmoteCount;
        await TypeSalute();
        Assert.That(EmoteCount, Is.EqualTo(before + 1));
        Assert.That(LastEmote, Does.EndWith(" salutes with a flourish."));
        await ClickAction(key);
        Assert.That(EmoteCount, Is.EqualTo(before + 1));
        Assert.That(PencilColor(), Is.EqualTo(Color.Gold));
        await ClickControl(Edit());
        await ClickPanel("ResetAction");
        Assert.That(PencilColor(), Is.EqualTo(originalColor));
        await RunTicks(ActionDelayTicks);
        await ClickAction(key);
        Assert.That(EmoteCount, Is.EqualTo(before + 2));
        Assert.That(LastEmote, Does.Not.Contain("flourish"));
        await TypeSalute();
        Assert.That(EmoteCount, Is.EqualTo(before + 2));
    }

    [Test]
    public async Task AutomaticDeathgaspUsesSavedTextAndSoundDuringCooldown()
    {
        await OpenPanel(viaEmotesMenu: true);
        await ClickControl(RowButton("emote:DefaultDeathgasp", "Edit"));
        await SetMessage("USER calls TARGET.");
        Assert.That(SaveButton.Disabled, Is.True);
        await SetMessage("USER gives a final sigh. <3");
        await ClickPanel("OpenSounds");
        var sounds = Panel.FindControl<BoxContainer>("Sounds");
        var sound = GetControlFromChildren<Button>(b => b.Name != null && Social.Sounds.GetSound(b.Name) is SoundPathSpecifier, sounds);
        var key = sound.Name!;
        await ClickControl(sound);
        await ClickPanel("SoundsDone");
        await ClickControl(SaveButton);
        await RunTicks(6);
        await ClickAction("emote:Salute");
        var before = EmoteCount;
        await Server.WaitPost(() =>
        {
            var catalogue = SEntMan.System<SocialSoundSystem>();
            var path = ((SoundPathSpecifier) catalogue.GetSound(key)!).Path.ToString();
            var mobs = SEntMan.System<MobStateSystem>();
            mobs.ChangeMobState(SPlayer, MobState.Critical);
            var audioBefore = SEntMan.EntityQuery<AudioComponent>().ToHashSet();
            mobs.ChangeMobState(SPlayer, MobState.Dead);
            var played = SEntMan.EntityQuery<AudioComponent>().Except(audioBefore).Select(component => component.FileName);
            Assert.That(played, Is.EquivalentTo(new[] { path }));
        });
        await RunTicks(5);
        Assert.That(EmoteCount, Is.EqualTo(before + 1));
        Assert.That(LastEmote, Does.EndWith(" gives a final sigh. <3").And.Not.Contain("USER"));
    }

    private string OverrideSound(string key)
    {
        var sound = SEntMan.System<SocialSoundSystem>().Entries.Values.First(entry => entry.Sound is SoundPathSpecifier);
        ApplyPreferences(new SocialPreferencesEvent(Player, true, [])
        {
            Overrides = new() { [key] = new() { Sounds = [sound.Id] } },
        });
        return ((SoundPathSpecifier) sound.Sound).Path.ToString();
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task HandlessClapKeepsTextButSuppressesSound(bool hidden)
    {
        const string key = "emote:Clap";
        var before = EmoteCount;
        await Server.WaitPost(() =>
        {
            var path = OverrideSound(key);
            foreach (var hand in HandSys.EnumerateHands(SPlayer).ToArray())
                HandSys.RemoveHand(SPlayer, hand);
            var panel = SEntMan.System<SocialInteractionSystem>().OpenPanel(ServerSession!, SPlayer);
            var audio = SEntMan.EntityQuery<AudioComponent>().ToHashSet();
            panel!.HandleMessage(new SocialPanelCommand(key, hidden));
            Assert.That(SEntMan.EntityQuery<AudioComponent>().Except(audio).Select(a => a.FileName), Does.Not.Contain(path));
        });
        await RunTicks(6);
        Assert.That(EmoteCount, Is.EqualTo(before + 1));
    }

    [Test]
    public async Task CustomScreamStillTriggersCluwneKnockdown()
    {
        await Server.WaitPost(() =>
        {
            var cluwne = SEntMan.EnsureComponent<CluwneComponent>(SPlayer);
            cluwne.GiggleRandomChance = 0;
            cluwne.KnockChance = 1;
            var path = OverrideSound("emote:Scream");
            var audio = SEntMan.EntityQuery<AudioComponent>().ToHashSet();
            Assert.That(SEntMan.System<ChatSystem>().TryEmoteWithoutChat(SPlayer, "Scream"), Is.True);
            Assert.That(SEntMan.EntityQuery<AudioComponent>().Except(audio).Select(a => a.FileName), Does.Contain(path));
            Assert.That(SEntMan.HasComponent<StunnedComponent>(SPlayer), Is.True);
        });
    }

    [Test]
    public async Task EditorClosesWhenTargetDisappears()
    {
        var target = await OpenTargetPanel();
        var original = Panel;
        await OpenPanel();
        Assert.That(Panel, Is.SameAs(original));
        await ClickControl(RowButton("Pat", "Edit"));
        var editor = Panel.FindControl<BoxContainer>("EditorPage");
        Assert.That(editor.VisibleInTree, Is.True);
        await Delete(target);
        await RunTicks(40);
        Assert.That(editor.VisibleInTree, Is.False);
        Assert.That(TryFindWindow<SocialPanelWindow>(out _), Is.False);
    }

    [Test]
    public async Task HandshakeNeedsTheIntendedPartner()
    {
        var target = await SpawnTarget("MobHuman");
        var bystander = await Spawn("MobHuman", PlayerCoords);
        await OpenPanel();
        var before = EmoteCount;
        var rows = Rows.Children.ToArray();
        Assert.That(RowButton("Handshake", "Edit").Disabled, Is.False);
        await ClickAction("Handshake", ticks: 6);
        Assert.That(EmoteCount, Is.EqualTo(before));
        Assert.That(Rows.Children, Is.EqualTo(rows));
        Assert.That(GetAction("Handshake").Disabled, Is.True);
        Assert.That(GetAction("HighFive").Disabled, Is.True);
        Assert.That(GetAction("HandWave").Disabled, Is.False);
        await Server.WaitPost(() =>
        {
            Assert.That(SEntMan.HasComponent<PendingGestureComponent>(SPlayer), Is.True);
            InteractSys.UserInteraction(ToServer(bystander), Position(SPlayer), SPlayer);
            Assert.That(SEntMan.HasComponent<PendingGestureComponent>(SPlayer), Is.True);
            InteractSys.UserInteraction(ToServer(target), Position(SPlayer), SPlayer);
            Assert.That(SEntMan.HasComponent<PendingGestureComponent>(SPlayer), Is.False);
        });
        await RunTicks(5);
        Assert.That(EmoteCount, Is.EqualTo(before + 1));
        Assert.That(Rows.Children, Is.EqualTo(rows));
        Assert.That(GetAction("Handshake").Disabled, Is.False);
    }

    [Test]
    public async Task ExpiredGestureEnablesTheSameButton()
    {
        await OpenTargetPanel();
        var button = GetAction("FistBump");
        var delay = Comp<HandEmotesComponent>(Player).LeftHangingDelay;
        await ClickAction("FistBump");
        Assert.That(button.Disabled, Is.True);
        await RunTicks((int) Math.Ceiling(delay.TotalSeconds / TickPeriod) + 5);
        Assert.That(GetAction("FistBump"), Is.SameAs(button));
        Assert.That(button.Disabled, Is.False);
    }

    [Test]
    public async Task EmoteSoundsSurviveFilteringAndSaving()
    {
        await OpenTargetPanel();
        await OpenCustomEditor();
        await SetMessage("USER sings.", name: "Voice test");
        await ClickPanel("ScopeOthers");
        await ClickPanel("OpenSounds");
        var sounds = Panel.FindControl<BoxContainer>("Sounds");
        var categories = Panel.FindControl<OptionButton>("SoundCategory");
        Assert.That(categories.ItemCount, Is.GreaterThan(5));
        var first = GetControlFromChildren<Button>(b => b.Name != null, sounds);
        var key = first.Name;
        await ClickControl(first);
        await ClickPanel("SoundNext");
        await ClickPanel("SoundFilter");
        Assert.That(sounds.ChildCount, Is.EqualTo(1));
        Assert.That(GetControlFromChildren<Button>(b => b.Name == key, sounds).Pressed, Is.True);
        await ClickPanel("SoundsDone");
        await ClickControl(SaveButton);
        await RunTicks(8);
        await ClickPanel("SettingsTab");
        Assert.That(Panel.FindControl<OptionButton>("HugReaction").ItemCount, Is.EqualTo(2));
        await ClickPanel("ActionsTab");
        await ClickAction(OwnActionKey("Voice test"));
        Assert.That(LastEmote, Does.Contain("sings."));
        var catalogue = SEntMan.System<SocialSoundSystem>();
        TestContext.Out.WriteLine($"Sound catalogue: {catalogue.Entries.Count} entries");
        Assert.That(catalogue.GetSound(key!), Is.Not.Null);
        Assert.That(catalogue.GetSound("/Audio/Effects/thudswoosh.ogg"), Is.Null);
    }

    [Test]
    public async Task TargetLocksScopeAndUsesBothNamesInPreviewAndChat()
    {
        await OpenNamedPanel();
        await OpenCustomEditor();
        var self = Panel.FindControl<CheckBox>("ScopeSelf");
        var others = Panel.FindControl<CheckBox>("ScopeOthers");
        Assert.That(others.Pressed, Is.False);
        Assert.That(self.Pressed, Is.True);
        await SetMessage("User waves. / user touches tArGeT.", name: "Touch");
        Assert.That(others.Pressed && others.Disabled, Is.True);
        Assert.That(!self.Pressed && self.Disabled, Is.True);
        await SetMessage("User waves.");
        Assert.That(self.Pressed && !others.Pressed, Is.True);
        Assert.That(self.Disabled || others.Disabled, Is.False);
        await SetMessage("User касается Target. <3");
        const string expected = "Alex касается Robin. <3";
        Assert.That(Panel.FindControl<RichTextLabel>("PreviewText").Text, Is.EqualTo(expected));
        await ClickControl(SaveButton);
        await ClickPanel("Create");
        Assert.That(Message.TextLength, Is.Zero);
        Assert.That(others.Pressed || others.Disabled, Is.False);
        Assert.That(self.Pressed && !self.Disabled, Is.True);
        await ClickPanel("Cancel");
        await ClickPanel("ActionsTab");
        await RunTicks(8);
        await ClickAction(OwnActionKey("Touch"));
        Assert.That(LastEmote, Is.EqualTo(expected));
        await Client.WaitPost(Panel.Close);
        await RunTicks(5);
        await OpenPanel(viaEmotesMenu: true);
        Assert.That(HasActionsWithPrefix(SocialPanelState.OwnPrefix), Is.False);
    }

    [Test]
    public async Task ChangingLimitPreservesSavedTemplates()
    {
        async Task SetLimit(int value)
        {
            await Server.WaitPost(() => Server.CfgMan.SetCVar(ADTCCVars.CustomInteractionLimit, value));
            await RunTicks(15);
        }

        await OpenTargetPanel();
        var limit = Social.Limit;
        await Client.WaitPost(() =>
        {
            for (var i = 0; i < limit; i++)
                Social.Actions.Add(CustomAction($"Test {i}", "User waves."));
            Assert.That(Social.Save(true), Is.True);
        });
        await RunTicks(10);
        var lastKey = SocialPanelState.OwnPrefix + Social.Actions[^1].Id;
        Assert.That(HasAction(lastKey), Is.True);
        Assert.That(Panel.FindControl<Button>("Create").Disabled, Is.True);
        await SetLimit(1);
        Assert.That(HasAction(lastKey), Is.False);
        await ReattachPlayer();
        Assert.That(Social.Actions.Count, Is.EqualTo(limit));
        await OpenPanel();
        Assert.That(HasAction(lastKey), Is.False);
        await SetLimit(limit);
        Assert.That(HasAction(lastKey), Is.True);
    }

    [Test]
    public async Task CustomScopeAndConsent()
    {
        await OpenPanel(target: Player);
        Assert.That(HasAction("emote:Laugh"), Is.True);
        Assert.That(HasActionsWithPrefix(SocialPanelState.OwnPrefix), Is.False);

        await OpenCustomEditor();
        await SetMessage("USER waves. / USER smiles.", name: "Test wave");
        Assert.That(SaveButton.Disabled, Is.False);
        await ClickControl(SaveButton);
        Assert.That(Panel.FindControl<BoxContainer>("CustomPage").Visible, Is.True);
        await ClickPanel("ActionsTab");
        await RunTicks(8);
        var key = OwnActionKey("Test wave");
        Assert.That(GetAction(key).Text, Does.Contain("Test wave"));
        await ClickControl(RowButton(key, "Edit"));
        Assert.That(Panel.FindControl<LineEdit>("ActionName").Editable, Is.True);
        await SetMessage("USER waves twice.");
        await ClickControl(SaveButton);
        await RunTicks(8);
        Assert.That(Panel.FindControl<BoxContainer>("ActionsPage").Visible, Is.True);
        await ClickControl(RowButton(key, "Favorite"));
        await ClickControl(RowButton(key, "Hidden"));

        await ReattachPlayer();
        await OpenPanel(target: Player);
        await ClickPanel("Favorites");
        Assert.That(GetAction(key).VisibleInTree, Is.True);
        Assert.That(RowButton(key, "Hidden").Pressed, Is.True);
        await ClickAction(key);
        Assert.That(LastEmote, Does.EndWith(" waves twice.").And.Not.Contain("USER"));
        await ClickPanel("SettingsTab");
        await ClickPanel("AllowCustom");
        await RunTicks(8);
        Assert.That(HasAction(key), Is.False);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task FailedSavePreservesActionAndPreferences(bool delete)
    {
        var action = CustomAction("Wave", "USER waves.");
        action.Scope = SocialScope.Both;
        var key = SocialPanelState.OwnPrefix + action.Id;
        var files = Client.ResolveDependency<IResourceManager>().UserData;
        var path = ADTUserData.Root / $"interactions_{ServerSession!.UserId}.yml";
        var temp = path.WithExtension("yml.tmp");
        await Client.WaitPost(() =>
        {
            Social.Actions.Add(action);
            Social.Settings.Favorites.Add(key);
            Social.Settings.Hidden.Add(key);
            Social.Settings.HugReactions[Social.Slot] = action.Id;
            Social.Settings.PetReactions[Social.Slot] = action.Id;
            Assert.That(Social.Save(true), Is.True);
        });
        await OpenPanel(target: Player);
        await ClickPanel("CustomTab");
        var name = delete ? "Delete" : "Edit";
        var button = GetControlFromChildren<ContainerButton>(b => b.Name == name, Panel.FindControl<BoxContainer>("CustomRows"));
        if (!delete)
        {
            await ClickControl(button);
            await ClickPanel("ScopeOthers");
            Assert.That(Panel.FindControl<CheckBox>("ScopeOthers").Pressed, Is.False);
        }

        var saved = files.ReadAllBytes(path);
        files.CreateDir(temp);
        static bool SaveError(string _, Serilog.Events.LogEvent log) =>
            log.RenderMessage().StartsWith("Failed to save social preferences:", StringComparison.Ordinal);
        Pair.ClientLogHandler.JudgeLog += SaveError;
        try
        {
            await ClickControl(delete ? button : SaveButton);
            Assert.That(Panel.FindControl<RichTextLabel>("SaveError").Visible, Is.True);
        }
        finally
        {
            Pair.ClientLogHandler.JudgeLog -= SaveError;
            files.Delete(temp);
        }

        Assert.That(files.ReadAllBytes(path), Is.EqualTo(saved));
        Assert.That(Social.Actions, Does.Contain(action));
        Assert.That(Social.Settings.Favorites, Does.Contain(key));
        Assert.That(Social.Settings.Hidden, Does.Contain(key));
        Assert.That(Social.Settings.HugReactions[Social.Slot], Is.EqualTo(action.Id));
        Assert.That(Social.Settings.PetReactions[Social.Slot], Is.EqualTo(action.Id));
    }

    [Test]
    public async Task LegacyTailWingsResetToMothDefault()
    {
        await Server.WaitPost(() =>
        {
            var appearance = HumanoidCharacterAppearance.DefaultWithSpecies("Moth", Sex.Female);
            appearance.Markings["Torso"] = new() { [HumanoidVisualLayers.Tail] = [new("MothWingsFan", 1)] };
            var torso = HumanoidCharacterAppearance.EnsureValid(appearance, "Moth", Sex.Female).Markings["Torso"];
            Assert.That(torso.ContainsKey(HumanoidVisualLayers.Tail), Is.False);
            Assert.That(torso[HumanoidVisualLayers.Wings].Single().MarkingId.Id, Is.EqualTo("MothWingsDefault"));
        });
    }
}

[TestOf(typeof(SocialInteractionSystem))]
public sealed class SocialPanelLogTest : SocialPanelTestBase
{
    [SidedDependency(Side.Server)] private readonly IAdminLogManager _logs = null!;

    public override PoolSettings PoolSettings => new() { AdminLogsEnabled = true, DummyTicker = false, Connected = true, Dirty = true };

    private Task AssertSocialLog(string key, bool hidden, string text) => PoolManager.WaitUntil(Server, async () =>
    {
        var logs = await _logs.CurrentRoundLogs(new LogFilter { Search = "used social interaction " + key });
        if (logs.Count == 0)
            return false;

        Assert.That(logs, Has.Count.EqualTo(1));
        Assert.That(logs[0].Type, Is.EqualTo(LogType.Chat));
        Assert.That(logs[0].Message, Does.Contain($"hidden: {hidden}").And.Contain(text));
        return true;
    });

    private Task AssertEmoteLog(string text) => PoolManager.WaitUntil(Server, async () =>
    {
        var logs = await _logs.CurrentRoundLogs(new LogFilter { Search = text });
        if (logs.Count == 0)
            return false;

        Assert.That(logs, Has.Count.EqualTo(1));
        Assert.That(logs[0].Type, Is.EqualTo(LogType.Chat));
        Assert.That(logs[0].Message, Does.Contain("Emote from ").And.Contain(text));
        return true;
    });

    [Test]
    public async Task NonHiddenTargetAndCustomInteractionsAreLogged()
    {
        var target = await SpawnTarget("MobHuman");
        await AddTouchAction();
        await OpenPanel(target: target);

        await ClickAction("HeadPat", ticks: 8);
        await AssertSocialLog("HeadPat", hidden: false, LastEmote);

        await RunTicks(ActionDelayTicks);
        var key = OwnActionKey("Touch");
        await ClickAction(key, ticks: 8);
        await AssertSocialLog(key, hidden: false, LastEmote);
    }

    [Test]
    public async Task NonHiddenEmoteOverrideIsLogged()
    {
        await Client.WaitPost(() => Assert.That(Social.SaveOverride("emote:Clap",
            new SocialActionOverride { Message = "USER claps twice." }), Is.True));
        await OpenPanel(viaEmotesMenu: true);
        await ClickAction("emote:Clap", ticks: 8);
        var text = LastEmote;
        Assert.That(text, Does.Contain("claps twice."));
        await AssertEmoteLog(text);
    }

    private async Task<ICommonSession> AttachPartner(NetEntity target)
    {
        var partner = await Server.AddDummySession();
        await PoolManager.WaitUntil(Server, () => partner.AttachedEntity != null);
        await Server.WaitPost(() =>
        {
            SEntMan.System<SharedMindSystem>().WipeMind(partner);
            Server.PlayerMan.SetAttachedEntity(partner, ToServer(target));
        });
        return partner;
    }

    private async Task<ServerSocialPanelEui> GetServerPanel(NetEntity target)
    {
        return await OpenServerPanel(ServerSession!, ToServer(target));
    }

    private async Task<ServerSocialPanelEui> OpenServerPanel(ICommonSession session, EntityUid target)
    {
        ServerSocialPanelEui panel = default!;
        await Server.WaitPost(() => panel = SEntMan.System<SocialInteractionSystem>().OpenPanel(session, target));
        return panel;
    }

    [Test]
    public async Task IncomingHighFiveCanBeAnsweredInPlace()
    {
        var target = await SpawnTarget("MobHuman");
        var partner = await AttachPartner(target);
        await OpenPanel();
        var rows = Rows.Children.ToArray();
        var reply = GetAction("HighFive");
        var name = reply.Text;
        await Server.WaitPost(() =>
        {
            var panel = SEntMan.System<SocialInteractionSystem>().OpenPanel(partner, SPlayer);
            Assert.That(panel, Is.Not.Null);
            panel!.HandleMessage(new SocialPanelCommand("HighFive", false));
        });
        await RunTicks(6);
        Assert.That(Rows.Children, Is.EqualTo(rows));
        Assert.That(reply.Disabled, Is.False);
        Assert.That(reply.Text, Is.Not.EqualTo(name));
        Assert.That(GetAction("FistBump").Disabled, Is.True);

        await ClickAction("HighFive", ticks: 6);
        Assert.That(EmoteMessages(target).Count(), Is.EqualTo(1));
        Assert.That(Rows.Children, Is.EqualTo(rows));
        Assert.That(reply.Text, Is.EqualTo(name));
        Assert.That(GetAction("FistBump").Disabled, Is.False);
    }

    [Test]
    public async Task GestureReplyIsBoundToTheShownOffer()
    {
        var target = await SpawnTarget("MobHuman");
        var partner = await AttachPartner(target);
        await OpenPanel();
        var ourPanel = await GetServerPanel(target);
        var targetUid = ToServer(target);
        var targetPanel = await OpenServerPanel(partner, SPlayer);
        await Server.WaitPost(() => targetPanel.HandleMessage(new SocialPanelCommand("HighFive", false)));
        await RunTicks(6);

        var staleId = 0u;
        await Server.WaitPost(() =>
        {
            var offer = SEntMan.GetComponent<PendingGestureComponent>(targetUid);
            staleId = offer.OfferId;
            Assert.That(staleId, Is.Not.Zero);

            ourPanel.HandleMessage(new SocialPanelCommand("HighFive", false));
            Assert.That(SEntMan.HasComponent<PendingGestureComponent>(targetUid), Is.True);
            Assert.That(SEntMan.HasComponent<PendingGestureComponent>(SPlayer), Is.False);
        });
        await RunTicks(6);
        Assert.That(EmoteMessages(target).Count(), Is.EqualTo(0));
        await RunTicks(ActionDelayTicks);

        await Server.WaitPost(() =>
        {
            SEntMan.RemoveComponent<PendingGestureComponent>(targetUid);
            targetPanel.HandleMessage(new SocialPanelCommand("HighFive", false));
            var current = SEntMan.GetComponent<PendingGestureComponent>(targetUid);
            Assert.That(current.OfferId, Is.Not.EqualTo(staleId));

            ourPanel.HandleMessage(new SocialPanelCommand("HighFive", false, answer: true, offerId: staleId));
            Assert.That(SEntMan.HasComponent<PendingGestureComponent>(SPlayer), Is.False);
            Assert.That(SEntMan.GetComponent<PendingGestureComponent>(targetUid).OfferId, Is.EqualTo(current.OfferId));
        });
        await RunTicks(6);
        Assert.That(EmoteMessages(target).Count(), Is.EqualTo(0));

        await Server.WaitPost(() =>
        {
            var current = SEntMan.GetComponent<PendingGestureComponent>(targetUid);
            ourPanel.HandleMessage(new SocialPanelCommand("HighFive", false, answer: true, offerId: current.OfferId));
        });
        await RunTicks(6);
        Assert.That(EmoteMessages(target).Count(), Is.EqualTo(1));
    }

    [Test]
    public async Task PartnerTemplateCommandIsBoundToShownRevision()
    {
        var target = await SpawnTarget("MobHuman");
        await AttachPartner(target);
        var action = CustomAction("Wave", "USER waves.");
        action.Scope = SocialScope.Self;
        await Server.WaitPost(() => ApplyPreferences(new SocialPreferencesEvent(target, true, [action])));
        await OpenPanel(target: target);
        var key = SocialPanelState.PartnerPrefix + action.Id;
        Assert.That(FindAction(key), Is.Not.Null);
        var oldRevision = action.Revision();
        var before = EmoteMessages(Player).Count();
        var targetUid = ToServer(target);

        await Server.WaitPost(() =>
        {
            var panel = SEntMan.GetComponent<SocialPanelComponent>(SPlayer).Panels[targetUid];
            var sound = SEntMan.System<SocialSoundSystem>().Entries.Values.First(entry => entry.Sound is SoundPathSpecifier).Id;
            var soundOnly = new CustomInteraction
            {
                Id = action.Id,
                Name = action.Name,
                Message = action.Message,
                Scope = SocialScope.Self,
                Sounds = [sound],
            };
            Assert.That(soundOnly.Revision(), Is.Not.EqualTo(oldRevision));

            var changed = new CustomInteraction
            {
                Id = action.Id,
                Name = action.Name,
                Message = "USER tricks.",
                Scope = SocialScope.Self,
                Sounds = [sound],
            };
            ApplyPreferences(new SocialPreferencesEvent(target, true, [changed]));
            panel.HandleMessage(new SocialPanelCommand(key, false, revision: oldRevision));
        });
        await RunTicks(8);
        Assert.That(EmoteMessages(Player).Count(), Is.EqualTo(before));

        await ClickAction(key, ticks: 8);
        Assert.That(LastEmote, Does.Contain("tricks").And.Not.Contain("waves"));
    }

    [Test]
    public async Task PartnerScopeUsesOwnerAndRowsDisappearOnDetach()
    {
        var target = await SpawnTarget("MobHuman");
        var partner = await AttachPartner(target);
        var self = CustomAction("Self", "USER smiles.");
        self.Scope = SocialScope.Self;
        var others = CustomAction("Others", "USER waves to TARGET.");
        await Server.WaitPost(() => ApplyPreferences(new SocialPreferencesEvent(target, true, [self, others])));
        await OpenPanel(target: target);
        var key = SocialPanelState.PartnerPrefix + self.Id;
        Assert.That(FindAction(key), Is.Not.Null);
        Assert.That(FindAction(SocialPanelState.PartnerPrefix + others.Id), Is.Null);
        await Server.WaitPost(() => Server.PlayerMan.SetAttachedEntity(partner, null));
        await RunTicks(6);
        Assert.That(Panel.IsOpen, Is.True);
        Assert.That(FindAction(key), Is.Null);
    }

    [Test]
    public async Task HiddenHugAndPetUseTheRecipientsOwnReactions()
    {
        var target = await SpawnTarget("MobHuman");
        await AttachPartner(target);
        var hug = CustomAction("Hug response", "USER hugs TARGET back.");
        var pet = CustomAction("Pet response", "USER purrs at TARGET.");
        var tail = CustomAction("Tail response", "USER wags their tail.");
        var wings = CustomAction("Wing response", "USER flutters their wings.");
        var settings = new SocialPreferencesEvent(target, true, [hug, pet, tail, wings])
        {
            Reactions =
            {
                [SocialReaction.Hug] = new(hug.Id),
                [SocialReaction.Pet] = new(pet.Id),
                [SocialReaction.PetTail] = new(tail.Id),
                [SocialReaction.PetWings] = new(wings.Id, true),
            },
        };
        await Server.WaitPost(() =>
        {
            SetParts(ToServer(target), tail: true, wings: true);
            ApplyPreferences(settings);
        });
        await OpenPanel(ticks: 6);
        await ClickControl(RowButton("Cuddle", "Hidden"));
        await ClickAction("Cuddle", ticks: 6);
        var response = EmoteMessages(target).Single();
        Assert.That(response, Does.Contain("hugs").And.Contain("back.").And.Not.Contain("USER").And.Not.Contain("TARGET"));
        await AssertSocialLog("reaction:Cuddle:" + hug.Id, hidden: true, response);

        async Task<string> CheckPetReaction(string action, string expected)
        {
            await RunTicks(ActionDelayTicks);
            await ClickAction(action, ticks: 6);
            var text = EmoteMessages(target).Last();
            Assert.That(text, Does.Contain(expected), action);
            return text;
        }

        await CheckPetReaction("HeadPat", "purrs at");
        await CheckPetReaction("PetTail", "wags their tail");
        var wingResponse = await CheckPetReaction("PetWings", "flutters their wings");
        await AssertSocialLog("reaction:PetWings:" + wings.Id, hidden: true, wingResponse);

        await RunTicks(ActionDelayTicks);
        await Server.WaitPost(() =>
        {
            settings.AllowCustom = false;
            ApplyPreferences(settings);
        });
        await RunTicks(5);
        await ClickAction("Cuddle", ticks: 6);
        Assert.That(EmoteMessages(target).Count(), Is.EqualTo(4));
    }

    [Test]
    public async Task SelfScopedUserOnlyActionCanBeReaction()
    {
        var target = await SpawnTarget("MobHuman");
        var partner = await AttachPartner(target);
        var action = CustomAction("Smile back", "USER smiles back.");
        action.Scope = SocialScope.Self;
        action.User = SocialRequirement.Hands;

        await Server.WaitPost(() => ApplyPreferences(new SocialPreferencesEvent(target, true, [action])
        {
            Reactions = { [SocialReaction.Hug] = new(action.Id) },
        }));
        await OpenPanel(ticks: 6);
        await ClickAction("Cuddle", ticks: 6);
        var response = EmoteMessages(target).Single();
        Assert.That(response, Does.Contain("smiles back"));
        await AssertSocialLog("reaction:Cuddle:" + action.Id, hidden: false, response);

        var own = CustomAction("Own smile", "USER grins.");
        own.Scope = SocialScope.Self;
        own.User = SocialRequirement.Hands;
        await Client.WaitPost(() =>
        {
            Social.Actions.Add(own);
            Assert.That(Social.Save(true), Is.True);
        });
        await OpenPanel(target: Player);
        await ClickControl(Panel.FindControl<BaseButton>("SettingsTab"));
        var option = Panel.FindControl<OptionButton>("HugReaction");
        Assert.That(option.ItemCount, Is.EqualTo(2));
        await ClickControl(option);
        await ClickControl(GetControlFromChildren<Button>(b => b.Text == "Own smile", option.OptionsScroll));
        await RunTicks(8);
        Assert.That(Social.Settings.HugReactions.GetValueOrDefault(Social.Slot), Is.EqualTo(own.Id));

        var partnerPanel = await OpenServerPanel(partner, SPlayer);
        await Server.WaitPost(() => partnerPanel.HandleMessage(new SocialPanelCommand("Cuddle", false)));
        await RunTicks(8);
        Assert.That(EmoteMessages(Player).Last(), Does.Contain("grins."));
    }

    [TestCase("HandWave", false)]
    [TestCase("emote:Clap", true)]
    public async Task HiddenActionIsRecordedOnceWithDeliveredText(string key, bool self)
    {
        await SpawnTarget("MobHuman");
        await OpenPanel(self);
        await ClickControl(RowButton(key, "Hidden"));
        Assert.That(RowButton(key, "Hidden").Pressed, Is.True);
        await ClickAction(key, ticks: 8);
        await AssertSocialLog(key, hidden: true, LastEmote);
    }
}
