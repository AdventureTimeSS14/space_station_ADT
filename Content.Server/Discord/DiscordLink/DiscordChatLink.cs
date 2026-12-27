using Content.Server.ADT.Discord.Chat;
using Content.Server.Administration.Managers;
using Content.Server.Chat.Managers;
using Content.Server.Database;
using Content.Shared.CCVar;
using Content.Shared.Chat;
using NetCord;
using NetCord.Gateway;
using NetCord.Rest;
using Robust.Server.Player;
using Robust.Shared.Asynchronous;
using Robust.Shared.Configuration;
using Robust.Shared.Network;

namespace Content.Server.Discord.DiscordLink;

public sealed partial class DiscordChatLink : IPostInjectInit
{
    [Dependency] private DiscordLink _discordLink = default!;
    [Dependency] private DiscordChatIdentityManager _identityManager = default!; // ADT-Tweak
    [Dependency] private DiscordChatMentionManager _mentionManager = default!; // ADT-Tweak
    [Dependency] private IConfigurationManager _configurationManager = default!;
    [Dependency] private IChatManager _chatManager = default!;
    [Dependency] private ITaskManager _taskManager = default!;
    [Dependency] private ILogManager _logManager = default!;
    [Dependency] private IAdminManager _adminManager = default!; // ADT-Tweak
    [Dependency] private IPlayerManager _playerManager = default!; // ADT-Tweak

    private ISawmill _sawmill = default!;

    private ulong? _oocChannelId;
    private ulong? _adminChannelId;

    public void Initialize()
    {
        _mentionManager.Initialize(); // ADT-Tweak
        _discordLink.OnMessageReceived += OnMessageReceived;

        #if DEBUG
        _discordLink.RegisterCommandCallback(OnDebugCommandRun, "debug");
        #endif

        _configurationManager.OnValueChanged(CCVars.OocDiscordChannelId, OnOocChannelIdChanged, true);
        _configurationManager.OnValueChanged(CCVars.AdminChatDiscordChannelId, OnAdminChannelIdChanged, true);
    }

    public void Shutdown()
    {
        _mentionManager.Shutdown(); // ADT-Tweak
        _discordLink.OnMessageReceived -= OnMessageReceived;

        _configurationManager.UnsubValueChanged(CCVars.OocDiscordChannelId, OnOocChannelIdChanged);
        _configurationManager.UnsubValueChanged(CCVars.AdminChatDiscordChannelId, OnAdminChannelIdChanged);
    }

    #if DEBUG
    private void OnDebugCommandRun(CommandReceivedEventArgs ev)
    {
        var args = string.Join('\n', ev.Arguments);
        _sawmill.Info($"Provided arguments: \n{args}");
    }
    #endif

    private void OnOocChannelIdChanged(string channelId)
    {
        if (string.IsNullOrEmpty(channelId))
        {
            _oocChannelId = null;
            return;
        }

        _oocChannelId = ulong.Parse(channelId);
    }

    private void OnAdminChannelIdChanged(string channelId)
    {
        if (string.IsNullOrEmpty(channelId))
        {
            _adminChannelId = null;
            return;
        }

        _adminChannelId = ulong.Parse(channelId);
    }

    private async void OnMessageReceived(Message message)
    {
        if (message.Author.IsBot)
            return;

        var isOoc = message.ChannelId == _oocChannelId;
        var isAdmin = message.ChannelId == _adminChannelId;
        if (!isOoc && !isAdmin)
            return;

        var contents = message.Content.ReplaceLineEndings(" ");
        var discordName = message.Author.Username;

        // ADT-Tweak-start
        DiscordChatIdentity? identity;
        try
        {
            identity = await _identityManager.GetIdentityAsync(message.Author.Id);
        }
        catch (Exception e)
        {
            _sawmill.Error($"Failed to resolve Discord chat identity: {e}");
            identity = null;
        }

        _taskManager.RunOnMainThread(() => ForwardMessage(isAdmin, identity, discordName, contents));
    }

    private void ForwardMessage(bool isAdmin, DiscordChatIdentity? identity, string discordName, string contents)
    {
        var sender = identity?.UserName ?? discordName;
        string? title = null;
        var isActiveAdmin = false;

        if (identity != null)
        {
            if (_playerManager.TryGetSessionById(identity.UserId, out var session))
            {
                sender = session.Name;
                var adminData = _adminManager.GetAdminData(session);
                title = adminData?.Title;
                isActiveAdmin = adminData != null;
            }
            else if (identity.IsActiveAdmin)
            {
                isActiveAdmin = true;
                title = _configurationManager.GetCVar(CCVars.AdminUseCustomNamesAdminRank)
                        && identity.CustomTitle != null
                    ? identity.CustomTitle
                    : identity.RankName;
            }
        }

        var useGameIdentity = identity != null && (!isAdmin || isActiveAdmin);
        if (!useGameIdentity)
            sender = discordName;

        if (isAdmin)
            _chatManager.SendHookAdmin(sender, contents, title);
        else
            _chatManager.SendHookOOC(sender, contents, title);
    }
    // ADT-Tweak-end

    public async void SendMessage(string message, string author, ChatChannel channel, NetUserId? authorId = null)
    {
        var channelId = channel switch
        {
            ChatChannel.OOC => _oocChannelId,
            ChatChannel.AdminChat => _adminChannelId,
            _ => throw new InvalidOperationException("Channel not linked to Discord."),
        };

        if (channelId == null)
        {
            // Configuration not set up. Ignore.
            return;
        }

        var allowedMentions = AllowedMentionsProperties.None;
        if (channel == ChatChannel.AdminChat && authorId != null)
        {
            // ADT-Tweak-start
            var identity = await _identityManager.GetIdentityAsync(authorId.Value);
            ulong? discordId = identity != null && ulong.TryParse(identity.DiscordId, out var parsedId)
                ? parsedId
                : null;
            var formatted = _mentionManager.FormatMessage(discordId, message);
            message = formatted.Content;
            allowedMentions = new AllowedMentionsProperties
            {
                Everyone = formatted.Everyone,
                AllowedUsers = formatted.UserIds,
                AllowedRoles = formatted.RoleIds,
            };
            // ADT-Tweak-end
        }
        else
        {
            // @ and < are both problematic for discord due to pinging. / is sanitized solely to kneecap links to murder embeds via blunt force
            message = message.Replace("@", "\\@").Replace("<", "\\<").Replace("/", "\\/");
        }

        try
        {
            await _discordLink.SendMessageAsync(channelId.Value, $"**{channel.GetString()}**: `{author}`: {message}", allowedMentions);
        }
        catch (Exception e)
        {
            _sawmill.Error($"Error while sending Discord message: {e}");
        }
    }

    void IPostInjectInit.PostInject()
    {
        _sawmill = _logManager.GetSawmill("discord.chat");
    }
}
