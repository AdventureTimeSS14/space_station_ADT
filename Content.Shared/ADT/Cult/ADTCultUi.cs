using Content.Shared.Eui;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Utility;

namespace Content.Shared.ADT.Cult;

[Serializable, NetSerializable]
public enum ADTCultRadialUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public enum ADTCultAltarUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public sealed class ADTCultRadialOption
{
    public string Id;
    public string Text;
    public SpriteSpecifier Icon;
    public List<ADTCultRadialOption>? Children;

    public ADTCultRadialOption(string id, string text, SpriteSpecifier icon, List<ADTCultRadialOption>? children = null)
    {
        Id = id;
        Text = text;
        Icon = icon;
        Children = children;
    }
}

[Serializable, NetSerializable]
public sealed class ADTCultRadialState : BoundUserInterfaceState
{
    public List<ADTCultRadialOption> Options;

    public ADTCultRadialState(List<ADTCultRadialOption> options)
    {
        Options = options;
    }
}

[Serializable, NetSerializable]
public sealed class ADTCultRadialSelectMessage : BoundUserInterfaceMessage
{
    public string Id;

    public ADTCultRadialSelectMessage(string id)
    {
        Id = id;
    }
}

[Serializable, NetSerializable]
public sealed class ADTCultAltarRiteEntry
{
    public ProtoId<ADTCultRitePrototype> Rite;
    public int Favor;
    public int Piety;
    public int Power;
    public bool Available;

    public ADTCultAltarRiteEntry(ProtoId<ADTCultRitePrototype> rite, int favor, int piety, int power, bool available)
    {
        Rite = rite;
        Favor = favor;
        Piety = piety;
        Power = power;
        Available = available;
    }
}

[Serializable, NetSerializable]
public sealed class ADTCultAltarState : BoundUserInterfaceState
{
    public bool ChoosingSect;
    public bool CanChooseSect;
    public bool Talisman;
    public bool Busy;
    public float Favor;
    public float MaxFavor;
    public float Piety;
    public float PassiveGain;
    public int Members;
    public Dictionary<ProtoId<ADTCultAspectPrototype>, int> Aspects = new();
    public List<ADTCultAltarRiteEntry> Rites = new();
    public List<ADTCultTech> Techs = new();
}

[Serializable, NetSerializable]
public sealed class ADTCultAltarSectMessage : BoundUserInterfaceMessage
{
    public ProtoId<ADTCultSectPrototype> Sect;
    public List<ProtoId<ADTCultAspectPrototype>> Custom;

    public ADTCultAltarSectMessage(ProtoId<ADTCultSectPrototype> sect, List<ProtoId<ADTCultAspectPrototype>> custom)
    {
        Sect = sect;
        Custom = custom;
    }
}

[Serializable, NetSerializable]
public sealed class ADTCultAltarRiteMessage : BoundUserInterfaceMessage
{
    public ProtoId<ADTCultRitePrototype> Rite;

    public ADTCultAltarRiteMessage(ProtoId<ADTCultRitePrototype> rite)
    {
        Rite = rite;
    }
}

[Serializable, NetSerializable]
public sealed class ADTCultChoiceEuiState : EuiStateBase
{
    public string Title;
    public string Text;

    public ADTCultChoiceEuiState(string title, string text)
    {
        Title = title;
        Text = text;
    }
}

[Serializable, NetSerializable]
public sealed class ADTCultChoiceEuiMessage : EuiMessageBase
{
    public bool Accepted;

    public ADTCultChoiceEuiMessage(bool accepted)
    {
        Accepted = accepted;
    }
}

[Serializable, NetSerializable]
public sealed class ADTCultPlaceBuildingEvent(NetCoordinates coordinates) : EntityEventArgs
{
    public readonly NetCoordinates Coordinates = coordinates;
}
