using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Surgery.Events;

[Serializable, NetSerializable]
public sealed partial class SurgeryCancelDoAfterEvent : SimpleDoAfterEvent;
