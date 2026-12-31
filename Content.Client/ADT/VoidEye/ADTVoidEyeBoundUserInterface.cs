using Content.Client.UserInterface.Controls;
using Content.Shared.ADT.VoidEye;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client.ADT.VoidEye;

[UsedImplicitly]
public sealed class ADTVoidEyeBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private static readonly Color EnabledColor = Color.FromHex("#6957A5B0");
    private static readonly Color EnabledHoverColor = Color.FromHex("#8172B7D0");

    private SimpleRadialMenu? _menu;

    protected override void Open()
    {
        base.Open();

        if (!EntMan.TryGetComponent<ADTVoidEyeComponent>(Owner, out var eye))
            return;

        _menu = this.CreateWindow<SimpleRadialMenu>();
        _menu.SetButtons(CreateButtons(eye));
        _menu.OpenOverMouseScreenPosition();
    }

    private List<RadialMenuOptionBase> CreateButtons(ADTVoidEyeComponent eye)
    {
        var options = new List<RadialMenuOptionBase>();

        foreach (var effect in eye.Effects)
        {
            var enabled = !eye.Disabled.Contains(effect.Id);
            var tooltip = enabled ? "adt-void-eye-effect-on" : "adt-void-eye-effect-off";

            options.Add(new RadialMenuActionOption<string>(Toggle, effect.Id)
            {
                IconSpecifier = RadialMenuIconSpecifier.With(effect.Icon),
                ToolTip = Loc.GetString(tooltip, ("effect", Loc.GetString(effect.Name))),
                BackgroundColor = enabled ? EnabledColor : null,
                HoverBackgroundColor = enabled ? EnabledHoverColor : null,
            });
        }

        return options;
    }

    private void Toggle(string effect)
    {
        SendMessage(new ADTVoidEyeToggleMessage(effect));
    }
}
