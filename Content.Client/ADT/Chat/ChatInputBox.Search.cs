using System.Numerics;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Utility;

namespace Content.Client.UserInterface.Systems.Chat.Controls;

public partial class ChatInputBox
{
    private Button CreateSearchButton()
    {
        var button = new Button
        {
            Name = "SearchButton",
            ToolTip = Loc.GetString("hud-adt-chat-search-button-tooltip"),
            StyleClasses = { StyleClassChatFilterOptionButton },
            MinSize = new Vector2(28, 0),
        };
        button.AddChild(new TextureRect
        {
            Texture = IoCManager.Resolve<IResourceCache>().GetResource<TextureResource>(
                new ResPath("/Textures/Interface/VerbIcons/examine.svg.192dpi.png")).Texture,
            SetSize = new Vector2(20),
            HorizontalAlignment = HAlignment.Center,
            VerticalAlignment = VAlignment.Center,
            Stretch = TextureRect.StretchMode.KeepAspectCentered,
        });
        button.OnPressed += _ => OnSearchButtonPressed?.Invoke();
        return button;
    }
}
