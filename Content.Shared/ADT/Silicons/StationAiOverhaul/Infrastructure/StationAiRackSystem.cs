using System.Linq;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Research.Prototypes;
using Content.Shared.Wires;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.GameStates;

namespace Content.Shared.ADT.Silicons.StationAiOverhaul;

[RegisterComponent, NetworkedComponent]
public sealed partial class StationAiRackComponent : Component
{
    [DataField(required: true)]
    public Dictionary<string, ProtoId<TechnologyPrototype>> SlotTechnologies = new();

    [DataField(required: true)]
    public HashSet<string> CabinetSlots = new();
}

[RegisterComponent, NetworkedComponent]
public sealed partial class StationAiRamComponent : Component
{
    [DataField]
    public int Capacity = 1;

    [DataField(required: true)]
    public float WattsPerTerabyte;
}

[RegisterComponent, NetworkedComponent]
public sealed partial class StationAiCpuComponent : Component
{
    [DataField]
    public float BaseSpeed = 1f;

    [DataField]
    public float BasePower = 75f;

    [DataField]
    public float BaseMultiplier = 1f;
}

public sealed partial class StationAiRackSystem : EntitySystem
{
    [Dependency] private SharedWiresSystem _wires = default!;
    [Dependency] private SharedContainerSystem _containers = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<StationAiRackComponent, ItemSlotInsertAttemptEvent>(OnInsert);
        SubscribeLocalEvent<StationAiRackComponent, AttemptChangePanelEvent>(OnPanel);
    }

    private void OnInsert(Entity<StationAiRackComponent> rack, ref ItemSlotInsertAttemptEvent args)
    {
        if (args.SlotEntity != rack.Owner && args.Slot.ID != null && rack.Comp.CabinetSlots.Contains(args.Slot.ID))
            args.Cancelled |= _wires.IsPanelOpen(rack.Owner) || !Comp<ItemSlotsComponent>(rack).Slots.Values.Any(s => s.HasItem);
    }

    private void OnPanel(Entity<StationAiRackComponent> rack, ref AttemptChangePanelEvent args)
    {
        if (_containers.TryGetContainingContainer(rack.Owner, out var container) && rack.Comp.CabinetSlots.Contains(container.ID))
            args.Cancelled = true;
    }
}
