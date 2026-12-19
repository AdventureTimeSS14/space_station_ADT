using Content.Server.ADT.Heretic.Components;
using Content.Shared.ADT.Heretic.Common;
using Robust.Shared.Utility;

namespace Content.Server.ADT.Heretic.EntitySystems;

public sealed class HereticTrackTargetSystem : EntitySystem
{
    private const string BeamId = "heretic-track";

    private static readonly SpriteSpecifier BeamSprite =
        new SpriteSpecifier.Rsi(new("/Textures/ADT/Heretic/Effects/effects.rsi"), "cosmic_beam");

    private static readonly Color BeamColor = Color.FromHex("#22e07a");

    public void ShowBeam(EntityUid performer, EntityUid target)
    {
        var track = EnsureComp<HereticTrackBeamComponent>(performer);
        ClearBeam(performer, track);

        var beam = EnsureComp<ComplexJointVisualsComponent>(target);
        beam.Data[GetNetEntity(performer)] = new ComplexJointVisualsData(BeamId, BeamSprite, BeamColor);
        Dirty(target, beam);

        track.Target = target;
    }

    private void ClearBeam(EntityUid performer, HereticTrackBeamComponent track)
    {
        if (track.Target is not { } target)
            return;

        track.Target = null;

        if (!TryComp<ComplexJointVisualsComponent>(target, out var beam) ||
            !beam.Data.Remove(GetNetEntity(performer)))
            return;

        if (beam.Data.Count == 0)
        {
            RemComp(target, beam);
            return;
        }

        Dirty(target, beam);
    }
}
