using System.Linq;
using Content.Client.Stylesheets;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using static Robust.Client.UserInterface.StylesheetHelpers;

namespace Content.Client.ADT.Cargo.UI;

public static class CargoConsoleStyle
{
    public static Stylesheet Create()
    {
        var resources = IoCManager.Resolve<IResourceCache>();
        var interfaceManager = IoCManager.Resolve<IUserInterfaceManager>();
        var small = resources.NotoStack(size: 11);
        var heading = resources.NotoStack("Bold", 14);
        var section = resources.NotoStack("Bold", 12);
        var badge = new StyleBoxFlat
        {
            BackgroundColor = Color.FromHex("#262632"),
            BorderColor = Color.FromHex("#454552"),
            BorderThickness = new Thickness(1),
            ContentMarginLeftOverride = 4,
            ContentMarginRightOverride = 4,
            ContentMarginTopOverride = 1,
            ContentMarginBottomOverride = 1,
        };
        var button = ButtonBox("#44566C", "#839AB8");
        StyleRule[] rules =
        [
            Element<Label>().Class("LabelSubText").Prop(Label.StylePropertyFont, small),
            Element<RichTextLabel>().Class("LabelSubText").Prop(Label.StylePropertyFont, small),
            Element<Label>().Class("LabelHeading").Prop(Label.StylePropertyFont, heading),
            Element<Label>().Class("LabelHeadingBigger").Prop(Label.StylePropertyFont, heading),
            Element<RichTextLabel>().Class("CargoDialogTitle")
                .Prop(Label.StylePropertyFont, heading)
                .Prop(Label.StylePropertyFontColor, Color.FromHex("#A88B5E")),
            Element<Label>().Class("CargoSectionHeading")
                .Prop(Label.StylePropertyFont, section)
                .Prop(Label.StylePropertyFontColor, Color.FromHex("#A88B5E")),
            Element<Label>().Class("CargoBadgeText").Prop(Label.StylePropertyFont, small),
            Element<Label>().Class("CargoCompactButtonText")
                .Prop(Label.StylePropertyFont, small)
                .Prop(Label.StylePropertyFontColor, Color.FromHex("#F4F7FC")),
            Element<PanelContainer>().Class("CargoBadge").Prop(PanelContainer.StylePropertyPanel, badge),
            Element<ContainerButton>().Class(ContainerButton.StyleClassButton).Class("CargoCompactButton")
                .Prop(ContainerButton.StylePropertyStyleBox, button),
            Element<ContainerButton>().Class(ContainerButton.StyleClassButton).Class("CargoCompactButton")
                .Pseudo(ContainerButton.StylePseudoClassHover)
                .Prop(ContainerButton.StylePropertyStyleBox, ButtonBox("#536B87", "#A5C1E4")),
            Element<ContainerButton>().Class(ContainerButton.StyleClassButton).Class("CargoCompactButton")
                .Pseudo(ContainerButton.StylePseudoClassPressed)
                .Prop(ContainerButton.StylePropertyStyleBox, ButtonBox("#304158", "#6684AA")),
            Element<ContainerButton>().Class(ContainerButton.StyleClassButton).Class("CargoCompactButton")
                .Pseudo(ContainerButton.StylePseudoClassDisabled)
                .Prop(ContainerButton.StylePropertyStyleBox, ButtonBox("#2B3038", "#4C5564")),
            Element<ContainerButton>().Class(ContainerButton.StyleClassButton).Class("CargoCompactButton")
                .ParentOf(Element<Label>())
                .Prop(Label.StylePropertyFont, small)
                .Prop(Label.StylePropertyFontColor, Color.FromHex("#F4F7FC")),
            Element<ContainerButton>().Class(ContainerButton.StyleClassButton).Class("CargoCompactButton")
                .Pseudo(ContainerButton.StylePseudoClassDisabled)
                .ParentOf(Element<Label>())
                .Prop(Label.StylePropertyFontColor, Color.FromHex("#87909F")),
        ];
        return new Stylesheet((interfaceManager.Stylesheet?.Rules ?? Array.Empty<StyleRule>()).Concat(rules).ToArray());
    }

    private static StyleBoxFlat ButtonBox(string background, string border)
    {
        return new StyleBoxFlat
        {
            BackgroundColor = Color.FromHex(background),
            BorderColor = Color.FromHex(border),
            BorderThickness = new Thickness(2),
            ContentMarginLeftOverride = 8,
            ContentMarginRightOverride = 8,
            ContentMarginTopOverride = 3,
            ContentMarginBottomOverride = 3,
        };
    }
}
