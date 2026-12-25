#!/usr/bin/env python3
import argparse
import math
import os
import struct
import subprocess
import sys
import tempfile
import wave

MAP_LUMPS = ["THINGS", "LINEDEFS", "SIDEDEFS", "VERTEXES", "SEGS", "SSECTORS", "NODES", "SECTORS", "REJECT", "BLOCKMAP"]

GLOBAL_SPRITES = [
    "PUNG", "PISG", "PISF", "SHTG", "SHTF", "SHT2", "CHGG", "CHGF", "MISG", "MISF", "PLSG", "PLSF", "BFGG", "BFGF", "SAWG",
    "PUFF", "BLUD", "TFOG", "MISL", "PLSS", "PLSE", "BFS1", "BFE1", "BAL1", "BAL2", "BAL7", "BEXP", "PLAY",
    "CLIP", "SHOT", "MGUN", "SGN2",
]

THING_SPRITES = {
    9: ["SPOS"], 65: ["CPOS"], 3004: ["POSS"], 3001: ["TROO"], 3002: ["SARG"], 58: ["SARG"], 3006: ["SKUL"],
    3005: ["HEAD"], 69: ["BOS2"], 3003: ["BOSS"],
    2001: ["SHOT"], 82: ["SGN2"], 2002: ["MGUN"], 2003: ["LAUN"], 2004: ["PLAS"], 2005: ["CSAW"], 2006: ["BFUG"],
    2007: ["CLIP"], 2048: ["AMMO"], 2008: ["SHEL"], 2049: ["SBOX"], 2010: ["ROCK"], 2046: ["BROK"], 2047: ["CELL"],
    17: ["CELP"], 8: ["BPAK"],
    2011: ["STIM"], 2012: ["MEDI"], 2014: ["BON1"], 2015: ["BON2"], 2018: ["ARM1"], 2019: ["ARM2"], 2013: ["SOUL"],
    83: ["MEGA"], 2022: ["PINV"], 2023: ["PSTR"], 2024: ["PINS"], 2025: ["SUIT"], 2026: ["PMAP"], 2045: ["PVIS"],
    5: ["BKEY"], 13: ["RKEY"], 6: ["YKEY"], 40: ["BSKU"], 38: ["RSKU"], 39: ["YSKU"],
    2035: ["BAR1", "BEXP"], 2028: ["COLU"], 48: ["ELEC"], 30: ["COL1"], 31: ["COL2"], 32: ["COL3"], 33: ["COL4"],
    36: ["COL5"], 37: ["COL6"], 41: ["CEYE"], 42: ["FSKU"], 43: ["TRE1"], 44: ["TBLU"], 45: ["TGRN"], 46: ["TRED"],
    47: ["SMIT"], 54: ["TRE2"], 55: ["SMBT"], 56: ["SMGT"], 57: ["SMRT"], 34: ["CAND"], 35: ["CBRA"], 70: ["FCAN"],
    85: ["TLMP"], 86: ["TLP2"], 2029: ["COLU"], 10: ["PLAY"], 12: ["PLAY"], 15: ["PLAY"], 24: ["POL5"], 27: ["POL4"],
    28: ["POL2"], 29: ["POL3"], 25: ["POL1"], 26: ["POL6"], 79: ["POB1"], 80: ["POB2"], 81: ["BRS1"],
    18: ["POSS"], 19: ["SPOS"], 20: ["TROO"], 21: ["SARG"], 22: ["HEAD"], 23: ["SKUL"],
    49: ["GOR1"], 50: ["GOR2"], 51: ["GOR3"], 52: ["GOR4"], 53: ["GOR5"], 59: ["GOR2"], 60: ["GOR4"], 61: ["GOR3"],
    62: ["GOR5"], 63: ["GOR1"], 73: ["HDB1"], 74: ["HDB2"], 75: ["HDB3"], 76: ["HDB4"], 77: ["HDB5"], 78: ["HDB6"],
}

MONSTER_EXTRA = {
    "POSS": ["CLIP"], "SPOS": ["SHOT"], "CPOS": ["MGUN"], "TROO": ["BAL1"], "HEAD": ["BAL2"], "BOS2": ["BAL7"],
    "BOSS": ["BAL7"],
}

STATUS_GRAPHICS = ["STBAR", "STARMS", "STTPRCNT", "STTMINUS"]
STATUS_PREFIXES = ["STTNUM", "STYSNUM", "STGNUM", "STKEYS", "STF"]

