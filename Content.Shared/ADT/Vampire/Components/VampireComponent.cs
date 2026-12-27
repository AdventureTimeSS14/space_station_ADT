// SPDX-FileCopyrightText: 2021-2026 Corvax
// SPDX-FileCopyrightText: 2024-2026 Wega Team
// SPDX-FileCopyrightText: 2026 Adventure Time SS14 contributors
//
// SPDX-License-Identifier: GPL-3.0-only
//
// Ported from Wega (https://github.com/wega-team/ss14-wega).
// Modified by Adventure Time SS14 in 2026

using Content.Shared.ADT.Vampire.Prototypes;
using Content.Shared.Alert;
using Content.Shared.FixedPoint;
using Content.Shared.StatusIcon;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Vampire.Components;

[Access(typeof(SharedVampireSystem))]
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class VampireComponent : Component
{
    [ViewVariables]
    public EntityUid? ForceEffectUid;

    [DataField, AutoNetworkedField]
    public ProtoId<VampireClassPrototype>? Class;

    [DataField, AutoNetworkedField]
    public FixedPoint2 Blood = 50;

    [DataField, AutoNetworkedField]
    public FixedPoint2 Vitae = FixedPoint2.Zero;

    [DataField, AutoNetworkedField]
    public int UniqueVictims;

    [DataField, AutoNetworkedField]
    public int RequiredVictims = 6;

    [DataField]
    public FixedPoint2 BaseMaxBlood = 100;

    [DataField]
    public float MaxBloodPerVitae = 0.5f;

    [DataField]
    public int ClassSelectionVitae = 50;

    [DataField]
    public int MinFullPowerVictims = 3;

    [DataField]
    public int MaxFullPowerVictims = 6;

    [DataField]
    public int PlayersPerFullPowerVictim = 5;

    [DataField]
    public List<EntProtoId> BaseActions = new()
    {
        "ActionDrinkBlood",
        "ActionVampireRejuvenate",
        "ActionVampireGlare",
    };

    [DataField]
    public List<EntProtoId> ClasslessActions = new()
    {
        "ActionVampireSelectClass",
    };

    [DataField]
    public List<EntProtoId> FormExcludedActions = new()
    {
        "ActionDrinkBlood",
        "ActionVampireSelectClass",
    };

    [DataField, AutoNetworkedField]
    public List<EntityUid> ActionEntities = new();

    [ViewVariables]
    public Dictionary<EntityUid, TimeSpan> BaseActionDelays = new();

    [DataField]
    public Dictionary<VampireUiKey, string> Interfaces = new()
    {
        { VampireUiKey.ClassSelection, "VampireClassSelectionBoundUserInterface" },
        { VampireUiKey.Trophies, "VampireTrophiesBoundUserInterface" },
        { VampireUiKey.Devour, "VampireDevourBoundUserInterface" },
    };

    [DataField]
    public ProtoId<AlertPrototype> BloodAlert = "BloodAlert";

    [DataField]
    public ProtoId<AlertPrototype> VitaeAlert = "VampireVitaeAlert";

    [DataField]
    public ProtoId<AlertPrototype> VictimsAlert = "VampireVictimsAlert";

    [DataField]
    public ProtoId<FactionIconPrototype> StatusIcon = "VampireFaction";

    [DataField]
    public SoundSpecifier ConversionSound = new SoundPathSpecifier("/Audio/ADT/Vampire/Ambience/Antag/vampare_start.ogg");

    [DataField]
    public TimeSpan GunPopupDelay = TimeSpan.FromSeconds(1);

    [ViewVariables]
    public TimeSpan NextGunPopup;
}
