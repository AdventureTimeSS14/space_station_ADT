using System.Linq;
using Content.Client.UserInterface.Controls;
using Content.Shared.ADT.PAI;
using Content.Shared.ADT.PAI.Components;
using JetBrains.Annotations;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Client.ADT.PAI;

[UsedImplicitly]
public sealed class ADTPaiChassisBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private SimpleRadialMenu? _menu;

    protected override void Open()
    {
        base.Open();

        if (!EntMan.TryGetComponent<ADTPaiProjectorComponent>(Owner, out var projector))
            return;

        _menu = this.CreateWindow<SimpleRadialMenu>();
        _menu.SetButtons(CreateCategories());
        TintIcons(_menu, projector.Color);
        _menu.OpenCentered();
    }

    private List<RadialMenuOptionBase> CreateCategories()
    {
        var options = new List<RadialMenuOptionBase>();
        var chassis = IoCManager.Resolve<IPrototypeManager>().EnumeratePrototypes<ADTPaiChassisPrototype>();

        foreach (var category in chassis.GroupBy(proto => proto.Category))
        {
            var entries = category.OrderBy(proto => Loc.GetString(proto.Name)).ToList();

            options.Add(new RadialMenuNestedLayerOption(CreateButtons(entries))
            {
                IconSpecifier = GetIcon(entries[0]),
                ToolTip = Loc.GetString(category.Key),
            });
        }

        return options;
    }

    private List<RadialMenuOptionBase> CreateButtons(List<ADTPaiChassisPrototype> entries)
    {
        var options = new List<RadialMenuOptionBase>();

        foreach (var chassis in entries)
        {
            options.Add(new RadialMenuActionOption<ProtoId<ADTPaiChassisPrototype>>(Select, chassis.ID)
            {
                IconSpecifier = GetIcon(chassis),
                ToolTip = Loc.GetString(chassis.Name),
            });
        }

        return options;
    }

    private static RadialMenuIconSpecifier? GetIcon(ADTPaiChassisPrototype chassis)
    {
        return RadialMenuIconSpecifier.With(new SpriteSpecifier.Rsi(chassis.Sprite, chassis.State));
    }

    private static void TintIcons(Control control, Color color)
    {
        if (control is TextureRect icon)
            icon.Modulate = color;

        foreach (var child in control.Children)
        {
            TintIcons(child, color);
        }
    }

    private void Select(ProtoId<ADTPaiChassisPrototype> chassis)
    {
        SendMessage(new ADTPaiSelectChassisMessage(chassis));
    }
}
