// SPDX-FileCopyrightText: 2026 ultradyper <ultradyper@users.noreply.github.com>
//
// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using Content.Shared.Chemistry.Reagent;
using JetBrains.Annotations;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Addiction.Sources;

/// <summary>
/// Правило «этот реаген кормит эту зависимость».
/// </summary>
[ImplicitDataDefinitionForInheritors, UsedImplicitly(ImplicitUseTargetFlags.WithInheritors)]
public abstract partial class AddictionSource
{
    [DataField]
    public float GainMultiplier = 1f;

    public abstract int Specificity { get; }

    public abstract bool Matches(ReagentId reagent, ReagentPrototype? proto);
}

public static class AddictionSpecificity
{
    public const int Parent = 0;
    public const int Group = 1;
    public const int Reagent = 2;
}

public sealed partial class AddictionReagentSource : AddictionSource
{
    [DataField(required: true)]
    public ProtoId<ReagentPrototype> Reagent;

    public override int Specificity => AddictionSpecificity.Reagent;

    public override bool Matches(ReagentId reagent, ReagentPrototype? proto)
        => reagent.Prototype == Reagent.Id;
}

/// <summary>
/// Все реагенты группы ReagentPrototype.Group, например Narcotics.
/// </summary>
public sealed partial class AddictionReagentGroupSource : AddictionSource
{
    [DataField(required: true)]
    public string Group = string.Empty;

    public override int Specificity => AddictionSpecificity.Group;

    public override bool Matches(ReagentId reagent, ReagentPrototype? proto)
        => proto != null && proto.Group == Group;
}

/// <summary>
/// Все наследники реагента-родителя, например BaseAlcohol.
/// </summary>
public sealed partial class AddictionReagentParentSource : AddictionSource
{
    [DataField(required: true)]
    public string Parent = string.Empty;

    public override int Specificity => AddictionSpecificity.Parent;

    public override bool Matches(ReagentId reagent, ReagentPrototype? proto)
        => proto?.Parents != null && proto.Parents.Contains(Parent);
}
