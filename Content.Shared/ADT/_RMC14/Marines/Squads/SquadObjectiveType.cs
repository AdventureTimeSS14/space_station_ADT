// SPDX-License-Identifier: MIT
// Copyright (c) 2026 RMC-14, https://github.com/RMC-14/RMC-14

using Robust.Shared.Serialization;

namespace Content.Shared._RMC14.Marines.Squads;

[Serializable, NetSerializable]
public enum SquadObjectiveType : byte
{
    Primary = 0,
    Secondary = 1,
}
