// SPDX-FileCopyrightText: 2025 Aviu00 <aviu00@protonmail.com>
// SPDX-FileCopyrightText: 2025 GoobBot <uristmchands@proton.me>
//
// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Bed.Sleep;
using Content.Shared.Eye.Blinding.Systems;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.MartialArts;

[Serializable, NetSerializable, ImplicitDataDefinitionForInheritors]
public abstract partial class BaseNinjutsuEvent : EntityEventArgs
{
    [DataField]
    public virtual SoundSpecifier Sound { get; set; } = new SoundPathSpecifier("/Audio/Weapons/genhit3.ogg");
}

public sealed partial class NinjutsuTakedownPerformedEvent : BaseNinjutsuEvent
{
    [DataField]
    public float BackstabMultiplier = 2.5f;
}

public sealed partial class BiteTheDustPerformedEvent : BaseNinjutsuEvent;

public sealed partial class ThrowOverShoulderPerformedEvent : BaseNinjutsuEvent;

public sealed partial class NinjutsuSleeperHoldPerformedEvent : BaseNinjutsuEvent
{
    [DataField]
    public EntProtoId SleepEffect = SleepingSystem.StatusEffectForcedSleeping;

    [DataField]
    public TimeSpan SleepTime = TimeSpan.FromSeconds(7);

    [DataField]
    public EntProtoId BlindnessEffect = BlindnessSystem.BlindingStatusEffect;

    [DataField]
    public TimeSpan BlindnessTime = TimeSpan.FromSeconds(3);
}

public sealed partial class NinjutsuYinYangPerformedEvent : BaseNinjutsuEvent
{
    [DataField]
    public EntProtoId MuteEffect = "StatusEffectMuted";

    [DataField]
    public TimeSpan EffectTime = TimeSpan.FromSeconds(15);
}
