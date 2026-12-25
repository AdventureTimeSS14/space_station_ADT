using Content.Shared.Actions;
using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Salvage;

public sealed partial class ADTShapeshiftActionEvent : InstantActionEvent;

[Serializable, NetSerializable]
public sealed partial class ADTShapeshiftDoAfterEvent : SimpleDoAfterEvent;

[ByRefEvent]
public record struct ADTShapeshiftRevertAttemptEvent(bool Cancelled = false);
