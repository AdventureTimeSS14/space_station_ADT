#!/usr/bin/env python3
"""
Neko language (Nekomimetic) lexicon generator for SS14 (ADT) GrammarTemplateObfuscation.
Style: romanized simplified Japanese (SOV word order + particles wa/ga/o/ni/de/no/ne/yo)
with Chinese, Korean, and Vietnamese insertions. Pure ASCII, no diacritics.
"""

from __future__ import annotations

import json
import os
import re
from pathlib import Path
from typing import Dict, Set


def vdict(inf, pres, past, imp):
    return {
        "inf": inf,
        "pres": {"1sg": pres, "2sg": pres, "3sg": pres, "1pl": pres, "2pl": pres, "3pl": pres},
        "past": {"m": past, "f": past, "pl": past},
        "imp": {"sg": imp, "pl": imp},
    }


def build_lexicon() -> Dict:
    return {
        "exPrefixes": ["Abunai!", "Mate!", "Chotto!", "Ppalli!", "Kuai!", "Aish!"],
        # Genuine SOV Japanese word order with particles wa / ga / o / ni / de / no / ne / yo
        "templates": {
            "narrShort": [
                "{Pron} wa {Place} {Obj} o {VerbPres} yo",
                "{AdvTime} {Pron} wa {Obj} o {VerbPast} ne",
                "{Pron} wa {Obj} o {VerbInf} {Modal}",
                "{Place} {Subject} ga {Obj} o {VerbPres} yo",
            ],
            "narrLong": [
                "{Address}, {AdvTime} {Pron} wa {Place} {Obj} o {VerbPres}, {Conj} {Obj2} o {VerbPres2} ne",
                "{AdvTime} {Pron} wa {Place} {Obj} o {VerbPast}, {Conj} {Adv} {Obj2} o {VerbInf2} {Modal2} yo",
                "{Subject} no {German} ga {Place} {Obj} o {VerbPast}, {Conj} {AdvTime} {Obj2} o {VerbPres2} ne",
                "{Address}, {Pron} wa {GenNoun} no {Obj} o {VerbInf} {Modal}, {Conj} {Place} {Obj2} o {VerbPres2} yo",
            ],
            "exclShort": [
                "{Prefix} {Adv} {Obj} o {VerbImp} yo",
                "{Address}, {Place} {Obj} o {VerbImp}",
                "{Prefix} {Pron} wa {Obj} o {VerbInf} {Modal}",
            ],
            "exclLong": [
                "{Prefix} {Address}, {Place} {Obj} o {VerbImp}, soshite {Adv} {Obj2} o {VerbImp2} yo",
                "{Prefix} {Pron} wa {Place} {Obj} o {VerbInf} {Modal}, tsugi {Obj2} o {VerbImp2} ne",
                "{Address}, {Place} {Obj} o {VerbImp} - {Subject} ga {Adv} {VerbPastSubj} yo",
            ],
            "quesWhoShort": [
                "Dare ga {Place} {Obj} o {VerbPres3sg}",
                "Dare ga {Place} {Obj} o {VerbPastM}",
                "Dare ga {Obj} o {VerbInf} {Modal3sgM}",
            ],
            "quesWhoLong": [
                "Dare ga {Place} {Obj} o {VerbPastM}, {Conj} {Obj2} o {VerbInf2} {Modal3sgM}",
                "Dare ga {Place} {Obj} o {VerbPres3sg}, {Conj} {AdvTime} {Obj2} o {VerbPres3sg2}",
            ],
            "quesAdvShort": [
                "{QwordAdv} {Pron} wa {Obj} o {VerbPres}",
                "{QwordAdv} {Pron} wa {Place} {Obj} o {VerbPast}",
                "{QwordAdv} {Pron} wa {Obj} o {VerbInf} {Modal}",
            ],
            "quesAdvLong": [
                "{Address}, {QwordAdv} {Pron} wa {Place} {Obj} o {VerbPres}, {Conj} {Obj2} o {VerbInf2} {Modal2}",
                "{QwordAdv} {Pron} wa {Place} {Obj} o {VerbPast}, {Conj} {AdvTime} {Obj2} o {VerbPres2}",
            ],
        },
        "shortGreeting": [
            "Ni hao", "Xin chao", "Ohayo", "Konnichiwa", "Annyeong", "Konbanwa", "Ni hao chingu",
        ],
        "shortCommand": [
            "Mate", "Abunai", "Ppalli", "Kuai", "Nhanh", "Iko", "Di", "Yamete", "Chotto", "Kudasai",
        ],
        "shortConfirm": [
            "Hai", "Wakarimasu", "Daijoubu", "Arigato", "Xie xie", "Gomawo", "Cam on", "Ne", "Hao", "Aniya", "Khong", "Bu",
        ],
        "shortQuestion": [
            "Dare", "Doko", "Nani", "Itsu", "Jinjja", "Wakarimasu", "Daijoubu", "Dou",
        ],
        "address": [
            "chingu", "pengyou", "shifu", "ban", "senpai", "tomodachi", "mina", "taichou", "sensei", "nakama",
        ],
        "qwordsAdv": ["doko de", "itsu", "naze", "dou"],
        "conj": ["demo", "kara", "soshite", "toki", "mata"],
        "adv": ["hayaku", "ppalli", "kuai", "nhanh", "shizuka ni", "daijoubu", "jinjja", "hao", "yoku"],
        "advTime": ["kyou", "ima", "sugu", "kinou", "ashita", "ato de", "mada"],
        "prepGen": ["no", "kara", "made"],
        "prepLoc": ["de", "ni"],
        "prepAcc": ["o", "ni"],
        "pron": {
            "1sg": ["watashi", "boku"],
            "2sg": ["anata", "kimi"],
            "3sgM": ["kare", "shifu", "taichou", "senpai", "sensei"],
            "3sgF": ["kanojo", "chiimu", "bantai"],
            "1pl": ["watashitachi"],
            "2pl": ["minasan"],
            "3pl": ["karera", "chingu", "pengyou", "nakama", "minna"],
        },
        "modal": {
            "1sg": ["kudasai", "imasu", "okimasu", "mimashou"],
            "2sg": ["kudasai", "imasu", "okimasu", "mimashou"],
            "3sgM": ["imasu", "okimasu", "kuremasu", "agemasu"],
            "3sgF": ["imasu", "okimasu", "kuremasu", "agemasu"],
            "1pl": ["mimashou", "okimashou", "imasu", "ikimashou"],
            "2pl": ["kudasai", "okimasu", "imasu", "mimashou"],
            "3pl": ["imasu", "okimasu", "kuremasu", "agemasu"],
        },
        "domains": {
            "combat": {
                "verbs": [
                    vdict("mamotte", "mamorimasu", "mamorimashita", "mamore"),
                    vdict("tomete", "tomemasu", "tomemashita", "tomero"),
                    vdict("sagashite", "sagashimasu", "sagashimashita", "sagase"),
                    vdict("kakunin shite", "kakunin shimasu", "kakunin shimashita", "kakunin shiro"),
                    vdict("tatakatte", "tatakaimasu", "tatakaimashita", "tatakae"),
                ],
                "objects": ["posuto", "sekuta", "geeto", "teki", "supai", "kichi", "rouka"],
                "subjects": ["taichou", "chiimu", "bantai", "patorooru", "senshi"],
                "places": ["koko de", "soko de", "sekuta de", "geeto de", "kichi de", "rouka de"],
                "genNouns": ["sekuta", "kichi", "geeto", "teki", "bantai"],
                "locNouns": ["sekuta", "kichi", "geeto", "rouka"],
                "germanDer": ["Anzen", "Kanri", "Bantai", "Kichi"],
            },
            "tech": {
                "verbs": [
                    vdict("naoshite", "naoshimasu", "naoshimashita", "naose"),
                    vdict("chekku shite", "chekku shimasu", "chekku shimashita", "chekku shiro"),
                    vdict("tomete", "tomemasu", "tomemashita", "tomero"),
                    vdict("ugokashite", "ugokashimasu", "ugokashimashita", "ugokase"),
                    vdict("sukyan shite", "sukyan shimasu", "sukyan shimashita", "sukyan shiro"),
                ],
                "objects": ["riyakuta", "jenereeta", "keeburu", "paneru", "barubu", "taaminaru", "shisutemu"],
                "subjects": ["enjinia", "shifu", "senpai", "shisutemu", "robotto"],
                "places": ["enjin shitsu de", "paneru de", "koko de", "rabu de", "suteeshon de"],
                "genNouns": ["riyakuta", "jenereeta", "shisutemu", "suteeshon"],
                "locNouns": ["koko", "soko", "rabu", "suteeshon"],
                "germanDer": ["Shisutemu", "Enjin", "Riyakuta", "Kanri"],
            },
            "docs": {
                "verbs": [
                    vdict("sain shite", "sain shimasu", "sain shimashita", "sain shiro"),
                    vdict("watashite", "watashimasu", "watashimashita", "watase"),
                    vdict("kakunin shite", "kakunin shimasu", "kakunin shimashita", "kakunin shiro"),
                    vdict("yonde", "yomimasu", "yomimashita", "yome"),
                    vdict("kaite", "kakimasu", "kakimashita", "kake"),
                ],
                "objects": ["kaado", "repooto", "meirei", "pasu", "fooku", "shorui", "rogu"],
                "subjects": ["taichou", "sensei", "riidaa", "kanrisha"],
                "places": ["ofisu de", "chekku de", "koko de", "burijji de", "suteeshon de"],
                "genNouns": ["repooto", "meirei", "shorui", "kaado"],
                "locNouns": ["ofisu", "burijji", "suteeshon"],
                "germanDer": ["Kanri", "Meirei", "Shorui", "Repooto"],
            },
            "casual": {
                "verbs": [
                    vdict("tabete", "tabemasu", "tabemashita", "tabero"),
                    vdict("nonde", "nomimasu", "nomimashita", "nome"),
                    vdict("motte", "motte ikimasu", "motte ikimashita", "motte ike"),
                    vdict("tsukutte", "tsukurimasu", "tsukurimashita", "tsukure"),
                    vdict("katte", "kaimasu", "kaimashita", "kae"),
                ],
                "objects": ["gohan", "ocha", "koohii", "bentou", "suupu", "pan", "mizu"],
                "subjects": ["chingu", "pengyou", "ban", "nakama", "shifu"],
                "places": ["shokudou de", "koko de", "soko de", "heya de", "suteeshon de"],
                "genNouns": ["gohan", "shokudou", "heya", "ocha"],
                "locNouns": ["shokudou", "heya", "suteeshon"],
                "germanDer": ["Shigoto", "Kyuukei", "Shokudou"],
            },
            "med": {
                "verbs": [
                    vdict("mite", "mimasu", "mimashita", "miro"),
                    vdict("naoshite", "naoshimasu", "naoshimashita", "naose"),
                    vdict("agete", "agemasu", "agemashita", "agero"),
                    vdict("shirabete", "shirabemasu", "shirabemashita", "shirabero"),
                    vdict("kakuri shite", "kakuri shimasu", "kakuri shimashita", "kakuri shiro"),
                ],
                "objects": ["kanja", "kizu", "kusuri", "doku", "tesuto", "chuusha"],
                "subjects": ["sensei", "isha", "medikku", "chiimu"],
                "places": ["medobei de", "byouin de", "rabu de", "kakuri de", "koko de"],
                "genNouns": ["kanja", "kusuri", "medobei", "tesuto"],
                "locNouns": ["medobei", "byouin", "rabu", "kakuri"],
                "germanDer": ["Byouin", "Anzen", "Kusuri"],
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
    out = repo / "Resources" / "ADT" / "Languages" / "neko_lexicon.json"
    out.parent.mkdir(parents=True, exist_ok=True)
    lex = build_lexicon()
    errors, unique = validate(lex)
    if errors:
        print("VALIDATION ERRORS:", errors[:20])
        raise SystemExit(1)
    with open(out, "w", encoding="utf-8") as f:
        json.dump(lex, f, ensure_ascii=True, separators=(",", ":"))
    print(f"neko_lexicon.json: {len(unique)} unique tokens, {os.path.getsize(out)/1024:.1f} KB, VALIDATION: OK")


if __name__ == "__main__":
    main()
