using Content.Client.UserInterface.Controls;
using Content.Shared.ADT.Vampire;
using Content.Shared.ADT.Vampire.Components;
using JetBrains.Annotations;
using Robust.Client.UserInterface;
using Robust.Shared.Prototypes;

namespace Content.Client.ADT.Vampire.Ui;

[UsedImplicitly]
public sealed class VampireDevourBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private SimpleRadialMenu? _menu;
    private HashSet<BestiaOrganType> _available = new();

    protected override void Open()
    {
        base.Open();

        _menu = this.CreateWindow<SimpleRadialMenu>();
        _menu.Track(Owner);
        Update();
        _menu.OpenOverMouseScreenPosition();
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is not VampireDevourBoundUserInterfaceState devour)
            return;

        _available = devour.Available;
        Update();
    }

    public override void Update()
    {
        if (_menu == null || !EntMan.TryGetComponent<BestiaComponent>(Owner, out var bestia))
            return;

        var vampires = EntMan.System<SharedVampireSystem>();
        var buttons = new List<RadialMenuOptionBase>();

        foreach (var (type, icon) in bestia.OrganIcons)
        {
            var count = bestia.Trophies.GetValueOrDefault(type);
            var max = vampires.GetMaxTrophies(bestia, type);
            var name = Loc.GetString($"vampire-bestia-{type.ToString().ToLowerInvariant()}");
            var enabled = count < max && _available.Contains(type);

            buttons.Add(new RadialMenuActionOption<BestiaOrganType>(enabled ? Select : Ignore, type)
            {
                IconSpecifier = RadialMenuIconSpecifier.With(icon),
                ToolTip = Loc.GetString("vampire-bestia-devour-option", ("organ", name), ("count", count), ("max", max)),
                BackgroundColor = enabled ? null : Color.DarkSlateGray.WithAlpha(128)
            });
        }

        _menu.SetButtons(buttons);
    }

    private static void Ignore(BestiaOrganType organ)
    {
    }

    private void Select(BestiaOrganType organ)
    {
        SendPredictedMessage(new VampireDevourOrganSelectedMessage(organ));
        Close();
    }
}
