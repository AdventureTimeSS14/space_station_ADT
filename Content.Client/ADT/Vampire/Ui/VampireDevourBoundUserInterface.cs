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

    protected override void Open()
    {
        base.Open();

        _menu = this.CreateWindow<SimpleRadialMenu>();
        _menu.Track(Owner);
        Update();
        _menu.OpenOverMouseScreenPosition();
    }

    public override void Update()
    {
        if (_menu == null || !EntMan.TryGetComponent<BestiaComponent>(Owner, out var bestia))
            return;

        var vampires = EntMan.System<SharedVampireSystem>();
        var available = bestia.DevourTarget is { } target ? vampires.GetDevourableOrgans(bestia, target) : new HashSet<BestiaOrganType>();
        var buttons = new List<RadialMenuOptionBase>();

        foreach (var (type, icon) in bestia.OrganIcons)
        {
            var count = bestia.Trophies.GetValueOrDefault(type);
            var max = vampires.GetMaxTrophies(bestia, type);
            var name = Loc.GetString($"vampire-bestia-{type.ToString().ToLowerInvariant()}");
            var enabled = count < max && (bestia.DevourTarget == null || available.Contains(type));

            buttons.Add(new RadialMenuActionOption<BestiaOrganType>(Select, type)
            {
                IconSpecifier = RadialMenuIconSpecifier.With(icon),
                ToolTip = Loc.GetString("vampire-bestia-devour-option", ("organ", name), ("count", count), ("max", max)),
                BackgroundColor = enabled ? null : Color.DarkSlateGray.WithAlpha(128)
            });
        }

        _menu.SetButtons(buttons);
    }

    private void Select(BestiaOrganType organ)
    {
        SendPredictedMessage(new VampireDevourOrganSelectedMessage(organ));
        Close();
    }
}
