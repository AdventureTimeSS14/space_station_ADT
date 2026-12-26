namespace Content.Server.ADT.Discord.Bans.PayloadGenerators;

public sealed class PostServerBanPayloadGenerator : BanPayloadGenerator
{
    protected override int Color => 0x00008B;

    protected override string GetUsername(BanInfo info)
    {
        return Loc.GetString("discord-ban-server-ban-username-post");
    }

    protected override string GetHeader(BanInfo info)
    {
        return Loc.GetString("discord-ban-server-post-ban-header", ("banId", info.BanId));
    }
}
