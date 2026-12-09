using Content.Client.Strip;
using Content.Client.UserInterface.Controls;
using Content.Shared.ADT.CCVar;
using Content.Shared.ADT.Emoting;
using Content.Shared.Interaction;
using Robust.Client.Player;
using Robust.Shared.Configuration;

namespace Content.Client.ADT.Emoting;

public sealed class HandEmotesUiSystem : EntitySystem
{
    [Dependency] private readonly IConfigurationManager _cfg = default!;
    [Dependency] private readonly IPlayerManager _player = default!;
    [Dependency] private readonly HandEmotesSystem _handEmotes = default!;
    [Dependency] private readonly SharedInteractionSystem _interaction = default!;

    private SimpleRadialMenu? _menu;
    private EntityUid? _menuTarget;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<HandEmotesComponent, ActivateInWorldEvent>(OnActivate,
            before: new[] { typeof(StrippableSystem) });
    }

    private void OnActivate(Entity<HandEmotesComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled || !args.Complex)
            return;

        if (!_handEmotes.CanOpenWheel(args.User, ent.Owner))
            return;

        args.Handled = true;

        if (_player.LocalEntity != args.User)
            return;

        OpenWheel(ent.Owner);
    }

    private void OpenWheel(EntityUid target)
    {
        CloseMenu();

        var emotes = _handEmotes.GetAvailableEmotes(target);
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

        _menuTarget = target;
        _menu = new SimpleRadialMenu();
        _menu.SetButtons(models);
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

    private void Select(EntityUid target, HandEmotePrototype emote)
    {
        if (Deleted(target))
            return;

        RaisePredictiveEvent(new HandEmoteSelectedEvent(GetNetEntity(target), emote.ID));
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_menu == null)
            return;

        if (_player.LocalEntity is not { } user ||
            _menuTarget is not { } target ||
            Deleted(target) ||
            !_interaction.InRangeUnobstructed(user, target))
        {
            CloseMenu();
        }
    }

    private void CloseMenu()
    {
        if (_menu == null)
            return;

        _menuTarget = null;
        _menu.OnClose -= CloseMenu;
        _menu.Dispose();
        _menu = null;
    }
}
