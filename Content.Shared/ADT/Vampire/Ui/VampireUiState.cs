// SPDX-FileCopyrightText: 2021-2026 Corvax
// SPDX-FileCopyrightText: 2024-2026 Wega Team
// SPDX-FileCopyrightText: 2026 Adventure Time SS14 contributors
//
// SPDX-License-Identifier: GPL-3.0-only
//
// Ported from Wega (https://github.com/wega-team/ss14-wega).
// Modified by Adventure Time SS14 in 2026

using Content.Shared.ADT.Vampire.Prototypes;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Vampire;

[Serializable, NetSerializable]
public enum VampireUiKey : byte
{
    ClassSelection,
    Trophies,
    Devour
}

[Serializable, NetSerializable]
public sealed class VampireClassSelectedMessage(ProtoId<VampireClassPrototype> selectedClass) : BoundUserInterfaceMessage
{
    public ProtoId<VampireClassPrototype> SelectedClass = selectedClass;
}

[Serializable, NetSerializable]
public sealed class VampireDevourOrganSelectedMessage(BestiaOrganType organ) : BoundUserInterfaceMessage
{
    public BestiaOrganType Organ = organ;
}

[Serializable, NetSerializable]
public sealed class VampireDevourBoundUserInterfaceState(HashSet<BestiaOrganType> available) : BoundUserInterfaceState
{
    public HashSet<BestiaOrganType> Available = available;
}

[Serializable, NetSerializable]
public sealed class TrophiesBoundUserInterfaceState(
    List<OrganDisplayInfo> organs,
    List<PassiveBonusInfo> passiveBonuses,
    List<AbilityDisplayInfo> abilities) : BoundUserInterfaceState
{
    public List<OrganDisplayInfo> Organs = organs;
    public List<PassiveBonusInfo> PassiveBonuses = passiveBonuses;
    public List<AbilityDisplayInfo> Abilities = abilities;
}

[Serializable, NetSerializable]
public sealed partial class OrganDisplayInfo
{
    public BestiaOrganType Type { get; set; }
    public EntProtoId? Icon { get; set; }
    public int Count { get; set; }
    public int MaxCount { get; set; }
    public Color CountColor { get; set; } = Color.White;
}

[Serializable, NetSerializable]
public sealed partial class PassiveBonusInfo
{
    public string Text { get; set; } = "";
    public Color? Color { get; set; }
    public bool IsMaxed { get; set; }
}

[Serializable, NetSerializable]
public sealed partial class AbilityDisplayInfo
{
    public string ActionPrototype { get; set; } = "";
    public string Name { get; set; } = "";
    public List<OrganBonusDetail> Bonuses { get; set; } = new();
}

[Serializable, NetSerializable]
public sealed partial class OrganBonusDetail
{
    public string Description { get; set; } = "";
    public bool IsMaxed { get; set; }
}
