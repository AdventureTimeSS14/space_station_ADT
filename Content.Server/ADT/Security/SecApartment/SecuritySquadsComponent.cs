// SPDX-FileCopyrightText: 2024-2026 Wega Team
// SPDX-FileCopyrightText: 2026 Adventure Time SS14 contributors
//
// SPDX-License-Identifier: GPL-3.0-only
//
// Ported from Wega (https://github.com/wega-team/ss14-wega).
// Modified by Adventure Time SS14 in 2026

using Content.Shared.ADT.Security.SecApartment;
using Content.Shared.Roles;
using Content.Shared.StatusIcon;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Security.SecApartment;

[RegisterComponent]
public sealed partial class SecuritySquadsComponent : Component
{
    [DataField]
    public ProtoId<DepartmentPrototype> Department = "Security";

    [DataField]
    public List<ProtoId<SecurityIconPrototype>> NumberIcons = new()
    {
        "ADTSecuritySquadNumber1",
        "ADTSecuritySquadNumber2",
        "ADTSecuritySquadNumber3",
        "ADTSecuritySquadNumber4",
        "ADTSecuritySquadNumber5",
        "ADTSecuritySquadNumber6",
        "ADTSecuritySquadNumber7",
        "ADTSecuritySquadNumber8",
        "ADTSecuritySquadNumber9",
    };

    [DataField]
    public List<ProtoId<JobPrototype>> BrigRoles = new()
    {
        "HeadOfSecurity",
        "Warden",
        "ADTCorrectionsOfficer",
        "Brigmedic",
    };

    [DataField]
    public List<ProtoId<JobPrototype>> DetectiveRoles = new()
    {
        "Detective",
    };

    [DataField]
    public List<ProtoId<JobPrototype>> InstructorRoles = new()
    {
        "ADTSeniorOfficer",
    };

    [DataField]
    public List<ProtoId<JobPrototype>> CadetRoles = new()
    {
        "SecurityCadet",
    };

    [ViewVariables]
    public int Revision;

    [ViewVariables]
    public readonly SortedDictionary<int, SecuritySquadView> Squads = new();

    [ViewVariables]
    public readonly Dictionary<uint, int> Assignments = new();
}
