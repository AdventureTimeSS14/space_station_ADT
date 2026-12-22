using System.Threading.Tasks;
using Content.Server.ADT.Discord.Chat;
using Content.Server.Administration.Logs;
using Content.Server.Database;
using Content.Server.Discord.DiscordLink;
using Content.Shared.Administration;
using Content.Shared.CCVar;
using Content.Shared.Database;
using NetCord.Gateway;
using Robust.Shared.Asynchronous;
using Robust.Shared.Network;
using Robust.Shared.Utility;

namespace Content.Server.Administration.Systems;

public sealed partial class BwoinkSystem
{
    [Dependency] private readonly DiscordLink _discordLink = default!;
    [Dependency] private readonly DiscordChatIdentityManager _identityManager = default!;
    [Dependency] private readonly ITaskManager _taskManager = default!;
    [Dependency] private readonly IAdminLogManager _adminLogger = default!;

    private readonly Dictionary<ulong, NetUserId> _discordReplyTargets = new();

    private void InitializeDiscordReplies()
    {
        _discordLink.OnMessageReceived += OnDiscordMessageReceived;
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _discordLink.OnMessageReceived -= OnDiscordMessageReceived;
        _playerManager.PlayerStatusChanged -= OnPlayerStatusChanged;
        _discordReplyTargets.Clear();
    }

    private void SetDiscordReplyTarget(NetUserId userId, string messageId)
    {
        if (!ulong.TryParse(messageId, out var parsedId))
        {
            _sawmill.Error($"Discord returned an invalid AHelp message ID: {messageId}");
            return;
        }

        _discordReplyTargets[parsedId] = userId;
    }

    private void RemoveRelayMessage(NetUserId userId)
    {
        if (_relayMessages.TryGetValue(userId, out var interaction) &&
            interaction.Id != null &&
            ulong.TryParse(interaction.Id, out var messageId) &&
            _discordReplyTargets.TryGetValue(messageId, out var target) &&
            target.Equals(userId))
        {
            _discordReplyTargets.Remove(messageId);
        }

        _relayMessages.Remove(userId);
    }

    private async void OnDiscordMessageReceived(Message message)
    {
        if (message.Author.IsBot || message.MessageReference is not { } reference || reference.MessageId == 0)
            return;

        DiscordReplyResult result;
        try
        {
            var validation = await RunOnMainThread(() => ValidateDiscordReply(message));
            if (validation != DiscordReplyResult.Ready)
            {
                await ReportDiscordReplyResult(message, validation);
                return;
            }

            var identity = await _identityManager.GetCurrentIdentityAsync(message.Author.Id);
            result = await RunOnMainThread(() => SendDiscordAHelpReply(message, identity));
        }
        catch (Exception e)
        {
            _sawmill.Error($"Failed to process Discord AHelp reply {message.Id}: {e}");
            result = DiscordReplyResult.Error;
        }

        await ReportDiscordReplyResult(message, result);
    }

    private DiscordReplyResult ValidateDiscordReply(Message message)
    {
        if (_webhookUrl == string.Empty ||
            _webhookData is not { ChannelId: { } channelId, Id: { } webhookId } ||
            !ulong.TryParse(channelId, out var parsedChannelId) ||
            message.ChannelId != parsedChannelId)
        {
            return DiscordReplyResult.Ignored;
        }

        var reference = message.MessageReference!;
        if (reference.ChannelId != 0 && reference.ChannelId != parsedChannelId)
            return DiscordReplyResult.Ignored;

        if (_discordReplyTargets.ContainsKey(reference.MessageId))
        {
            return message.Attachments.Count == 0 && !string.IsNullOrWhiteSpace(message.Content)
                ? DiscordReplyResult.Ready
                : DiscordReplyResult.InvalidMessage;
        }

        if (message.ReferencedMessage?.WebhookId is { } referencedWebhookId &&
            ulong.TryParse(webhookId, out var parsedWebhookId) &&
            referencedWebhookId == parsedWebhookId)
        {
            return DiscordReplyResult.UnknownConversation;
        }

        return DiscordReplyResult.Ignored;
    }

