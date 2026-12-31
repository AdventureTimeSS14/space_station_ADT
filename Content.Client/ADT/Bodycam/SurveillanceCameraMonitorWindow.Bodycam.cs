using System.Linq;
using Content.Shared.ADT.Bodycam;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Timing;

namespace Content.Client.SurveillanceCamera.UI;

public sealed partial class SurveillanceCameraMonitorWindow
{
    private Dictionary<string, string>? _bodycamListSnapshot;
    private bool _syncingBodycamSelection;
    private int _bodycamRevision = -1;

    public NetEntity? PendingBodycam { get; set; }
    public event Action? BodycamReady;

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);

        // The UI can arrive before the camera enters the viewer's PVS.
        if (PendingBodycam is not { } camera
            || !_entityManager.TryGetComponent<EyeComponent>(_entityManager.GetEntity(camera), out _))
            return;

        PendingBodycam = null;
        BodycamReady?.Invoke();
    }

    public void SetBodycamContacts(int revision, List<BodycamContact> contacts)
    {
        // A full UI state can arrive after a more recent marker message.
        if (revision <= _bodycamRevision)
            return;

        _bodycamRevision = revision;
        CameraMap.SetBodycamContacts(contacts);
    }

    private void PopulateBodycamList(Dictionary<string, string> cameras, string activeAddress)
    {
        var previous = _bodycamListSnapshot;
        if (previous == null || previous.Count != cameras.Count
            || cameras.Any(camera => !previous.TryGetValue(camera.Key, out var name) || name != camera.Value))
        {
            var entries = cameras.Select(camera => new ItemList.Item(SubnetList)
            {
                Text = camera.Value,
                TooltipText = camera.Key,
                Metadata = camera.Key,
            }).ToList();

            entries.Sort(CompareBodycamEntries);
            SubnetList.SetItems(entries, CompareBodycamEntries);
            _bodycamListSnapshot = cameras;
        }

        SyncBodycamSelection(activeAddress);
    }

    private void SyncBodycamSelection(string activeAddress)
    {
        // Item.Selected also raises OnItemSelected for programmatic changes.
        _syncingBodycamSelection = true;
        try
        {
            foreach (var item in SubnetList)
                item.Selected = item.Metadata is string address && address == activeAddress;
        }
        finally
        {
            _syncingBodycamSelection = false;
        }
    }

    private static int CompareBodycamEntries(ItemList.Item a, ItemList.Item b)
    {
        var result = string.CompareOrdinal(a.Text, b.Text);
        return result != 0 ? result : string.CompareOrdinal(a.Metadata as string, b.Metadata as string);
    }
}
