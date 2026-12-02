// SPDX-License-Identifier: MIT
// Copyright (c) 2026 RMC-14, https://github.com/RMC-14/RMC-14

using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared.ADT.Emoting;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
[Access(typeof(HandEmotesSystem))]
public sealed partial class HandEmotesComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool Active;

    [DataField, AutoNetworkedField]
    public EntityUid? Target;

    [DataField, AutoNetworkedField]
    public EntityUid? SpawnedEffect;

    [DataField, AutoNetworkedField]
    public ADTHandEmoteState State = ADTHandEmoteState.Fistbump;

    [DataField, AutoNetworkedField]
    public SoundSpecifier? FistBumpSound = new SoundPathSpecifier("/Audio/ADT/Effects/Emotes/thud.ogg")
    {
        Params = AudioParams.Default.WithVariation(0.5f),
    };

    [DataField, AutoNetworkedField]
    public EntProtoId FistBumpEffect = "ADTEffectFistbump";

    [DataField, AutoNetworkedField]
    public SoundSpecifier? HighFiveSound = new SoundPathSpecifier("/Audio/Items/snap.ogg")
    {
        Params = AudioParams.Default.WithVariation(0.1f),
    };

    [DataField, AutoNetworkedField]
    public EntProtoId HighFiveEffect = "ADTEffectHighfive";

    [DataField, AutoNetworkedField]
    public SoundSpecifier? HugSound = new SoundPathSpecifier("/Audio/Effects/thudswoosh.ogg")
    {
        Params = AudioParams.Default.WithVariation(0.5f),
    };

    [DataField, AutoNetworkedField]
    public EntProtoId HugEffect = "ADTEffectHug";

    [DataField, AutoNetworkedField]
    public SoundSpecifier? HandshakeSound = new SoundPathSpecifier("/Audio/Effects/thudswoosh.ogg")
    {
        Params = AudioParams.Default.WithVariation(0.4f),
    };

    [DataField, AutoNetworkedField]
    public EntProtoId HandshakeEffect = "ADTEffectHandshake";

    [DataField, AutoNetworkedField]
    public TimeSpan LeftHangingDelay = TimeSpan.FromSeconds(10);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoNetworkedField, AutoPausedField]
    public TimeSpan LeaveHangingAt;
}

[RegisterComponent]
[Access(typeof(HandEmotesSystem))]
public sealed partial class ADTActiveHandEmoteComponent : Component;

[Serializable, NetSerializable]
public enum ADTHandEmoteState : byte
{
    Fistbump = 0,
    Highfive = 1,
    Hug = 2,
    Handshake = 3,
}
