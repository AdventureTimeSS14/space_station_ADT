namespace Content.Server.ADT.Discord.Bans.PayloadGenerators;

public sealed class ServerBanPayloadGenerator : BanPayloadGenerator
{
    protected override int Color => 0xff0000;

    protected override string GetUsername(BanInfo info)
    {
        return Loc.GetString("discord-ban-server-ban-username");
    }

    protected override string GetHeader(BanInfo info)
    {
        return Loc.GetString("discord-ban-server-ban-header", ("banId", info.BanId));
    }
}