    private DiscordReplyResult SendDiscordAHelpReply(Message message, DiscordChatIdentity? identity)
    {
        if (identity == null ||
            message.MessageReference == null ||
            !_discordReplyTargets.TryGetValue(message.MessageReference.MessageId, out var targetUserId) ||
            !_relayMessages.TryGetValue(targetUserId, out var interaction))
        {
            return identity == null ? DiscordReplyResult.Unauthorized : DiscordReplyResult.UnknownConversation;
        }

        var senderName = identity.UserName;
        string? title;
        string? colorOverride = null;
        AdminFlags flags;

        if (_playerManager.TryGetSessionById(identity.UserId, out var senderSession))
        {
            var adminData = _adminManager.GetAdminData(senderSession);
            if (adminData?.HasFlag(AdminFlags.Adminhelp) != true)
                return DiscordReplyResult.Unauthorized;

            senderName = senderSession.Name;
            title = adminData.Title;
            flags = adminData.Flags;
            if (_preferencesManager.GetPreferences(senderSession.UserId).AdminOOCColor is { } adminColor)
                colorOverride = adminColor.ToHex();
        }
        else
        {
            if (!identity.IsActiveAdmin || !identity.AdminFlags.HasFlag(AdminFlags.Adminhelp))
                return DiscordReplyResult.Unauthorized;

            flags = identity.AdminFlags;
            title = _config.GetCVar(CCVars.AdminUseCustomNamesAdminRank) && identity.CustomTitle != null
                ? identity.CustomTitle
                : identity.RankName;
        }

        var text = message.Content.Trim();
        if (text.Length == 0 || message.Attachments.Count != 0)
            return DiscordReplyResult.InvalidMessage;

        var adminPrefix = string.Empty;
        if (_config.GetCVar(CCVars.AhelpAdminPrefix) && title != null)
            adminPrefix = $"[bold]\\[{FormattedMessage.EscapeText(title)}\\][/bold] ";

        var senderColor = flags == AdminFlags.Adminhelp ? "purple" : colorOverride ?? "red";
        var adminName = $"(D){senderName}";
        var formattedAdminName = $"[color={senderColor}]{adminPrefix}{FormattedMessage.EscapeText(adminName)}[/color]";
        var escapedText = FormattedMessage.EscapeText(text);
        var adminMessage = new BwoinkTextMessage(
            targetUserId,
            identity.UserId,
            $"{formattedAdminName}: {escapedText}",
            playSound: true);

        var admins = GetTargetAdmins();
        foreach (var admin in admins)
        {
            RaiseNetworkEvent(adminMessage, admin);
        }

        var playerOnline = _playerManager.TryGetSessionById(targetUserId, out var targetSession);
        if (playerOnline && !admins.Contains(targetSession!.Channel))
        {
            var playerName = _overrideClientName == string.Empty ? adminName : _overrideClientName;
            var formattedPlayerName = $"[color={senderColor}]{adminPrefix}{FormattedMessage.EscapeText(playerName)}[/color]";
            var playerMessage = new BwoinkTextMessage(
                targetUserId,
                identity.UserId,
                $"{formattedPlayerName}: {escapedText}",
                playSound: true);
            RaiseNetworkEvent(playerMessage, targetSession.Channel);
        }

        _activeConversations[targetUserId] = DateTime.Now;

        if (_webhookUrl != string.Empty)
        {
            var queue = _messageQueues.GetOrNew(targetUserId);
            var messageParams = new AHelpMessageParams(
                adminName,
                text,
                true,
                _gameTicker.RoundDuration().ToString("hh\\:mm\\:ss"),
                _gameTicker.RunLevel,
                playedSound: true,
                noReceivers: GetNonAfkAdmins().Count == 0);
            queue.Enqueue(GenerateAHelpMessage(messageParams));
        }

        _adminLogger.Add(
            LogType.AdminMessage,
            LogImpact.Low,
            $"Discord AHelp reply from {senderName} ({identity.UserId}, Discord {message.Author.Id}) to {interaction.Username} ({targetUserId}): {text}");

        return playerOnline ? DiscordReplyResult.Sent : DiscordReplyResult.PlayerOffline;
    }

    private async Task ReportDiscordReplyResult(Message message, DiscordReplyResult result)
    {
        if (result is DiscordReplyResult.Ready or DiscordReplyResult.Ignored)
            return;

        var emoji = result switch
        {
            DiscordReplyResult.Sent => "✅",
            DiscordReplyResult.PlayerOffline => "⚠️",
            _ => "❌",
        };

        var notice = result switch
        {
            DiscordReplyResult.PlayerOffline =>
                "Игрок сейчас офлайн. Ответ добавлен в дталог, но игрок его не получил.",
            DiscordReplyResult.Unauthorized =>
                "Ответ не отправлен. Нужен привязанный игровой аккаунт с правом на ахелп.",
            DiscordReplyResult.UnknownConversation =>
                "Ответ не отправлен. Этот ахелп больше не активен.",
            DiscordReplyResult.InvalidMessage =>
                "Ответ не отправлен. Отправьте текстовое сообщение без вложений.",
            DiscordReplyResult.Error =>
                "Ответ не отправлен из-за внутренней ошибки. Подробности записаны в лог сервера.",
            _ => null,
        };

        try
        {
            await _discordLink.AddReactionAsync(message.ChannelId, message.Id, emoji);
        }
        catch (Exception e)
        {
            _sawmill.Error($"Failed to react to Discord AHelp reply {message.Id}: {e}");
        }

        if (notice == null)
            return;

        try
        {
            await _discordLink.ReplyAsync(message, notice);
        }
        catch (Exception e)
        {
            _sawmill.Error($"Failed to send Discord AHelp reply status for {message.Id}: {e}");
        }
    }

    private async Task<T> RunOnMainThread<T>(Func<T> func)
    {
        var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        _taskManager.RunOnMainThread(() =>
        {
            try
            {
                completion.TrySetResult(func());
            }
            catch (Exception e)
            {
                completion.TrySetException(e);
            }
        });

        return await completion.Task;
    }

    private enum DiscordReplyResult
    {
        Ready,
        Ignored,
        Sent,
        PlayerOffline,
        Unauthorized,
        UnknownConversation,
        InvalidMessage,
        Error,
    }
}
