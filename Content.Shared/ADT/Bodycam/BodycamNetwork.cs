using System.Numerics;
using Content.Shared.DeviceNetwork;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Bodycam;

public static class BodycamNetwork
{
    public static readonly ProtoId<DeviceFrequencyPrototype> Subnet = "ADTSurveillanceCameraSecurityWireless";
}

[Serializable, NetSerializable]
public readonly record struct BodycamContact(NetEntity Camera, string Address, Vector2? Position);

[Serializable, NetSerializable]
public sealed class BodycamContactsMessage(int revision, List<BodycamContact> contacts) : BoundUserInterfaceMessage
{
    public int Revision { get; } = revision;
    public List<BodycamContact> Contacts { get; } = contacts;
}
