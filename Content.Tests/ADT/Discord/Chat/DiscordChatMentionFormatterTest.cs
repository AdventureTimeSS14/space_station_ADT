using Content.Server.ADT.Discord.Chat;
using NUnit.Framework;

namespace Content.Tests.ADT.Discord.Chat;

[TestFixture]
public sealed class DiscordChatMentionFormatterTest
{
    private static DiscordChatMentionSnapshot CreateSnapshot()
    {
        return DiscordChatMentionSnapshot.Create(
            [
                new DiscordChatMentionUser(1, ["dark", "Darkiich"], [100]),
                new DiscordChatMentionUser(2, ["duplicate"], [100]),
                new DiscordChatMentionUser(3, ["duplicate"], [101]),
            ],
            [
                new DiscordChatMentionRole(10, "Moderation Team"),
                new DiscordChatMentionRole(11, "Event"),
            ]);
    }

    [Test]
    public void FormatsUsersAndRolesWithoutCountLimit()
    {
        var result = DiscordChatMentionFormatter.Format(
            "@DARK @Moderation Team @&Event @dark",
            CreateSnapshot(),
            DiscordChatMentionAccess.Mentions);

        Assert.Multiple(() =>
        {
            Assert.That(result.Content, Is.EqualTo("<@1> <@&10> <@&11> <@1>"));
            Assert.That(result.UserIds, Is.EqualTo(new ulong[] { 1 }));
            Assert.That(result.RoleIds, Is.EqualTo(new ulong[] { 10, 11 }));
            Assert.That(result.Everyone, Is.False);
        });
    }

    [Test]
    public void DoesNotResolveAmbiguousNicknamesOrPartialNames()
    {
        var result = DiscordChatMentionFormatter.Format(
            "@duplicate @darkness @dark!",
            CreateSnapshot(),
            DiscordChatMentionAccess.Mentions);

        Assert.Multiple(() =>
        {
            Assert.That(result.Content, Is.EqualTo("\\@duplicate \\@darkness <@1>!"));
            Assert.That(result.UserIds, Is.EqualTo(new ulong[] { 1 }));
        });
    }

    [Test]
    public void BlocksEveryoneAndHereForModeration()
    {
        var result = DiscordChatMentionFormatter.Format(
            "@everyone @here @dark",
            CreateSnapshot(),
            DiscordChatMentionAccess.Mentions);

        Assert.Multiple(() =>
        {
            Assert.That(result.Content, Is.EqualTo("\\@everyone \\@here <@1>"));
            Assert.That(result.Everyone, Is.False);
        });
    }

    [Test]
    public void AllowsEveryoneAndHereForManagement()
    {
        var result = DiscordChatMentionFormatter.Format(
            "@everyone @here @dark",
            CreateSnapshot(),
            DiscordChatMentionAccess.Everyone);

        Assert.Multiple(() =>
        {
            Assert.That(result.Content, Is.EqualTo("@everyone @here <@1>"));
            Assert.That(result.Everyone, Is.True);
        });
    }

    [Test]
    public void EscapesEverythingWithoutLinkedRole()
    {
        var result = DiscordChatMentionFormatter.Format(
            "@dark <@1> <@&10> @everyone https://example.com",
            CreateSnapshot(),
            DiscordChatMentionAccess.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.Content, Is.EqualTo("\\@dark \\<\\@1> \\<\\@&10> \\@everyone https:\\/\\/example.com"));
            Assert.That(result.UserIds, Is.Empty);
            Assert.That(result.RoleIds, Is.Empty);
            Assert.That(result.Everyone, Is.False);
        });
    }

    [Test]
    public void BackslashesCannotBypassMassMentionBlock()
    {
        var result = DiscordChatMentionFormatter.Format(
            @"\\@everyone \@here",
            CreateSnapshot(),
            DiscordChatMentionAccess.Mentions);

        Assert.Multiple(() =>
        {
            Assert.That(result.Content, Is.EqualTo(@"\\\@everyone \@here"));
            Assert.That(result.Everyone, Is.False);
        });
    }

    [Test]
    public void EveryoneRoleCannotBypassMassMentionBlock()
    {
        var snapshot = DiscordChatMentionSnapshot.Create(
            [new DiscordChatMentionUser(1, ["dark"], [100])],
            [new DiscordChatMentionRole(999, "renamed")],
            everyoneRoleId: 999);

        var result = DiscordChatMentionFormatter.Format(
            "@&renamed @everyone",
            snapshot,
            DiscordChatMentionAccess.Mentions);

        Assert.Multiple(() =>
        {
            Assert.That(result.Content, Is.EqualTo("\\@&renamed \\@everyone"));
            Assert.That(result.RoleIds, Is.Empty);
            Assert.That(result.Everyone, Is.False);
        });
    }

    [Test]
    public void ExplicitRoleSyntaxResolvesNameCollision()
    {
        var snapshot = DiscordChatMentionSnapshot.Create(
            [new DiscordChatMentionUser(1, ["Event"], [100])],
            [new DiscordChatMentionRole(10, "Event")]);

        var result = DiscordChatMentionFormatter.Format(
            "@Event @&Event",
            snapshot,
            DiscordChatMentionAccess.Mentions);

        Assert.Multiple(() =>
        {
            Assert.That(result.Content, Is.EqualTo("\\@Event <@&10>"));
            Assert.That(result.UserIds, Is.Empty);
            Assert.That(result.RoleIds, Is.EqualTo(new ulong[] { 10 }));
        });
    }
}
