using System.Linq;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.SurveillanceCamera.UI;

public sealed partial class SurveillanceCameraMonitorWindow
{
    private Dictionary<string, string>? _bodycamListSnapshot;
    private string _bodycamListActiveAddress = string.Empty;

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
        else if (_bodycamListActiveAddress == activeAddress)
            return;

        _bodycamListActiveAddress = activeAddress;
        foreach (var item in SubnetList)
            item.Selected = item.Metadata is string address && address == activeAddress;
    }

    private static int CompareBodycamEntries(ItemList.Item a, ItemList.Item b)
    {
        var result = string.CompareOrdinal(a.Text, b.Text);
        return result != 0 ? result : string.CompareOrdinal(a.Metadata as string, b.Metadata as string);
    }
}