ANIM_TEXTURES = [
    ("BLODGR1", "BLODGR4"), ("SLADRIP1", "SLADRIP3"), ("BLODRIP1", "BLODRIP4"), ("FIREWALA", "FIREWALL"),
    ("GSTFONT1", "GSTFONT3"), ("FIRELAVA", "FIRELAV3"), ("FIREMAG1", "FIREMAG3"), ("FIREBLU1", "FIREBLU2"),
    ("ROCKRED1", "ROCKRED3"), ("BFALL1", "BFALL4"), ("SFALL1", "SFALL4"), ("WFALL1", "WFALL4"), ("DBRAIN1", "DBRAIN4"),
]

ANIM_FLATS = [
    ("NUKAGE1", "NUKAGE3"), ("FWATER1", "FWATER4"), ("SWATER1", "SWATER4"), ("LAVA1", "LAVA4"), ("BLOOD1", "BLOOD3"),
    ("RROCK05", "RROCK08"), ("SLIME01", "SLIME04"), ("SLIME05", "SLIME08"), ("SLIME09", "SLIME12"),
]

SOUNDS = [
    "BAREXP", "BDCLS", "BDOPN", "BFG", "BGACT", "BGDTH1", "BGDTH2", "BGSIT1", "BRSDTH", "BRSSIT", "CACDTH", "CACSIT",
    "CLAW", "DBCLS", "DBLOAD", "DBOPN", "DMACT", "DMPAIN", "DORCLS", "DOROPN", "DSHTGN", "FIRSHT", "FIRXPL", "GETPOW",
    "ITEMUP", "KNTDTH", "KNTSIT", "NOWAY", "OOF", "PDIEHI", "PISTOL", "PLASMA", "PLDETH", "PLPAIN", "PODTH1",
    "PODTH2", "PODTH3", "POPAIN", "POSACT", "POSIT1", "POSIT2", "PSTART", "PSTOP", "PUNCH", "RLAUNC", "RXPLOD",
    "SAWFUL", "SAWHIT", "SAWIDL", "SAWUP", "SGTATK", "SGTDTH", "SGTSIT", "SHOTGN", "SKLATK", "SLOP", "STNMOV",
    "SWTCHN", "SWTCHX", "TELEPT", "WPNUP",
]

NAME_CHARS = 8


def lump_name(raw):
    return raw.split(b"\0", 1)[0].decode("ascii", "replace").upper()


def pad_name(name):
    return name.encode("ascii")[:NAME_CHARS].ljust(NAME_CHARS, b"\0")


def read_wad(path):
    with open(path, "rb") as f:
        data = f.read()

    kind, count, offset = struct.unpack_from("<4sii", data, 0)
    if kind not in (b"IWAD", b"PWAD"):
        raise SystemExit(f"{path} is not a WAD file")

    lumps = []
    for i in range(count):
        pos, size, raw = struct.unpack_from("<ii8s", data, offset + i * 16)
        lumps.append((lump_name(raw), data[pos:pos + size]))

    return lumps


def find(lumps, name):
    for i in range(len(lumps) - 1, -1, -1):
        if lumps[i][0] == name:
            return lumps[i][1]

    return None


def section(lumps, starts, ends):
    result = []
    inside = False

    for name, data in lumps:
        if name in starts:
            inside = True
            continue

        if name in ends:
            inside = False
            continue

        if inside and len(data) > 0:
            result.append((name, data))

    return result


def merge_section(base, extra):
    names = {name for name, _ in extra}
    merged = [(name, data) for name, data in base if name not in names]
    merged.extend(extra)
    return merged


def find_map(lumps_list, name):
    for lumps in reversed(lumps_list):
        for i, (lname, _) in enumerate(lumps):
            if lname != name:
                continue

            result = {}
            for j in range(1, 12):
                if i + j >= len(lumps):
                    break

                sub, data = lumps[i + j]
                if sub not in MAP_LUMPS:
                    break

                result[sub] = data

            missing = [lump for lump in MAP_LUMPS if lump not in result]
            if missing:
                raise SystemExit(f"Map {name} lacks lumps {missing}, build nodes first")

            return result

    raise SystemExit(f"Map {name} not found")


def parse_textures(lumps_list):
    pnames_data = None
    texture_lumps = []

    for lumps in lumps_list:
        data = find(lumps, "PNAMES")
        if data is not None:
            pnames_data = data
            texture_lumps = [find(lumps, "TEXTURE1"), find(lumps, "TEXTURE2")]

    if pnames_data is None:
        raise SystemExit("PNAMES not found")

    count = struct.unpack_from("<i", pnames_data, 0)[0]
    pnames = [lump_name(pnames_data[4 + i * 8:12 + i * 8]) for i in range(count)]

    textures = []
    for data in texture_lumps:
        if not data:
            continue

        num = struct.unpack_from("<i", data, 0)[0]
        for i in range(num):
            off = struct.unpack_from("<i", data, 4 + i * 4)[0]
            name = lump_name(data[off:off + 8])
            masked, width, height, _, patch_count = struct.unpack_from("<ihhih", data, off + 8)
            patches = []
            for p in range(patch_count):
                ox, oy, idx, _, _ = struct.unpack_from("<hhhhh", data, off + 22 + p * 10)
                patches.append((ox, oy, pnames[idx]))

            textures.append((name, masked, width, height, patches))

    return textures


