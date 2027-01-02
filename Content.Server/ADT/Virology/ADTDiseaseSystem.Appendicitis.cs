using System.Linq;
using Content.Shared.ADT.Virology;
using Content.Shared.ADT.Virology.Components;
using Content.Shared.ADT.Virology.Prototypes;
using Content.Shared.Body;
using Content.Shared.Damage;
using Content.Shared.Popups;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Virology;

public sealed partial class ADTDiseaseSystem
{
    private static readonly ProtoId<ADTDiseasePrototype> Appendicitis = "ADTDiseaseAppendicitis";
    private static readonly ProtoId<OrganCategoryPrototype> Appendix = "Appendix";

    private EntityUid? FindAppendix(EntityUid patient)
    {
        foreach (var organ in _body.EnumerateOrgans<OrganComponent>(patient))
        {
            if (organ.Comp1.Category == Appendix)
                return organ.Owner;
        }

        return null;
    }

    private void OnAppendixRemoved(Entity<ADTDiseaseCarrierComponent> ent, ref OrganRemovedFromEvent args)
    {
        if (TerminatingOrDeleted(ent) || CompOrNull<OrganComponent>(args.Organ)?.Category != Appendix)
            return;

        if (ent.Comp.Diseases.FirstOrDefault(d => d.Prototype == Appendicitis) is { } disease)
            Cure(ent.AsNullable(), disease, needImmunity: false);
    }

    private void RuptureAppendix(Entity<ADTDiseaseCarrierComponent> ent, ADTDisease disease)
    {
        if (FindAppendix(ent) is not { } appendix)
        {
            Cure(ent.AsNullable(), disease, needImmunity: false);
            return;
        }

        if (!_body.TryRemoveOrgan(appendix))
            return;

        Del(appendix);
        _popup.PopupEntity(Loc.GetString("adt-disease-appendicitis-rupture"), ent, ent, PopupType.LargeCaution);
        _damage.TryChangeDamage(ent.Owner, new DamageSpecifier
        {
            DamageDict = { ["Blunt"] = 35, ["Poison"] = 25 },
        }, ignoreResistances: true);
        _bloodstream.TryModifyBleedAmount(ent.Owner, 5f);
    }
}
