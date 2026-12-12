// SPDX-FileCopyrightText: 2021-2026 Corvax
// SPDX-FileCopyrightText: 2024-2026 Wega Team
// SPDX-FileCopyrightText: 2026 Adventure Time SS14 contributors
//
// SPDX-License-Identifier: GPL-3.0-only
//
// Ported from Wega (https://github.com/wega-team/ss14-wega).
// Modified by Adventure Time SS14 in 2026

using Content.Shared.DoAfter;
using Content.Shared.FixedPoint;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Vampire;

[Serializable, NetSerializable]
public sealed partial class VampireBiteDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public sealed partial class SoulAnchorDoAfterEvent : SimpleDoAfterEvent
{
    [DataField]
    public NetEntity? Effect;

    public FixedPoint2 BloodCost;
    public EntProtoId Beacon;

    public SoulAnchorDoAfterEvent(FixedPoint2 cost, EntProtoId beacon)
    {
        BloodCost = cost;
        Beacon = beacon;
    }
}

[Serializable, NetSerializable]
public sealed partial class EnthrallDoAfterEvent : SimpleDoAfterEvent
{
    [DataField]
    public NetEntity? Effect;

    public FixedPoint2 BloodCost;

    public EnthrallDoAfterEvent(FixedPoint2 cost)
    {
        BloodCost = cost;
    }
}

[Serializable, NetSerializable]
public sealed partial class VampireDevourDoAfterEvent : SimpleDoAfterEvent
{
    [DataField]
    public NetEntity? Effect;

    public BestiaOrganType Organ;
    public FixedPoint2 BloodCost;

    public VampireDevourDoAfterEvent(BestiaOrganType organ, FixedPoint2 cost)
    {
        Organ = organ;
        BloodCost = cost;
    }
}

[Serializable, NetSerializable]
public sealed partial class VampireHypnotiseDoAfterEvent : SimpleDoAfterEvent
{
    [DataField]
    public NetEntity? Effect;

    public FixedPoint2 BloodCost;
    public TimeSpan SleepTime;
    public EntProtoId SleepStatusEffect;

    public VampireHypnotiseDoAfterEvent(FixedPoint2 cost, TimeSpan sleepTime, EntProtoId sleepStatusEffect)
    {
        BloodCost = cost;
        SleepTime = sleepTime;
        SleepStatusEffect = sleepStatusEffect;
    }
}
