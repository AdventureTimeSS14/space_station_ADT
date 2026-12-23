namespace Content.Server.ADT.Discord.Bans.PayloadGenerators;

public sealed class DepartmentBanPayloadGenerator : BanPayloadGenerator
{
    protected override int Color => 0xffea00;

    protected override string GetUsername(BanInfo info)
    {
        return Loc.GetString("discord-ban-department-ban-username");
    }

    protected override string GetHeader(BanInfo info)
    {
        return Loc.GetString("discord-ban-department-ban-header", ("banId", info.BanId));
    }
}
