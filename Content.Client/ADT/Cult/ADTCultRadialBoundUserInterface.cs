using Content.Client.UserInterface.Controls;
using Content.Shared.ADT.Cult;
using JetBrains.Annotations;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Shared.Map;

namespace Content.Client.ADT.Cult;

[UsedImplicitly]
public sealed class ADTCultRadialBoundUserInterface : BoundUserInterface
{
    [Dependency] private IEyeManager _eye = default!;

    private SimpleRadialMenu? _menu;

    public ADTCultRadialBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();
        _menu = this.CreateWindow<SimpleRadialMenu>();
        _menu.KeepOpenCondition = IsOwnerVisible;
        _menu.Track(Owner);
        _menu.OpenOverMouseScreenPosition();
        Refresh();
    }

    private bool IsOwnerVisible()
    {
        return EntMan.TryGetComponent(Owner, out TransformComponent? xform)
            && xform.MapID != MapId.Nullspace
            && xform.MapID == _eye.CurrentEye.Position.MapId;
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);
        Refresh();
    }

    private void Refresh()
    {
        if (_menu == null || State is not ADTCultRadialState state)
            return;

        _menu.SetButtons(Convert(state.Options), new SimpleRadialMenuSettings
        {
            DefaultContainerRadius = GetRadius(state.Options.Count),
        });
    }

    private static int GetRadius(int count)
    {
        return Math.Max(64, count * 11);
    }

    private List<RadialMenuOptionBase> Convert(List<ADTCultRadialOption> options)
    {
        var buttons = new List<RadialMenuOptionBase>();
        for (var i = 0; i < options.Count; i++)
        {
            var option = options[i];
            var icon = RadialMenuIconSpecifier.With(option.Icon);

            if (option.Children is { Count: > 0 } children)
            {
                buttons.Add(new RadialMenuNestedLayerOption(Convert(children), GetRadius(children.Count))
                {
                    ToolTip = option.Text,
                    IconSpecifier = icon,
                    Order = i,
                });
                continue;
            }

            buttons.Add(new RadialMenuActionOption<string>(Select, option.Id)
            {
                ToolTip = option.Text,
                IconSpecifier = icon,
                Order = i,
            });
        }

        return buttons;
    }

    private void Select(string id)
    {
        SendMessage(new ADTCultRadialSelectMessage(id));
        Close();
    }
}
