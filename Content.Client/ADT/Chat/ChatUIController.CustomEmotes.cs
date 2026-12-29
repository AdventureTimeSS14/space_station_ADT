using System.Text.RegularExpressions;
using Content.Client.ADT.Chat;
using Content.Client.ADT.Chat.UI;
using Content.Client.UserInterface.Systems.Chat.Widgets;
using Content.Shared.Chat;
using Robust.Shared.ContentPack;
using Robust.Shared.Console;
using Robust.Shared.Serialization.Manager;
using Robust.Shared.Utility;

namespace Content.Client.UserInterface.Systems.Chat;

/// <summary>
/// Пользовательские замены текста на эмоуты и автозамены слов.
/// </summary>
public sealed partial class ChatUIController
{
    [Dependency] private readonly IResourceManager _resources = default!;
    [Dependency] private readonly ISerializationManager _serialization = default!;

    private const ChatSelectChannel ReplacementChannels =
        ChatSelectChannel.Local | ChatSelectChannel.Whisper | ChatSelectChannel.Radio | ChatSelectChannel.Emotes;

    private List<(Regex Regex, string Value)> _customEmotes = new();

    private List<(Regex Regex, string Value)> _customReplacements = new();

    private string _customEmotesRaw = string.Empty;

    private string _customReplacementsRaw = string.Empty;

    private CustomEmotesWindow? _customEmotesWindow;

    private void InitializeCustomEmotes()
    {
        (_customEmotesRaw, _customReplacementsRaw) = CustomEmoteStorage.Load(_resources, _serialization, _sawmill);
        ReparseCustomEmotes();
    }

    private void ReparseCustomEmotes()
    {
        var conflicts = CustomEmoteParser.FindConflicts(_customEmotesRaw, _customReplacementsRaw);
        _customEmotes = CustomEmoteParser.Parse(_customEmotesRaw, conflicts);
        _customReplacements = CustomEmoteParser.ParseReplacements(_customReplacementsRaw, conflicts);
    }

    public bool UpdateCustomEmotes(string newEmotes, string newReplacements)
    {
        _customEmotesRaw = newEmotes;
        _customReplacementsRaw = newReplacements;

        var saved = CustomEmoteStorage.Save(
            _resources,
            _serialization,
            _sawmill,
            newEmotes,
            newReplacements);

        ReparseCustomEmotes();
        return saved;
    }

    public void OpenCustomEmotesWindow()
    {
        if (_customEmotesWindow is { Disposed: false, IsOpen: true })
        {
            _customEmotesWindow.MoveToFront();
            return;
        }

        if (_customEmotesWindow is null or { Disposed: true })
        {
            _customEmotesWindow = new CustomEmotesWindow();
            _customEmotesWindow.OnApply += UpdateCustomEmotes;
        }

        _customEmotesWindow.SetEntries(_customEmotesRaw, _customReplacementsRaw);
        _customEmotesWindow.OpenCentered();
    }

    private string ApplyCustomReplacements(ChatSelectChannel channel, string text)
    {
        if (_customReplacements.Count == 0 || (channel & ReplacementChannels) == 0)
            return text;

        var result = CustomEmoteParser.ApplyReplacements(
            _customReplacements,
            text,
            CustomEmoteParser.BodyStart(channel, text),
            MaxMessageLength);

        if (channel != ChatSelectChannel.Radio
            && !result.StartsWith(SharedChatSystem.LocalPrefix)
            && TryGetRadioChannel(result, out _))
        {
            return text;
        }

        return result;
    }

    private bool TrySendCustomEmote(ChatBox box, ChatSelectChannel channel, string text)
    {
        if (_customEmotes.Count == 0)
            return false;

        if (channel is not (ChatSelectChannel.Local or ChatSelectChannel.Whisper or ChatSelectChannel.Emotes))
            return false;

        if (!CustomEmoteParser.TryApply(_customEmotes, text, out var cleaned, out var emote))
            return false;

        if (emote!.Length > MaxMessageLength)
        {
            box.AddLine(
                Loc.GetString("chat-manager-max-message-length", ("maxMessageLength", MaxMessageLength)),
                Color.Orange);
            return true;
        }

        _consoleHost.ExecuteCommand($"me \"{CommandParsing.Escape(emote)}\"");

        if (cleaned.Length > 0)
            _manager.SendMessage(cleaned, channel);

        return true;
    }
}
