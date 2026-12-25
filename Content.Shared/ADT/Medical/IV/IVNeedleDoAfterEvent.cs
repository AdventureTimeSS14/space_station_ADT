using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Medical.IV;

[Serializable, NetSerializable]
public sealed partial class IVNeedleDoAfterEvent : SimpleDoAfterEvent;
