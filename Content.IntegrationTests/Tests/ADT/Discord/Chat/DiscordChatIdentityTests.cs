using System.Linq;
using System.Net;
using Content.IntegrationTests.Fixtures;
using Content.Server.Database;
using Content.Shared.Administration;
using Content.Shared.Preferences;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Robust.Shared.Configuration;
using Robust.Shared.Log;
using Robust.Shared.Network;
using Robust.Shared.Serialization.Manager;
using Robust.UnitTesting;

namespace Content.IntegrationTests.Tests.ADT.Discord.Chat;

[TestFixture]
public sealed class DiscordChatIdentityTests : GameTest
{
    [Test]
    public async Task TestEffectiveAdminFlags()
    {
        var pair = Pair;
        var server = pair.Server;
        var cfg = server.ResolveDependency<IConfigurationManager>();
        var serialization = server.ResolveDependency<ISerializationManager>();
        var opsLog = server.ResolveDependency<ILogManager>().GetSawmill("db.ops");
        using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var builder = new DbContextOptionsBuilder<SqliteServerDbContext>();
        builder.UseSqlite(connection);
        var db = new ServerDbSqlite(() => builder.Options, true, cfg, true, opsLog, serialization, false);
        var userId = new NetUserId(Guid.NewGuid());
        await db.InitPrefsAsync(userId, new HumanoidCharacterProfile());

        var rank = new AdminRank
        {
            Name = "Curator",
            Flags =
            [
                new AdminRankFlag { Flag = "ADMINHELP" },
                new AdminRankFlag { Flag = "BAN" },
            ],
        };
        await db.AddAdminRankAsync(rank, default);
        await db.AddAdminAsync(new Admin
        {
            UserId = userId.UserId,
            AdminRankId = rank.Id,
            Title = "Curator title",
            Flags =
            [
                new AdminFlag { Flag = "FUN" },
                new AdminFlag { Flag = "BAN", Negative = true },
            ],
        }, default);

        await using (var context = new SqliteServerDbContext(builder.Options))
        {
            context.Player.Add(new Player
            {
                UserId = userId.UserId,
                FirstSeenTime = DateTime.UtcNow,
                LastSeenUserName = "TestAdmin",
                LastSeenTime = DateTime.UtcNow,
                LastSeenAddress = IPAddress.Loopback,
            });
            context.DiscordUser.Add(new DiscordUser
            {
                UserId = userId.UserId,
                DiscordId = "123456789",
            });
            await context.SaveChangesAsync();
        }

        var identity = (await db.GetDiscordChatIdentitiesAsync(default)).Single();
        Assert.Multiple(() =>
        {
            Assert.That(identity.UserId, Is.EqualTo(userId));
            Assert.That(identity.IsActiveAdmin, Is.True);
            Assert.That(identity.AdminFlags, Is.EqualTo(AdminFlags.Adminhelp | AdminFlags.Fun));
            Assert.That(identity.CustomTitle, Is.EqualTo("Curator title"));
            Assert.That(identity.RankName, Is.EqualTo("Curator"));
        });

        await db.UpdateAdminDeadminnedAsync(userId, true, default);
        identity = (await db.GetDiscordChatIdentitiesAsync(default)).Single();
        Assert.That(identity.IsActiveAdmin, Is.False);

        var currentIdentity = await db.GetDiscordChatIdentityAsync("123456789", default);
        Assert.That(currentIdentity?.IsActiveAdmin, Is.False);
        Assert.That(await db.GetDiscordChatIdentityAsync("000000000", default), Is.Null);
    }
}
