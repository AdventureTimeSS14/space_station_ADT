using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Content.Server.Discord.DiscordLink;
using Content.Shared.ADT.CCVar;
using Content.Shared.CCVar;
using NetCord;
using Robust.Shared.Configuration;
using Robust.Shared.Utility;

namespace Content.Server.ADT.Discord.Chat;

public sealed partial class DiscordChatMentionManager
{
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromMinutes(5);

    [Dependency] private DiscordLink _discordLink = default!;
    [Dependency] private IConfigurationManager _configuration = default!;
    [Dependency] private ILogManager _logManager = default!;

    private readonly CancellationTokenSource _shutdown = new();
    private readonly object _cacheLock = new();
    private readonly Dictionary<ulong, DiscordChatMentionUser> _users = [];
    private readonly Dictionary<ulong, DiscordChatMentionRole> _roles = [];

    private volatile DiscordChatMentionSnapshot _snapshot = DiscordChatMentionSnapshot.Empty;
    private volatile RoleSettings _roleSettings = new(0, 0, 0, 0);
    private ISawmill _sawmill = default!;
    private int _refreshRunning;

    public void Initialize()
    {
        _sawmill = _logManager.GetSawmill("discord.chat.mentions");
        UpdateRoleSettings();

        _discordLink.OnReady += OnReady;
        _discordLink.OnGuildUserChanged += OnGuildUserChanged;
        _discordLink.OnGuildUserRemoved += OnGuildUserRemoved;
        _configuration.OnValueChanged(ADTCCVars.DiscordAChatModerationRoleId, OnRoleSettingsChanged);
        _configuration.OnValueChanged(ADTCCVars.DiscordAChatEventRoleId, OnRoleSettingsChanged);
        _configuration.OnValueChanged(ADTCCVars.DiscordAChatManagementRoleId, OnRoleSettingsChanged);

        _ = RefreshAsync(_shutdown.Token);
        _ = RefreshLoopAsync(_shutdown.Token);
    }

    public void Shutdown()
    {
        _discordLink.OnReady -= OnReady;
        _discordLink.OnGuildUserChanged -= OnGuildUserChanged;
        _discordLink.OnGuildUserRemoved -= OnGuildUserRemoved;
        _configuration.UnsubValueChanged(ADTCCVars.DiscordAChatModerationRoleId, OnRoleSettingsChanged);
        _configuration.UnsubValueChanged(ADTCCVars.DiscordAChatEventRoleId, OnRoleSettingsChanged);
        _configuration.UnsubValueChanged(ADTCCVars.DiscordAChatManagementRoleId, OnRoleSettingsChanged);
        _shutdown.Cancel();
    }

    public DiscordChatMentionMessage FormatMessage(ulong? discordId, string message)
    {
        return DiscordChatMentionFormatter.Format(message, _snapshot, GetAccess(discordId));
    }

    private DiscordChatMentionAccess GetAccess(ulong? discordId)
    {
        if (discordId == null || !_snapshot.Users.TryGetValue(discordId.Value, out var user))
            return DiscordChatMentionAccess.None;

        var settings = _roleSettings;
        if (user.RoleIds.Contains(settings.ManagementRoleId))
            return DiscordChatMentionAccess.Everyone;

        if (user.RoleIds.Contains(settings.ModerationRoleId) || user.RoleIds.Contains(settings.EventRoleId))
            return DiscordChatMentionAccess.Mentions;

        return DiscordChatMentionAccess.None;
    }

    private void OnReady()
    {
        _ = RefreshAsync(_shutdown.Token);
    }

    private void OnRoleSettingsChanged(string value)
    {
        UpdateRoleSettings();
        _ = RefreshAsync(_shutdown.Token);
    }

    private void UpdateRoleSettings()
    {
        _roleSettings = new RoleSettings(
            ParseRoleId(_configuration.GetCVar(ADTCCVars.DiscordAChatModerationRoleId)),
            ParseRoleId(_configuration.GetCVar(ADTCCVars.DiscordAChatEventRoleId)),
            ParseRoleId(_configuration.GetCVar(ADTCCVars.DiscordAChatManagementRoleId)),
            ParseRoleId(_configuration.GetCVar(CCVars.DiscordGuildId)));
    }

    private static ulong ParseRoleId(string value)
    {
        return ulong.TryParse(value, out var roleId) ? roleId : 0;
    }

    private void OnGuildUserChanged(GuildUser user)
    {
        var cachedUser = CreateUser(user, GetAllowedRoleIds(_roleSettings));
        lock (_cacheLock)
        {
            if (cachedUser == null)
                _users.Remove(user.Id);
            else
                _users[user.Id] = cachedUser;

            RebuildSnapshot();
        }
    }

    private void OnGuildUserRemoved(ulong guildId, ulong userId)
    {
        lock (_cacheLock)
        {
            if (_users.Remove(userId))
                RebuildSnapshot();
        }
    }

    private async Task RefreshLoopAsync(CancellationToken cancel)
    {
        using var timer = new PeriodicTimer(RefreshInterval);

        try
        {
            while (await timer.WaitForNextTickAsync(cancel))
                await RefreshAsync(cancel);
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested)
        {
        }
    }

    private async Task RefreshAsync(CancellationToken cancel)
    {
        if (Interlocked.Exchange(ref _refreshRunning, 1) == 1)
            return;

        try
        {
            var roles = await _discordLink.GetGuildRolesAsync(cancel);
            if (roles == null)
                return;

            var allowedRoleIds = GetAllowedRoleIds(_roleSettings);
            var users = new Dictionary<ulong, DiscordChatMentionUser>();
            await foreach (var user in _discordLink.GetGuildUsersAsync().WithCancellation(cancel))
            {
                var cachedUser = CreateUser(user, allowedRoleIds);
                if (cachedUser != null)
                    users[user.Id] = cachedUser;
            }

            lock (_cacheLock)
            {
                _users.Clear();
                _roles.Clear();
                foreach (var user in users)
                    _users.Add(user.Key, user.Value);
                foreach (var role in roles)
                    _roles[role.Id] = new DiscordChatMentionRole(role.Id, role.Name);

                RebuildSnapshot();
            }

            _sawmill.Info($"Loaded {users.Count} AChat mention users and {roles.Count} roles.");
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested)
        {
        }
        catch (Exception e)
        {
            _sawmill.Error($"Failed to refresh AChat mentions: {e}");
        }
        finally
        {
            Interlocked.Exchange(ref _refreshRunning, 0);
        }
    }

    private void RebuildSnapshot()
    {
        _snapshot = DiscordChatMentionSnapshot.Create(_users.Values, _roles.Values, _roleSettings.EveryoneRoleId);
    }

    private static DiscordChatMentionUser? CreateUser(GuildUser user, HashSet<ulong> allowedRoleIds)
    {
        if (!user.RoleIds.Any(allowedRoleIds.Contains))
            return null;

        string[] names = [user.Username, user.GlobalName ?? string.Empty, user.Nickname ?? string.Empty];
        return new DiscordChatMentionUser(user.Id, names, user.RoleIds.ToArray());
    }

    private static HashSet<ulong> GetAllowedRoleIds(RoleSettings settings)
    {
        return new HashSet<ulong>(new[]
        {
            settings.ModerationRoleId,
            settings.EventRoleId,
            settings.ManagementRoleId,
        }.Where(roleId => roleId != 0));
    }

    private sealed record RoleSettings(
        ulong ModerationRoleId,
        ulong EventRoleId,
        ulong ManagementRoleId,
        ulong EveryoneRoleId);
}
