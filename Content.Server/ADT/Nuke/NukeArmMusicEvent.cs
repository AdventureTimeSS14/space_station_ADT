using Robust.Shared.Audio;

namespace Content.Server.ADT.Nuke;

[ByRefEvent]
public record struct NukeArmMusicEvent(EntityUid? Station, SoundSpecifier ArmMusic);
