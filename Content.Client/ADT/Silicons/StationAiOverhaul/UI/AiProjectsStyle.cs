using Content.Client.Resources;
using Content.Client.Stylesheets;
using Content.Client.Stylesheets.Colorspace;
using Content.Client.Stylesheets.Palette;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using static Content.Client.Stylesheets.StylesheetHelpers;

namespace Content.Client.ADT.Silicons.StationAiOverhaul.UI;

internal static class AiProjectsStyle
{
    private static readonly Color Background = Color.FromHex("#111315");
    private static readonly Color Selected = Color.FromHex("#34393E");
    internal static readonly Color Accent = Palettes.Gold.Text;
    internal static readonly Color Text = Color.Gainsboro;
    private static readonly Color Muted = Color.Silver;

    public static Stylesheet Create(IUserInterfaceManager ui)
    {
        var cache = IoCManager.Resolve<IResourceCache>();
        var mono = cache.GetFont("/Fonts/RobotoMono/RobotoMono-Regular.ttf", 11);
        var small = cache.GetFont("/Fonts/RobotoMono/RobotoMono-Regular.ttf", 10);
        var bold = cache.GetFont("/Fonts/RobotoMono/RobotoMono-Bold.ttf", 11);
        var title = cache.GetFont("/Fonts/RobotoMono/RobotoMono-Bold.ttf", 13);
        var surface = new StyleBoxFlat(Color.FromHex("#191C1F"));
        var track = new StyleBoxFlat(Color.FromHex("#303438"));
        var fill = Palettes.Green.Base.NudgeLightness(Palettes.Green.LightnessShift);
        var button = Box(Color.White, 7, 5);
        var tab = Box(Background, 12, 7);
        var activeTab = new StyleBoxFlat(tab)
        {
            BorderThickness = new Thickness(0, 0, 0, 2),
            BorderColor = Accent,
        };

        return new Stylesheet([
            .. ui.Stylesheet?.Rules ?? [],
            E<PanelContainer>().Class(StyleClass.BackgroundPanel).Panel(new StyleBoxFlat(Background)).Modulate(Color.White),
            E<PanelContainer>().Class(StyleClass.PanelDark).Panel(surface),
            E<PanelContainer>().Class(StyleClass.LowDivider).Panel(track).MinSize(new(1, 1)),
            E<Label>().Font(mono).FontColor(Text),
            E<Label>().Class(StyleClass.LabelSubText).Font(small).FontColor(Muted),
            E<Label>().Class(StyleClass.LabelKeyText).Font(bold).FontColor(Text),
            E<Label>().Class(StyleClass.LabelHeading).Font(bold).FontColor(Accent),
            E<Label>().Class("FancyWindowTitle").Font(bold).FontColor(Accent).Margin(new Thickness(8, 4, 0, 6)),
            E<RichTextLabel>().Font(mono),
            E<RichTextLabel>().Class(StyleClass.LabelHeading).Font(title),
            E<RichTextLabel>().Class(StyleClass.LabelSubText).Font(small).Modulate(Muted),
            E<LineEdit>().Font(small).FontColor(Text).Box(Box(Background, 5, 5))
                .Prop(LineEdit.StylePropertyCursorColor, Text).Prop(LineEdit.StylePropertySelectionColor, Selected),
            E<LineEdit>().Pseudo(LineEdit.StylePseudoClassPlaceholder).FontColor(Muted),
            E<ProgressBar>().Prop(ProgressBar.StylePropertyBackground, track)
                .Prop(ProgressBar.StylePropertyForeground, new StyleBoxFlat(fill)),
            E<TabContainer>().Font(mono)
                .Prop(TabContainer.StylePropertyPanelStyleBox, Box(Background, 0, 4))
                .Prop(TabContainer.StylePropertyTabStyleBox, activeTab)
                .Prop(TabContainer.StylePropertyTabStyleBoxInactive, tab)
                .Prop(TabContainer.stylePropertyTabFontColor, Text)
                .Prop(TabContainer.StylePropertyTabFontColorInactive, Muted),
            E<AiProjectRow>().Box(new StyleBoxFlat(Color.Transparent)),
            E<AiProjectRow>().PseudoHovered().Box(new StyleBoxFlat(Color.FromHex("#25292D"))),
            E<AiProjectRow>().PseudoPressed().Box(new StyleBoxFlat(Selected)
            {
                BorderColor = Accent,
                BorderThickness = new Thickness(3, 0, 0, 0),
                ContentMarginLeftOverride = 0,
            }),
            E<Label>().Class(ContainerButton.StyleClassButton).Font(small).FontColor(Text),
            E<OptionButton>().Box(button).Modulate(Color.FromHex("#272B30")),
            E<OptionButton>().PseudoHovered().Modulate(Color.FromHex("#41474D")),
            E<OptionButton>().PseudoPressed().Modulate(Selected),
            E<OptionButton>().PseudoDisabled().Modulate(Color.FromHex("#202326")),
            ButtonRule().Box(button),
            E<SpinBox>().ParentOf(ButtonRule()).MinWidth(26),
            ButtonRule().PseudoNormal().Modulate(Color.FromHex("#272B30")),
            ButtonRule().Class("Primary").PseudoNormal().Modulate(Selected),
            ButtonRule().Class("Filter").PseudoNormal().Modulate(Background),
            ButtonRule().Class("Link").ParentOf(E<Label>()).AlignMode(Label.AlignMode.Left),
            ButtonRule().PseudoHovered().Modulate(Color.FromHex("#41474D")),
            ButtonRule().PseudoPressed().Modulate(Selected),
            ButtonRule().PseudoDisabled().Modulate(Color.FromHex("#202326")),
            ButtonRule().PseudoDisabled().ParentOf(E<Label>()).FontColor(Color.DarkGray),
        ]);
    }

    private static MutableSelectorElement ButtonRule() => E<Button>().Class(ContainerButton.StyleClassButton);

    private static StyleBoxFlat Box(Color color, float horizontal, float vertical)
    {
        var box = new StyleBoxFlat(color);
        box.SetContentMarginOverride(StyleBox.Margin.Horizontal, horizontal);
        box.SetContentMarginOverride(StyleBox.Margin.Vertical, vertical);
        return box;
    }
}
