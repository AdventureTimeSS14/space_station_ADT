// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server.ADT.Blob.Components;
using Content.Server.GameTicking;
using Content.Shared.ADT.Blob.Components;
using Content.Shared.Popups;

namespace Content.Server.ADT.Blob;

public sealed class BlobResourceSystem : EntitySystem
{
    [Dependency] private BlobCoreSystem _blobCoreSystem = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    private EntityQuery<BlobTileComponent> _blobTile;
    private EntityQuery<BlobCoreComponent> _blobCore;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<BlobResourceComponent, BlobSpecialGetPulseEvent>(OnPulsed);
        SubscribeLocalEvent<BlobResourceComponent, BlobNodePulseEvent>(OnPulsed);
        SubscribeLocalEvent<RoundEndTextAppendEvent>(OnRoundEnd);
        _blobTile = GetEntityQuery<BlobTileComponent>();
        _blobCore = GetEntityQuery<BlobCoreComponent>();
    }

    private void OnPulsed<T>(EntityUid uid, BlobResourceComponent component, T args)
    {
        if (!_blobTile.TryComp(uid, out var blobTileComponent) || blobTileComponent.Core == null)
            return;

        if (!_blobCore.TryComp(blobTileComponent.Core, out var blobCoreComponent) ||
            blobCoreComponent.Observer == null)
            return;

        var points = component.PointsPerPulsed;

        if (blobCoreComponent.CurrentChem == BlobChemType.RegenerativeMateria)
        {
            points += 1;
        }

        if (blobCoreComponent.CurrentChem == BlobChemType.NetworkedFibers)
        {
            points += 2;
        }

        if (blobCoreComponent.CurrentChem == BlobChemType.ChainCoating)
        {
            points -= 1;
        }

        if (_blobCoreSystem.ChangeBlobPoint(blobTileComponent.Core.Value, points))
        {
            _popup.PopupClient(Loc.GetString("blob-get-resource", ("point", points)),
                uid,
                blobCoreComponent.Observer.Value,
                PopupType.Large);
        }
    }
    /// <summary>
    /// On round end makes all the blobs resource nodes generate 100 points each pulse.
    /// </summary>
    /// <param name="args"></param>
    private void OnRoundEnd(RoundEndTextAppendEvent args)
    {
        var query = EntityQueryEnumerator<BlobResourceComponent>();
        while(query.MoveNext(out var resource))
            resource.PointsPerPulsed = 100;
    }
}