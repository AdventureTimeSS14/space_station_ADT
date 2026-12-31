using System.Numerics;
using Content.Client.Stylesheets;
using Content.Client.UserInterface.Controls;
using Robust.Client.UserInterface;
using Robust.Shared.Prototypes;

namespace Content.Client.ADT.Silicons.StationAiOverhaul.UI;

public sealed class AiProjectsWindow : FancyWindow
{
    internal AiProjectPanel Panel { get; } = new(IoCManager.Resolve<IPrototypeManager>());

    public AiProjectsWindow()
    {
        ((Control) this).Stylesheet = AiProjectsStyle.Create(UserInterfaceManager);
        HeaderClass = StyleClass.PanelDark;
        Title = Loc.GetString("ent-ActionStationAiProjects");
        HelpGuidebookIds = new() { "ADTStationAi" };
        MinSize = new Vector2(920, 570);
        var available = UserInterfaceManager.WindowRoot.Size - new Vector2(20);
        SetSize = Vector2.Clamp(available, MinSize, new Vector2(1260, 775));
        ContentsContainer.AddChild(Panel);
    }
}
