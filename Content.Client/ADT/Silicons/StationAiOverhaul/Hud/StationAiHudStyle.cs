using Content.Client.ADT.Silicons.StationAiOverhaul.UI;
using Content.Client.Stylesheets;
using Content.Client.Stylesheets.Stylesheets;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using static Content.Client.Stylesheets.StylesheetHelpers;

namespace Content.Client.ADT.Silicons.StationAiOverhaul.Hud;

[CommonSheetlet]
public sealed class StationAiHudStyle : Sheetlet<NanotrasenStylesheet>
{
    internal const string StyleClassToolbar = "StationAiToolbar";
    internal const string StyleClassChat = "StationAiChat";

    public override StyleRule[] GetRules(NanotrasenStylesheet sheet, object config)
    {
        var normal = ToolbarBox(AiProjectsStyle.Surface);
        var hovered = ToolbarBox(AiProjectsStyle.Selected);
        var pressed = ToolbarBox(AiProjectsStyle.Selected);
        pressed.BorderColor = AiProjectsStyle.Accent;
        // Сохраняем специфичность штатных Negative/Positive и кнопок выбора канала.
        return
        [
            .. AiProjectsStyle.GetRules(ResCache),
            E().Class(StyleClassToolbar).Box(normal),
            E().Class(StyleClassToolbar).PseudoNormal().Box(normal).Modulate(Color.White),
            E().Class(StyleClassToolbar).PseudoHovered().Box(hovered).Modulate(Color.White),
            E().Class(StyleClassToolbar).PseudoPressed().Box(pressed).Modulate(Color.White),
            E().Class(StyleClassToolbar).PseudoDisabled().Box(normal).Modulate(Color.White),
            E<ContainerButton>().Class(StyleClassChat).PseudoNormal()
                .Prop(Control.StylePropertyModulateSelf, AiProjectsStyle.Border),
            E<ContainerButton>().Class(StyleClassChat).PseudoHovered()
                .Prop(Control.StylePropertyModulateSelf, AiProjectsStyle.Accent),
            E<ContainerButton>().Class(StyleClassChat).PseudoPressed()
                .Prop(Control.StylePropertyModulateSelf, AiProjectsStyle.Selected),
        ];
    }

    private static StyleBoxFlat ToolbarBox(Color color)
    {
        var box = new StyleBoxFlat(color)
        {
            BorderColor = AiProjectsStyle.Border,
            BorderThickness = new Thickness(1),
        };
        box.SetContentMarginOverride(StyleBox.Margin.Horizontal, 10);
        box.SetContentMarginOverride(StyleBox.Margin.Vertical, 2);
        return box;
    }
}
