using Content.Client.Resources;
using Content.Client.Stylesheets;
using Content.Client.UserInterface.Controls;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using StylesheetHelpers = Content.Client.Stylesheets.StylesheetHelpers;

namespace Content.Client.ADT.Silicons.StationAiOverhaul.UI;

internal static class AiProjectsStyle
{
    internal const string StyleClassPanel = "StationAiPanel";
    internal static readonly Color Background = Color.FromHex("#1B1B1E");
    internal static readonly Color Surface = Color.FromHex("#25252A");
    internal static readonly Color Selected = Color.FromHex("#3D3D45");
    internal static readonly Color Accent = Color.FromHex("#B2ADA3");
    internal static readonly Color Text = Color.FromHex("#D7D5D1");
    internal static readonly Color Muted = Color.FromHex("#ABA8A2");
    internal static readonly Color Warning = Color.FromHex("#BCA47D");
    internal static readonly Color Danger = Color.FromHex("#BD918B");
    internal static readonly Color Border = Color.FromHex("#7C7C84");

    internal static void Apply(Control root, string styleClass = StyleClassPanel, string? requiredClass = null)
    {
        if (requiredClass == null || root.HasStyleClass(requiredClass))
            root.AddStyleClass(styleClass);
        foreach (var child in root.Children)
            Apply(child, styleClass, requiredClass);
    }

    internal static StyleRule[] GetRules(IResourceCache cache)
    {
        var mono = cache.NotoStack(size: 12);
        var small = cache.GetFont("/Fonts/RobotoMono/RobotoMono-Regular.ttf", 10);
        var bold = cache.NotoStack(variation: "Bold", size: 12);
        var title = cache.NotoStack(variation: "Bold", size: 14);
        var surface = new StyleBoxFlat(Surface);
        var track = new StyleBoxFlat(Color.FromHex("#35353C"));
        var button = Box(Color.FromHex("#2D2D33"), 8, 5);
        button.BorderColor = Border;
        button.BorderThickness = new Thickness(1);
        var hover = new StyleBoxFlat(button) { BackgroundColor = Color.FromHex("#36363E"), BorderColor = Accent };
        var pressed = new StyleBoxFlat(button) { BackgroundColor = Selected, BorderColor = Accent };
        var tab = Box(Background, 12, 7);
        var activeTab = new StyleBoxFlat(tab)
        {
            BorderThickness = new Thickness(0, 0, 0, 2),
            BorderColor = Accent,
        };

        return
        [
            E<PanelContainer>().Class(StyleClass.BackgroundPanel).Panel(new StyleBoxFlat(Background)).Modulate(Color.White),
            E<PanelContainer>().Class(StyleClass.PanelDark).Panel(surface),
            E<PanelContainer>().Class(StyleClass.LowDivider).Panel(track).MinSize(new(1, 1)),
            E<Label>().Font(mono).FontColor(Text),
            E<Label>().Class(StyleClass.LabelSubText).Font(small).FontColor(Muted),
            E<Label>().Class(StyleClass.LabelKeyText).Font(bold).FontColor(Text),
            E<Label>().Class(StyleClass.LabelHeading).Font(bold).FontColor(Accent),
            E<Label>().Class("AiWarning").FontColor(Warning),
            E<Label>().Class("AiAccent").FontColor(Accent),
            E<Label>().Class("AiMono").Font(small).FontColor(Muted),
            E<Label>().Class("FancyWindowTitle").Font(bold).FontColor(Accent).Margin(new Thickness(8, 4, 0, 6)),
            E<RichTextLabel>().Font(mono),
            E<OutputPanel>().Font(mono),
            E<RichTextLabel>().Class(StyleClass.LabelHeading).Font(title),
            E<RichTextLabel>().Class(StyleClass.LabelSubText).Font(small).Modulate(Muted),
            E<LineEdit>().Font(small).FontColor(Text).Box(Box(Background, 5, 5))
                .Prop(LineEdit.StylePropertyCursorColor, Text).Prop(LineEdit.StylePropertySelectionColor, Selected),
            E<LineEdit>().Pseudo(LineEdit.StylePseudoClassPlaceholder).FontColor(Muted),
            E<ProgressBar>().Prop(ProgressBar.StylePropertyBackground, track)
                .Prop(ProgressBar.StylePropertyForeground, new StyleBoxFlat(Accent)),
            E<TabContainer>().Font(mono)
                .Prop(TabContainer.StylePropertyPanelStyleBox, Box(Background, 0, 4))
                .Prop(TabContainer.StylePropertyTabStyleBox, activeTab)
                .Prop(TabContainer.StylePropertyTabStyleBoxInactive, tab)
                .Prop(TabContainer.stylePropertyTabFontColor, Text)
                .Prop(TabContainer.StylePropertyTabFontColorInactive, Muted),
            E<AiProjectRow>().Box(new StyleBoxFlat(Color.Transparent)),
            E<AiProjectRow>().PseudoHovered().Box(new StyleBoxFlat(Surface)),
            E<AiProjectRow>().PseudoPressed().Box(new StyleBoxFlat(Selected)
            {
                BorderColor = Accent,
                BorderThickness = new Thickness(3, 0, 0, 0),
                ContentMarginLeftOverride = 0,
            }),
            E<Label>().Class(ContainerButton.StyleClassButton).Font(small).FontColor(Text),
            E<OptionButton>().Box(button).Modulate(Color.White),
            E<OptionButton>().PseudoHovered().Box(hover),
            E<OptionButton>().PseudoPressed().Box(pressed),
            E<OptionButton>().PseudoDisabled().Box(Box(Background, 7, 5)),
            ButtonRule().Box(button),
            E<SpinBox>().ParentOf(ButtonRule()).MinWidth(26),
            ButtonRule().PseudoNormal().Box(button).Modulate(Color.White),
            ButtonRule().Class("Primary").PseudoNormal().Box(pressed),
            ButtonRule().Class("Filter").PseudoNormal().Box(Box(Background, 7, 5)),
            ButtonRule().Class("Link").ParentOf(E<Label>()).AlignMode(Label.AlignMode.Left),
            ButtonRule().PseudoHovered().Box(hover).Modulate(Color.White),
            ButtonRule().PseudoPressed().Box(pressed).Modulate(Color.White),
            ButtonRule().PseudoDisabled().Box(Box(Background, 7, 5)).Modulate(Color.White),
            ButtonRule().PseudoDisabled().ParentOf(E<Label>()).FontColor(Muted),
            E<Label>().Class(MenuButton.StyleClassLabelTopButton).Font(small).FontColor(Muted),
        ];
    }

    private static MutableSelectorElement E<T>() where T : Control =>
        StylesheetHelpers.E<T>().Class(StyleClassPanel);

    private static MutableSelectorElement ButtonRule() => E<Button>().Class(ContainerButton.StyleClassButton);

    private static StyleBoxFlat Box(Color color, float horizontal, float vertical)
    {
        var box = new StyleBoxFlat(color);
        box.SetContentMarginOverride(StyleBox.Margin.Horizontal, horizontal);
        box.SetContentMarginOverride(StyleBox.Margin.Vertical, vertical);
        return box;
    }
}
