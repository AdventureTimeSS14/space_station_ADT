using Content.Shared.ADT.Body.Necrosis;
using Content.Shared.ADT.Body.Prosthesis;
using Content.Shared.Body;
using Content.Shared.HealthExaminable;
using Content.Shared.Humanoid;
using Content.Shared.Inventory;

namespace Content.Shared.ADT.Body.Limbs;

public sealed class LimbHealthExamineSystem : EntitySystem
{
    [Dependency] private BodySystem _body = default!;
    [Dependency] private InventorySystem _inventory = default!;

    private static readonly (LimbParts Part, LocId Name)[] PartNames =
    {
        (LimbParts.ArmLeft, "adt-limb-part-arm-left"),
        (LimbParts.ArmRight, "adt-limb-part-arm-right"),
        (LimbParts.HandLeft, "adt-limb-part-hand-left"),
        (LimbParts.HandRight, "adt-limb-part-hand-right"),
        (LimbParts.LegLeft, "adt-limb-part-leg-left"),
        (LimbParts.LegRight, "adt-limb-part-leg-right"),
        (LimbParts.FootLeft, "adt-limb-part-foot-left"),
        (LimbParts.FootRight, "adt-limb-part-foot-right"),
    };

    private static readonly string[] LimbSlots = { "jumpsuit", "outerClothing" };
    private static readonly string[] HandSlots = { "gloves" };
    private static readonly string[] FootSlots = { "shoes" };

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<BodyComponent, HealthBeingExaminedEvent>(OnHealthExamined);
    }

    private void OnHealthExamined(Entity<BodyComponent> ent, ref HealthBeingExaminedEvent args)
    {
        if (!HasComp<HumanoidProfileComponent>(ent))
            return;

        var missing = new List<string>();
        if (TryComp<LimbLossComponent>(ent, out var loss))
        {
            var parts = loss.Missing;
            if ((parts & LimbParts.ArmLeft) != 0)
                parts &= ~LimbParts.HandLeft;

            if ((parts & LimbParts.ArmRight) != 0)
                parts &= ~LimbParts.HandRight;

            if ((parts & LimbParts.LegLeft) != 0)
                parts &= ~LimbParts.FootLeft;

            if ((parts & LimbParts.LegRight) != 0)
                parts &= ~LimbParts.FootRight;

            foreach (var (part, name) in PartNames)
            {
                if ((parts & part) != 0)
                    missing.Add(Loc.GetString(name));
            }
        }

        var prostheses = new List<string>();
        var dead = new List<string>();
        foreach (var organ in _body.EnumerateOrgans<LimbOrganComponent>(ent.Owner))
        {
            if (IsCovered(ent, organ.Comp2.Part))
                continue;

            if (HasComp<ProsthesisComponent>(organ))
                prostheses.Add(Name(organ));
            else if (TryComp<ADTLimbNecrosisComponent>(organ, out var necrosis) && necrosis.Dead)
                dead.Add(Name(organ));
        }

        Push(args, "adt-limb-health-missing", missing);
        Push(args, "adt-limb-health-prosthesis", prostheses);
        Push(args, "adt-limb-health-necrosis", dead);
    }

    private static void Push(HealthBeingExaminedEvent args, string loc, List<string> limbs)
    {
        if (limbs.Count == 0)
            return;

        args.Message.PushNewline();
        args.Message.AddMarkupOrThrow(Loc.GetString(loc, ("count", limbs.Count), ("limbs", string.Join(", ", limbs))));
    }

    private bool IsCovered(EntityUid body, LimbParts part)
    {
        var slots = part switch
        {
            LimbParts.HandLeft or LimbParts.HandRight => HandSlots,
            LimbParts.FootLeft or LimbParts.FootRight => FootSlots,
            _ => LimbSlots,
        };

        foreach (var slot in slots)
        {
            if (_inventory.TryGetSlotEntity(body, slot, out _))
                return true;
        }

        return false;
    }
}
