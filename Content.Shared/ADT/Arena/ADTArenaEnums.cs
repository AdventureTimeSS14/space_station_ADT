using Content.Shared.Actions;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Arena;

[Serializable, NetSerializable]
public enum ADTArenaTeam : byte
{
    Blue,
    Red,
    Green,
    Yellow,
}

public static class ADTArenaTeams
{
    public static readonly ADTArenaTeam[] All =
    {
        ADTArenaTeam.Blue,
        ADTArenaTeam.Red,
        ADTArenaTeam.Green,
        ADTArenaTeam.Yellow,
    };

    public static readonly ADTArenaTeam[] Sides =
    {
        ADTArenaTeam.Blue,
        ADTArenaTeam.Red,
    };

    public static ADTArenaTeam Side(ADTArenaTeam team)
    {
        return team is ADTArenaTeam.Blue or ADTArenaTeam.Yellow ? ADTArenaTeam.Blue : ADTArenaTeam.Red;
    }

    public static ADTArenaTeam Opposite(ADTArenaTeam team)
    {
        return Side(team) == ADTArenaTeam.Blue ? ADTArenaTeam.Red : ADTArenaTeam.Blue;
    }

    public static Color GetColor(ADTArenaTeam team)
    {
        return team switch
        {
            ADTArenaTeam.Blue => Color.FromHex("#5b9be6"),
            ADTArenaTeam.Red => Color.FromHex("#e8665b"),
            ADTArenaTeam.Green => Color.FromHex("#62c46a"),
            _ => Color.FromHex("#f0c94a"),
        };
    }

    public static string Name(ADTArenaTeam team)
    {
        return Loc.GetString($"adt-arena-team-{team.ToString().ToLowerInvariant()}");
    }

    public static string SideName(ADTArenaTeam side)
    {
        return Loc.GetString($"adt-arena-side-{side.ToString().ToLowerInvariant()}");
    }
}

[Serializable, NetSerializable]
public enum ADTArenaTvScreen : byte
{
    Off,
    NoSignal,
    Menu,
    Live,
}

[Serializable, NetSerializable]
public enum ADTArenaTvVisuals : byte
{
    Screen,
}

[Serializable, NetSerializable]
public enum ADTArenaTvUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public enum ADTArenaConsoleVisuals : byte
{
    Disc,
}

public sealed partial class ADTArenaExitActionEvent : InstantActionEvent;