def expand_ranges(order, used, ranges):
    index = {name: i for i, name in enumerate(order)}

    for first, last in ranges:
        if first not in index or last not in index:
            continue

        a, b = index[first], index[last]
        if a > b:
            a, b = b, a

        span = order[a:b + 1]
        if any(name in used for name in span):
            used.update(span)


def build_trig():
    sine = [int(round(math.sin(i * 2 * math.pi / 8192) * 65536)) for i in range(8192 + 2048)]
    atan = [int(round(math.atan(i / 2048) / (2 * math.pi) * 4294967296)) & 0xFFFFFFFF for i in range(2049)]
    return struct.pack(f"<{len(sine)}i", *sine) + struct.pack(f"<{len(atan)}I", *atan)


def write_wad(path, lumps):
    os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)

    body = bytearray()
    directory = []
    pos = 12

    for name, data in lumps:
        directory.append((pos, len(data), name))
        body += data
        pos += len(data)

    with open(path, "wb") as f:
        f.write(struct.pack("<4sii", b"PWAD", len(lumps), pos))
        f.write(body)
        for p, size, name in directory:
            f.write(struct.pack("<ii8s", p, size, pad_name(name)))


def convert_sound(data, target):
    if len(data) < 8:
        return False

    fmt, rate, count = struct.unpack_from("<HHI", data, 0)
    if fmt != 3:
        return False

    samples = data[8:8 + count]
    if len(samples) > 32:
        samples = samples[16:-16]

    with tempfile.TemporaryDirectory() as tmp:
        wav = os.path.join(tmp, "s.wav")
        with wave.open(wav, "wb") as w:
            w.setnchannels(1)
            w.setsampwidth(1)
            w.setframerate(rate)
            w.writeframes(samples)

        result = subprocess.run(
            ["ffmpeg", "-loglevel", "error", "-y", "-i", wav, "-ac", "1", "-ar", str(max(rate, 11025)),
             "-c:a", "libvorbis", "-q:a", "2", target],
            check=False)

    return result.returncode == 0


