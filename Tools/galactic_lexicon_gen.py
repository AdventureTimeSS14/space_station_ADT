#!/usr/bin/env python3
"""
Galactic Common lexicon generator for SS14 (ADT) GrammarTemplateObfuscation.
Style: exaggeratedly simplified American English with phonetic reduction ("hear-write").
Lore refs:
  "Velcomen to our Transolar Federat frindride"
  "Ma frindrides, today ve arive via federat"
  "Armades Federat", "Respublik De Sahs", "Laland Comonwalf"
"""

from __future__ import annotations

import json
import os
import re
from pathlib import Path
from typing import Dict, List, Set


def vdict(inf, p1s, p2s, p3s, p1p, p2p, p3p, past, imp, objects=None):
    d = {
        "inf": inf,
        "pres": {"1sg": p1s, "2sg": p2s, "3sg": p3s, "1pl": p1p, "2pl": p2p, "3pl": p3p},
        "past": {"m": past, "f": past, "pl": past},
        "imp": {"sg": imp, "pl": imp},
    }
    if objects is not None:
        d["objects"] = objects
    return d


def build_lexicon() -> Dict:
    return {
        "exPrefixes": ["Atenshen!", "Stop!", "Hey!", "Alert!", "Watch out!", "Halt!"],
        "templates": {
            "narrShort": [
                "{Pron} {VerbPres} {Obj} {Place}",
                "{AdvTime} {Pron} {Modal} {VerbInf} {Obj}",
                "{Pron} {VerbPast} {Obj} {Place}",
                "{Subject} of {German} {VerbPast} {Obj} {Place}",
            ],
            "narrLong": [
                "{Address}, {Pron} {Modal} {VerbInf} {Obj} {Place}, {Conj} {AdvTime} {VerbPres2} {Obj2}",
                "{AdvTime} {Pron} {VerbPres} {Obj} {Place}, {Conj} {Adv} {VerbPres2} {Obj2}",
                "{Subject} of {German} {VerbPast} {Obj} {Place}, {Conj} {AdvTime} {VerbPresSubj2} {Obj2}",
                "{Address}, {PrepGen} {GenNoun} {Pron} {VerbPast} {Obj}, {Conj} {Modal2} {VerbInf2} {Obj2} {Place}",
            ],
            "exclShort": [
                "{Prefix} {VerbImp} {Obj} {Adv}",
                "{Address}, {VerbImp} {Obj} {Place}",
                "{Prefix} {Pron} {Modal} {VerbInf} {Obj}",
            ],
            "exclLong": [
                "{Prefix} {Address}, {VerbImp} {Obj} {Place} and {VerbImp2} {Obj2} {Adv}",
                "{Prefix} {Pron} {Modal} {VerbInf} {Obj} {Place}, den {VerbImp2} {Obj2} near {GenNoun}",
                "{Address}, {VerbImp} {Obj} {Place} - {Subject} of {German} {VerbPastSubj} {Adv}",
            ],
            "quesWhoShort": [
                "Hu {VerbPres3sg} {Obj} {Place}",
                "Hu {VerbPastM} {Obj} {Place}",
                "Hu {Modal3sgM} {VerbInf} {Obj}",
            ],
            "quesWhoLong": [
                "Hu {VerbPastM} {Obj} {Place}, {Conj} {Modal3sgM} {VerbInf2} {Obj2} {PrepGen} {GenNoun}",
                "Hu {VerbPres3sg} {Obj} {Place}, {Conj} {AdvTime} {VerbPres3sg2} {Obj2}",
            ],
            "quesAdvShort": [
                "{QwordAdv} {Pron} {VerbPres} {Obj}",
                "{QwordAdv} {Pron} {VerbPast} {Obj} {Place}",
                "{QwordAdv} {Pron} {Modal} {VerbInf} {Obj}",
            ],
            "quesAdvLong": [
                "{Address}, {QwordAdv} {Pron} {VerbPres} {Obj} {Place}, {Conj} {Modal2} {VerbInf2} {Obj2}",
                "{QwordAdv} {Pron} {VerbPast} {Obj} {Place}, {Conj} {AdvTime} {VerbPres2} {Obj2}",
            ],
        },
        "shortGreeting": [
            "Velcomen", "Hey frindride", "Yo buddy", "Good morns", "Velcomen to stashen",
            "Heya mate", "Howzit goin", "Sup frind",
        ],
        "shortCommand": [
            "Stop right der", "Halt", "Move it", "Atenshen", "Hold up", "Back off",
            "Watch out", "Stay put", "Clear out", "Freeze", "Check dat", "Fix it",
        ],
        "shortConfirm": [
            "Gotcha", "Sure ting", "All good", "Yep", "Rojer dat", "Okey dokey",
            "Nope", "Nah", "Copy dat", "Done deal", "Fair nuff", "Sound good",
        ],
        "shortQuestion": [
            "Hu dat", "Ver yu at", "Vat up", "Hu der", "Ver it go", "Say vat",
            "Got it", "U sure", "Ven we go",
        ],
        "address": [
            "frindride", "frindrides", "buddy", "mate", "folks", "chief", "boss",
            "capten", "ofiser", "doc", "enginer", "sitisen", "pal", "crew",
        ],
        "qwordsAdv": ["ver", "ven", "vy", "hau"],
        "conj": ["an", "but", "cuz", "so", "ven", "afta"],
        "adv": ["fast", "qvik", "saf", "kool", "hard", "quiet", "rite", "gud", "easy", "soon"],
        "advTime": ["today", "nau", "soon", "lata", "dis mornin", "tunite", "yestaday", "afta"],
        "prepGen": ["of", "from", "witout", "afta", "by"],
        "prepLoc": ["in", "at", "on", "neer"],
        "prepAcc": ["thru", "to", "into", "past"],
        "pron": {
            "1sg": ["ai", "me"],
            "2sg": ["yu"],
            "3sgM": ["he", "da guy", "capten", "ofiser", "enginer", "doc"],
            "3sgF": ["she", "da crew", "da shift", "da squad"],
            "1pl": ["ve"],
            "2pl": ["yu guys", "yall"],
            "3pl": ["dey", "da folks", "da guards", "da techs", "frindrides"],
        },
        "modal": {
            "1sg": ["gona", "wanna", "gotta", "kan"],
            "2sg": ["gona", "wanna", "gotta", "kan"],
            "3sgM": ["gona", "wanna", "gotta", "kan"],
            "3sgF": ["gona", "wanna", "gotta", "kan"],
            "1pl": ["gona", "wanna", "gotta", "kan"],
            "2pl": ["gona", "wanna", "gotta", "kan"],
            "3pl": ["gona", "wanna", "gotta", "kan"],
        },
        "domains": {
            "combat": {
                "verbs": [
                    vdict("hold", "hold", "hold", "holds", "hold", "hold", "hold", "held", "hold"),
                    vdict("chek", "chek", "chek", "cheks", "chek", "chek", "chek", "cheked", "chek"),
                    vdict("stop", "stop", "stop", "stops", "stop", "stop", "stop", "stoped", "stop"),
                    vdict("guard", "guard", "guard", "guards", "guard", "guard", "guard", "guarded", "guard"),
                    vdict("klear", "klear", "klear", "klears", "klear", "klear", "klear", "kleared", "klear"),
                    vdict("find", "find", "find", "finds", "find", "find", "find", "found", "find"),
                ],
                "objects": ["da gate", "da sektah", "da perimtr", "da base", "da bad guy", "da post", "da hall"],
                "subjects": ["da squad", "da guard", "da team", "da patrol", "da bos"],
                "places": ["at da gate", "in da sektah", "on post", "at airlok", "in da hall", "by da base"],
                "genNouns": ["da sektah", "da base", "da federat", "da patrol", "da airlok"],
                "locNouns": ["sektah", "base", "airlok", "post", "hall"],
                "germanDer": ["Federat", "Respublik", "Comonwalf", "Armades", "Transolar"],
            },
            "tech": {
                "verbs": [
                    vdict("fix", "fix", "fix", "fixis", "fix", "fix", "fix", "fixed", "fix"),
                    vdict("chek", "chek", "chek", "cheks", "chek", "chek", "chek", "cheked", "chek"),
                    vdict("boot", "boot", "boot", "boots", "boot", "boot", "boot", "booted", "boot"),
                    vdict("shut", "shut", "shut", "shuts", "shut", "shut", "shut", "shutted", "shut"),
                    vdict("skan", "skan", "skan", "skans", "skan", "skan", "skan", "skaned", "skan"),
                    vdict("wire", "wire", "wire", "wires", "wire", "wire", "wire", "wired", "wire"),
                ],
                "objects": ["da jenny", "da reaktor", "da kable", "da panl", "da valv", "da sistem", "da terminal"],
                "subjects": ["da enginer", "da tech", "da bot", "da chief", "da sistem"],
                "places": ["in engin", "by reaktor", "at da panl", "in da stashen", "in da lab", "by airlok"],
                "genNouns": ["reaktor", "sistem", "stashen", "power", "engin"],
                "locNouns": ["engin", "stashen", "lab", "reaktor", "bay"],
                "germanDer": ["Transolar", "Sistem", "Stashen", "Federat", "Powergrid"],
            },
            "docs": {
                "verbs": [
                    vdict("sain", "sain", "sain", "sains", "sain", "sain", "sain", "sained", "sain"),
                    vdict("chek", "chek", "chek", "cheks", "chek", "chek", "chek", "cheked", "chek"),
                    vdict("pass", "pass", "pass", "passis", "pass", "pass", "pass", "passed", "pass"),
                    vdict("file", "file", "file", "files", "file", "file", "file", "filed", "file"),
                    vdict("send", "send", "send", "sends", "send", "send", "send", "sended", "send"),
                ],
                "objects": ["da kard", "da paper", "da report", "da id", "da pass", "da order", "da form"],
                "subjects": ["da bos", "da clerk", "da capten", "da ofiser", "da admin"],
                "places": ["at chekpoint", "in ofis", "at front desk", "in stashen", "on bridge"],
                "genNouns": ["da kard", "da report", "da federat", "da respublik", "da comonwalf"],
                "locNouns": ["ofis", "chekpoint", "bridge", "stashen", "desk"],
                "germanDer": ["Federat", "Respublik", "Comonwalf", "Armades", "Sahs"],
            },
            "casual": {
                "verbs": [
                    vdict("grab", "grab", "grab", "grabs", "grab", "grab", "grab", "grabed", "grab"),
                    vdict("bring", "bring", "bring", "brings", "bring", "bring", "bring", "brought", "bring"),
                    vdict("eat", "eat", "eat", "eats", "eat", "eat", "eat", "ate", "eat", ["sum fud", "da grub", "da bread", "da soup"]),
                    vdict("drink", "drink", "drink", "drinks", "drink", "drink", "drink", "drank", "drink", ["da koffee", "da drink", "da water"]),
                    vdict("order", "order", "order", "orders", "order", "order", "order", "ordered", "order"),
                ],
                "objects": ["sum fud", "da koffee", "da grub", "da drink", "da water", "da bread", "da soup"],
                "subjects": ["da buddy", "da crew", "da shift", "ma frindride", "da cook"],
                "places": ["in kafeteria", "at da bar", "in dorm", "in stashen", "at da table"],
                "genNouns": ["da kafeteria", "da fud", "da bar", "da stashen", "da crew"],
                "locNouns": ["kafeteria", "bar", "dorm", "stashen"],
                "germanDer": ["Comonwalf", "Federat", "Stashen", "Transolar"],
            },
            "med": {
                "verbs": [
                    vdict("chek", "chek", "chek", "cheks", "chek", "chek", "chek", "cheked", "chek"),
                    vdict("patch", "patch", "patch", "patchis", "patch", "patch", "patch", "patched", "patch"),
                    vdict("heal", "heal", "heal", "heals", "heal", "heal", "heal", "healed", "heal"),
                    vdict("skan", "skan", "skan", "skans", "skan", "skan", "skan", "skaned", "skan"),
                    vdict("give", "give", "give", "gives", "give", "give", "give", "gave", "give"),
                ],
                "objects": ["da pashent", "da cut", "da meds", "da pills", "da toxin", "da test", "da shot"],
                "subjects": ["da doc", "da nurs", "da medik", "da labguy", "da team"],
                "places": ["in medbay", "at klinik", "in da lab", "in karantin", "on stashen"],
                "genNouns": ["da pashent", "da meds", "da medbay", "da toxin", "da test"],
                "locNouns": ["medbay", "klinik", "lab", "karantin", "stashen"],
                "germanDer": ["Medbay", "Federat", "Transolar", "Sistem"],
            },
        },
    }


