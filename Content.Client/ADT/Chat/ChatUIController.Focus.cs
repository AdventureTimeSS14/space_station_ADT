using System.Linq;
using Content.Client.UserInterface.Screens;
using Content.Client.UserInterface.Systems.Chat.Widgets;

namespace Content.Client.UserInterface.Systems.Chat;

public sealed partial class ChatUIController
{
    private ChatBox? MainChat => UIManager.ActiveScreen is InGameScreen screen
        ? screen.ChatBox
        : _chats.FirstOrDefault(chat => chat.Main && chat.VisibleInTree);
}
