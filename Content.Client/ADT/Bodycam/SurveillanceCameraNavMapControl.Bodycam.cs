using System.Linq;
using Content.Client.Pinpointer.UI;
using Content.Shared.ADT.Bodycam;
using Robust.Shared.Map;

namespace Content.Client.SurveillanceCamera.UI;

public sealed partial class SurveillanceCameraNavMapControl
{
    private IReadOnlyList<BodycamContact> _bodycamContacts = Array.Empty<BodycamContact>();

    public void SetBodycamContacts(IReadOnlyList<BodycamContact> contacts)
    {
        if (_bodycamContacts.SequenceEqual(contacts))
            return;

        foreach (var contact in _bodycamContacts)
            TrackedEntities.Remove(contact.Camera);

        _bodycamContacts = contacts;
        if (MapUid is { } grid)
            AppendBodycamMarkers(grid);
    }

    public bool TryGetBodycamAddress(NetEntity camera, out string address)
    {
        if (_availableSubnets.Contains(BodycamNetwork.Subnet))
        {
            foreach (var contact in _bodycamContacts)
            {
                if (contact.Camera != camera || contact.Position == null)
                    continue;

                address = contact.Address;
                return true;
            }
        }

        address = string.Empty;
        return false;
    }

    private void AppendBodycamMarkers(EntityUid grid)
    {
        if (!_availableSubnets.Contains(BodycamNetwork.Subnet))
            return;

        foreach (var contact in _bodycamContacts)
        {
            if (contact.Position is not { } position)
                continue;

            TrackedEntities[contact.Camera] = new NavMapBlip(
                new EntityCoordinates(grid, position),
                _inactiveTexture,
                contact.Address == _activeCameraAddress ? CameraSelectedColor : CameraActiveColor,
                false,
                EnableCameraSelection);
        }
    }
}