def main():
    parser = argparse.ArgumentParser(description="Builds a trimmed WAD and OGG sounds for the Arena shooter")
    parser.add_argument("--iwad", required=True)
    parser.add_argument("--pwad", action="append", default=[])
    parser.add_argument("--maps", nargs="+", required=True)
    parser.add_argument("--out", required=True)
    parser.add_argument("--sounds")
    parser.add_argument("--license")
    args = parser.parse_args()

    lumps_list = [read_wad(args.iwad)] + [read_wad(p) for p in args.pwad]
    base = lumps_list[0]

    maps = {name.upper(): find_map(lumps_list, name.upper()) for name in args.maps}

    used_textures = set()
    used_flats = {"F_SKY1"}
    sprite_prefixes = set(GLOBAL_SPRITES)

    for name, m in maps.items():
        sides = m["SIDEDEFS"]
        for i in range(len(sides) // 30):
            for k in range(3):
                tex = lump_name(sides[i * 30 + 4 + k * 8:i * 30 + 12 + k * 8])
                if tex != "-":
                    used_textures.add(tex)

        sectors = m["SECTORS"]
        for i in range(len(sectors) // 26):
            used_flats.add(lump_name(sectors[i * 26 + 4:i * 26 + 12]))
            used_flats.add(lump_name(sectors[i * 26 + 12:i * 26 + 20]))

        things = m["THINGS"]
        for i in range(len(things) // 10):
            kind = struct.unpack_from("<h", things, i * 10 + 6)[0]
            for prefix in THING_SPRITES.get(kind, []):
                sprite_prefixes.add(prefix)
                sprite_prefixes.update(MONSTER_EXTRA.get(prefix, []))

        number = int("".join(c for c in name if c.isdigit()) or "1")
        used_textures.add("SKY1" if number < 12 else "SKY2" if number < 21 else "SKY3")

    textures = parse_textures(lumps_list)
    order = [t[0] for t in textures]

    for tex in list(used_textures):
        if tex.startswith("SW1"):
            used_textures.add("SW2" + tex[3:])
        elif tex.startswith("SW2"):
            used_textures.add("SW1" + tex[3:])

    expand_ranges(order, used_textures, ANIM_TEXTURES)
    kept_textures = [t for t in textures if t[0] in used_textures]

    patch_names = []
    for _, _, _, _, patches in kept_textures:
        for _, _, pname in patches:
            if pname not in patch_names:
                patch_names.append(pname)

    pnames = struct.pack("<i", len(patch_names)) + b"".join(pad_name(p) for p in patch_names)
    patch_index = {p: i for i, p in enumerate(patch_names)}

    texture1 = bytearray(struct.pack("<i", len(kept_textures)))
    offsets_pos = len(texture1)
    texture1 += b"\0" * (4 * len(kept_textures))
    for i, (name, masked, width, height, patches) in enumerate(kept_textures):
        struct.pack_into("<i", texture1, offsets_pos + i * 4, len(texture1))
        texture1 += pad_name(name) + struct.pack("<ihhih", masked, width, height, 0, len(patches))
        for ox, oy, pname in patches:
            texture1 += struct.pack("<hhhhh", ox, oy, patch_index[pname], 1, 0)

    all_patches = merge_section(section(base, {"P_START", "PP_START"}, {"P_END", "PP_END"}),
                                sum((section(l, {"P_START", "PP_START"}, {"P_END", "PP_END"}) for l in lumps_list[1:]), []))
    patch_lumps = {name: data for name, data in all_patches}

    flats = merge_section(section(base, {"F_START", "FF_START"}, {"F_END", "FF_END"}),
                          sum((section(l, {"F_START", "FF_START"}, {"F_END", "FF_END"}) for l in lumps_list[1:]), []))
    flat_order = [name for name, _ in flats]
    expand_ranges(flat_order, used_flats, ANIM_FLATS)

    sprites = merge_section(section(base, {"S_START", "SS_START"}, {"S_END", "SS_END"}),
                            sum((section(l, {"S_START", "SS_START"}, {"S_END", "SS_END"}) for l in lumps_list[1:]), []))

    out = []
    for name in ["PLAYPAL", "COLORMAP"]:
        data = find(lumps_list[-1], name) or find(base, name)
        if data is None:
            raise SystemExit(f"{name} not found")
        out.append((name, data))

    out.append(("DLTTRIG", build_trig()))
    out.append(("PNAMES", pnames))
    out.append(("TEXTURE1", bytes(texture1)))

    for name, m in maps.items():
        out.append((name, b""))
        for lump in MAP_LUMPS:
            out.append((lump, m[lump]))

    for name, data in base:
        if name in STATUS_GRAPHICS or any(name.startswith(p) for p in STATUS_PREFIXES):
            out.append((name, data))

    out.append(("P_START", b""))
    for pname in patch_names:
        if pname in patch_lumps:
            out.append((pname, patch_lumps[pname]))
        else:
            data = find(base, pname)
            if data is None:
                print(f"warning: patch {pname} missing", file=sys.stderr)
            else:
                out.append((pname, data))
    out.append(("P_END", b""))

    out.append(("F_START", b""))
    for name, data in flats:
        if name in used_flats:
            out.append((name, data))
    out.append(("F_END", b""))

    out.append(("S_START", b""))
    for name, data in sprites:
        if name[:4] in sprite_prefixes:
            out.append((name, data))
    out.append(("S_END", b""))

    write_wad(args.out, out)
    print(f"{args.out} {os.path.getsize(args.out) / 1024:.0f} KiB, maps {', '.join(maps)}")

    if args.license:
        with open(args.license, encoding="utf-8") as src:
            text = src.read()

        with open(os.path.join(os.path.dirname(os.path.abspath(args.out)), "LICENSE.txt"), "w", encoding="utf-8") as dst:
            dst.write(text)

    if not args.sounds:
        return

    os.makedirs(args.sounds, exist_ok=True)
    written = []
    for sound in SOUNDS:
        data = find(lumps_list[-1], "DS" + sound) or find(base, "DS" + sound)
        if data is None:
            continue

        target = os.path.join(args.sounds, sound.lower() + ".ogg")
        if convert_sound(data, target):
            written.append(sound.lower() + ".ogg")

    with open(os.path.join(args.sounds, "attributions.yml"), "w", encoding="utf-8") as f:
        f.write("- files:\n")
        for name in written:
            f.write(f"  - {name}\n")
        f.write('  license: "Custom"\n')
        f.write('  copyright: "Freedoom project contributors, distributed under the BSD-3-Clause license"\n')
        f.write('  source: "https://github.com/freedoom/freedoom"\n')

    total = sum(os.path.getsize(os.path.join(args.sounds, f)) for f in written)
    print(f"{len(written)} sounds, {total / 1024:.0f} KiB")


if __name__ == "__main__":
    main()
