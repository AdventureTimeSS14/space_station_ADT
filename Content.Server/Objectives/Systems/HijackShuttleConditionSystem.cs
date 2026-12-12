using Content.Server.Objectives.Components;
using Content.Server.Shuttles.Systems;
using Content.Shared.Objectives.Components;

namespace Content.Server.Objectives.Systems;

public sealed partial class HijackShuttleConditionSystem : EntitySystem
{
    [Dependency] private EmergencyShuttleSystem _emergencyShuttle = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<HijackShuttleConditionComponent, ObjectiveGetProgressEvent>(OnGetProgress);
        InitializeHijackAssignment(); // ADT-Tweak
    }

    // ADT-Tweak start
    private void OnGetProgress(EntityUid uid, HijackShuttleConditionComponent comp, ref ObjectiveGetProgressEvent args)
    {
        args.Progress = _emergencyShuttle.ShuttlesLeft && _emergencyShuttle.HijackedShuttleArrived ? 1f : 0f;
    }
    // ADT-Tweak end
}
