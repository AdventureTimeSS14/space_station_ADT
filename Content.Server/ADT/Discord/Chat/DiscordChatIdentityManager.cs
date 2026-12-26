using System;
using System.Collections.Immutable;
using System.Threading;
using System.Threading.Tasks;
using Content.Server.Administration;
using Content.Server.Administration.Managers;
using Content.Server.Database;
using Robust.Shared.Network;
using Robust.Shared.Utility;

namespace Content.Server.ADT.Discord.Chat;

public sealed class DiscordChatIdentityManager
{
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromMinutes(5);

    [Dependency] private IServerDbManager _db = default!;
    [Dependency] private IAdminManager _adminManager = default!;
    [Dependency] private ILogManager _logManager = default!;

    private readonly CancellationTokenSource _shutdown = new();
    private volatile ImmutableDictionary<ulong, DiscordChatIdentity> _identities =
        ImmutableDictionary<ulong, DiscordChatIdentity>.Empty;
    private volatile ImmutableDictionary<NetUserId, DiscordChatIdentity> _identitiesByUserId =
        ImmutableDictionary<NetUserId, DiscordChatIdentity>.Empty;
    private Task _initialLoad = Task.CompletedTask;
    private ISawmill _sawmill = default!;
    private int _refreshRunning;

    public void Initialize()
    {
        _sawmill = _logManager.GetSawmill("discord.chat.identity");
        _initialLoad = RefreshAsync(_shutdown.Token);
        _adminManager.OnPermsChanged += OnAdminPermsChanged;
        _ = RefreshLoopAsync(_shutdown.Token);
    }

    public void Shutdown()
    {
        _adminManager.OnPermsChanged -= OnAdminPermsChanged;
        _shutdown.Cancel();
    }

    public async Task<DiscordChatIdentity?> GetIdentityAsync(ulong discordId)
    {
        if (_identities.TryGetValue(discordId, out var identity))
            return identity;

        await _initialLoad;
        return _identities.GetValueOrDefault(discordId);
    }

    public Task<DiscordChatIdentity?> GetCurrentIdentityAsync(ulong discordId)
    {
        return _db.GetDiscordChatIdentityAsync(discordId.ToString(), _shutdown.Token);
    }

    public async Task<DiscordChatIdentity?> GetIdentityAsync(NetUserId userId)
    {
        if (_identitiesByUserId.TryGetValue(userId, out var identity))
            return identity;

        await _initialLoad;
        return _identitiesByUserId.GetValueOrDefault(userId);
    }

    private void OnAdminPermsChanged(AdminPermsChangedEventArgs args)
    {
        _ = RefreshAsync(_shutdown.Token);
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
            var identities = await _db.GetDiscordChatIdentitiesAsync(cancel);
            var updated = ImmutableDictionary.CreateBuilder<ulong, DiscordChatIdentity>();
            var updatedByUserId = ImmutableDictionary.CreateBuilder<NetUserId, DiscordChatIdentity>();

            foreach (var identity in identities)
            {
                updatedByUserId[identity.UserId] = identity;
                if (ulong.TryParse(identity.DiscordId, out var discordId))
                    updated[discordId] = identity;
            }

            _identitiesByUserId = updatedByUserId.ToImmutable();
            _identities = updated.ToImmutable();
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested)
        {
        }
        catch (Exception e)
        {
            _sawmill.Error($"Failed to refresh Discord chat identities: {e}");
        }
        finally
        {
            Interlocked.Exchange(ref _refreshRunning, 0);
        }
    }
}