def validate(obj, path="root", errors=None, unique=None):
    if errors is None:
        errors = []
    if unique is None:
        unique = set()
    if isinstance(obj, dict):
        for k, v in obj.items():
            validate(v, f"{path}.{k}", errors, unique)
    elif isinstance(obj, list):
        if not obj:
            errors.append(f"[{path}] empty list")
        seen: Set[str] = set()
        for item in obj:
            if isinstance(item, str):
                if not item.strip():
                    errors.append(f"[{path}] empty string")
                if not all(ord(c) < 128 for c in item):
                    errors.append(f"[{path}] non-ASCII: {item!r}")
                if re.search(r"[\u0400-\u04FF]", item):
                    errors.append(f"[{path}] Cyrillic: {item!r}")
                if item.lower() in seen:
                    errors.append(f"[{path}] duplicate: {item!r}")
                seen.add(item.lower())
                unique.add(item.lower())
            else:
                validate(item, path, errors, unique)
    elif isinstance(obj, str):
        if not obj.strip():
            errors.append(f"[{path}] empty string")
        if not all(ord(c) < 128 for c in obj):
            errors.append(f"[{path}] non-ASCII: {obj!r}")
        if re.search(r"[\u0400-\u04FF]", obj):
            errors.append(f"[{path}] Cyrillic: {obj!r}")
        unique.add(obj.lower())
    return errors, unique


def main() -> None:
    repo = Path(__file__).resolve().parent.parent
    out = repo / "Resources" / "ADT" / "Languages" / "galactic_lexicon.json"
    out.parent.mkdir(parents=True, exist_ok=True)
    lex = build_lexicon()
    errors, unique = validate(lex)
    if errors:
        print("VALIDATION ERRORS:", errors[:20])
        raise SystemExit(1)
    with open(out, "w", encoding="utf-8") as f:
        json.dump(lex, f, ensure_ascii=True, separators=(",", ":"))
    print(f"galactic_lexicon.json: {len(unique)} unique tokens, {os.path.getsize(out)/1024:.1f} KB, VALIDATION: OK")


if __name__ == "__main__":
    main()
