namespace Content.Server.ADT.Discord.Bans.PayloadGenerators;

public sealed class PanelBanPayloadGenerator : BanPayloadGenerator
{
    protected override int Color => 0x9828c9;

    protected override string GetUsername(BanInfo info)
    {
        return Loc.GetString(info.Roles.Count > 0
            ? "discord-ban-panel-role-ban-username"
            : "discord-ban-panel-ban-username");
    }

    protected override string GetHeader(BanInfo info)
    {
        return Loc.GetString(info.Roles.Count > 0
            ? "discord-ban-panel-role-ban-header"
            : "discord-ban-panel-ban-header", ("banId", info.BanId));
    }
}
