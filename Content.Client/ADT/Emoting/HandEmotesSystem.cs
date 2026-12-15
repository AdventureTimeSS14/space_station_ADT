using Content.Client._RMC14.Atmos;
using Content.Client.Buckle;
using Content.Client.UserInterface.Controls;
using Content.Shared.ADT.CCVar;
using Content.Shared.ADT.Emoting;
using Content.Shared.ADT.Systems.PickupHumans;
using Content.Shared.Bed.Sleep;
using Content.Shared.Interaction;
using Robust.Client.Player;
using Robust.Shared.Configuration;

namespace Content.Client.ADT.Emoting;

public sealed class HandEmotesSystem : SharedHandEmotesSystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;

    private const int WheelRadius = 70;

    private SimpleRadialMenu? _menu;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<HandEmotesComponent, InteractHandEvent>(OnInteractHand,
            after: new[] { typeof(BuckleSystem), typeof(RMCFlammableSystem), typeof(SleepingSystem), typeof(PickupHumansSystem) });
    }

    public override void Shutdown()
    {
        base.Shutdown();

        CloseMenu();
    }

    protected override void OpenWheel(EntityUid user, EntityUid target)
    {
        if (!Timing.IsFirstTimePredicted || _player.LocalEntity != user)
            return;

        CloseMenu();

        var emotes = GetAvailableEmotes(target);
        var models = new List<RadialMenuOptionBase>(emotes.Count);
        foreach (var emote in emotes)
        {
            models.Add(new RadialMenuActionOption<HandEmotePrototype>(selected => Select(target, selected), emote)
            {
                IconSpecifier = RadialMenuIconSpecifier.With(emote.Icon),
                ToolTip = Loc.GetString(emote.Name),
                Order = -emote.Priority,
            });
        }

        _menu = new SimpleRadialMenu();
        _menu.SetButtons(models, new SimpleRadialMenuSettings
        {
            DefaultContainerRadius = WheelRadius,
        });
        _menu.KeepOpenCondition = () => CanKeepWheel(user, target);
        _menu.OnClose += CloseMenu;

        if (_cfg.GetCVar(ADTCCVars.CenterRadialMenu))
        {
            _menu.OpenCentered();
        }
        else
        {
            _menu.Track(target);
            _menu.OpenOverMouseScreenPosition();
        }
    }

    private bool CanKeepWheel(EntityUid user, EntityUid target)
    {
        if (_player.LocalEntity != user || Deleted(target))
            return false;

        return _interaction.InRangeUnobstructed(user, target, InteractRange);
    }

    private void Select(EntityUid target, HandEmotePrototype emote)
    {
        if (Deleted(target))
            return;

        RaisePredictiveEvent(new RequestHandEmoteEvent(GetNetEntity(target), emote.ID));
    }

    private void CloseMenu()
    {
        if (_menu == null)
            return;

        _menu.OnClose -= CloseMenu;
        _menu.Dispose();
        _menu = null;
    }
}
