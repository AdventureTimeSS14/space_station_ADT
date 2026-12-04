// SPDX-License-Identifier: MIT
// Copyright (c) 2026 RMC-14, https://github.com/RMC-14/RMC-14

using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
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
    public ProtoId<HandEmotePrototype>? Emote;

    [DataField, AutoNetworkedField]
    public TimeSpan LeftHangingDelay = TimeSpan.FromSeconds(10);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoNetworkedField, AutoPausedField]
    public TimeSpan LeaveHangingAt;
}

[RegisterComponent]
[Access(typeof(HandEmotesSystem))]
public sealed partial class ADTActiveHandEmoteComponent : Component;
