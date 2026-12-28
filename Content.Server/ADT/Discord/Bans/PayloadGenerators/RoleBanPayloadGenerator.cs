namespace Content.Server.ADT.Discord.Bans.PayloadGenerators;

public sealed class RoleBanPayloadGenerator : BanPayloadGenerator
{
    protected override int Color => 0xffa500;

    protected override string GetUsername(BanInfo info)
    {
        return Loc.GetString("discord-ban-role-ban-username");
    }

    protected override string GetHeader(BanInfo info)
    {
        return Loc.GetString("discord-ban-role-ban-header", ("banId", info.BanId));
    }
}
