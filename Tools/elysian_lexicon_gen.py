#!/usr/bin/env python3
"""
Elysian lexicon generator for SS14 (ADT) GrammarTemplateObfuscation.
Style: classical Esperanto (ch/sh/gh/jh/h/u ASCII translit) + modern tech/slang loanwords
  (brejko, chekas, logojn, statuso, rektoro, kantine, raporto, administracio, kolego).
Literary, international tone with proper Esperanto endings (-o, -a, -e, -i, -as, -is, -os, -j, -n).
"""

from __future__ import annotations

import json
import os
import re
from pathlib import Path
from typing import Dict, Set


def vdict(inf, pres, past, imp, objects=None):
    d = {
        "inf": inf,
        "pres": {"1sg": pres, "2sg": pres, "3sg": pres, "1pl": pres, "2pl": pres, "3pl": pres},
        "past": {"m": past, "f": past, "pl": past},
        "imp": {"sg": imp, "pl": imp},
    }
    if objects is not None:
        d["objects"] = objects
    return d


def build_lexicon() -> Dict:
    return {
        "exPrefixes": ["Atenton!", "Haltu!", "Averto!", "Alarmo!", "Silentu!", "Rapidu!"],
        "templates": {
            "narrShort": [
                "{Pron} {VerbPres} {Obj} {Place}",
                "{AdvTime} {Pron} {Modal} {VerbInf} {Obj}",
                "{Pron} {VerbPast} {Obj} {Place}",
                "{PrepLoc} {LocNoun} {VerbPast3} {Subject} de {German}",
            ],
            "narrLong": [
                "{Address}, {Pron} {Modal} {VerbInf} {Obj} {Place}, {Conj} {AdvTime} {VerbPres2} {Obj2}",
                "{AdvTime} {Pron} {VerbPres} {Obj} {Place}, {Conj} {Adv} {VerbPres2} {Obj2}",
                "{Subject} de {German} {VerbPast} {Obj} {Place}, {Conj} {AdvTime} {VerbPresSubj2} {Obj2}",
                "{Address}, {PrepGen} {GenNoun} {Pron} {VerbPast} {Obj}, {Conj} {Modal2} {VerbInf2} {Obj2} {Place}",
            ],
            "exclShort": [
                "{Prefix} {VerbImp} {Obj} {Adv}",
                "{Address}, {VerbImp} {Obj} {Place}",
                "{Prefix} {Pron} {Modal} {VerbInf} {Obj}",
            ],
            "exclLong": [
                "{Prefix} {Address}, {VerbImp} {Obj} {Place} kaj {VerbImp2} {Obj2} {Adv}",
                "{Prefix} {Pron} {Modal} {VerbInf} {Obj} {Place}, poste {VerbImp2} {Obj2} apud {GenNoun}",
                "{Address}, {VerbImp} {Obj} {Place} - {Subject} de {German} {VerbPastSubj} {Adv}",
            ],
            "quesWhoShort": [
                "Kiu {VerbPres3sg} {Obj} {Place}",
                "Kiu {VerbPastM} {Obj} {Place}",
                "Kiu {Modal3sgM} {VerbInf} {Obj}",
            ],
            "quesWhoLong": [
                "Kiu {VerbPastM} {Obj} {Place}, {Conj} {Modal3sgM} {VerbInf2} {Obj2} {PrepGen} {GenNoun}",
                "Kiu {VerbPres3sg} {Obj} {Place}, {Conj} {AdvTime} {VerbPres3sg2} {Obj2}",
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
            "Bonan tagon", "Saluton", "Bonan matenon", "Bonan vesperon", "Saluton kolego", "Honoron al vi",
        ],
        "shortCommand": [
            "Atenton", "Haltu", "Averto", "Silentu", "Antauen", "Malantauen", "Rapidu", "Gardostaru", "Ordono",
        ],
        "shortConfirm": [
            "Jes", "Bone", "Klare", "Akceptite", "Plenumite", "Komprenite", "Ne", "Dankon", "Statuse bone",
        ],
        "shortQuestion": [
            "Kiu estas", "Kie vi estas", "Kio okazis", "Kiam", "Kial", "Chu klare", "Chu prete",
        ],
        "address": [
            "kolego", "kolegoj", "kamarado", "komandanto", "kapitano", "oficiro",
            "injeniero", "kuracisto", "civitano", "rektoro", "gardisto", "administristo",
        ],
        "qwordsAdv": ["kie", "kiam", "kial", "kiel"],
        "conj": ["kaj", "sed", "char", "dum", "kiam", "se"],
        "adv": ["rapide", "trankvile", "bone", "klare", "ferme", "sekure", "precize", "plene", "zorge"],
        "advTime": ["hodiau", "nun", "baldau", "morgau", "poste", "tuj", "chiam"],
        "prepGen": ["de", "el", "sen", "post", "antau"],
        "prepLoc": ["en", "che", "sur", "apud"],
        "prepAcc": ["al", "tra", "sub", "en"],
        "pron": {
            "1sg": ["mi"],
            "2sg": ["vi"],
            "3sgM": ["li", "la komandanto", "la oficiro", "la injeniero", "la rektoro"],
            "3sgF": ["shi", "la brigado", "la skipo", "la sekcio"],
            "1pl": ["ni"],
            "2pl": ["vi"],
            "3pl": ["ili", "la kolegoj", "la gardistoj", "la teknikistoj"],
        },
        "modal": {
            "1sg": ["devas", "povas", "volas", "bezonas"],
            "2sg": ["devas", "povas", "volas", "bezonas"],
            "3sgM": ["devas", "povas", "volas", "bezonas"],
            "3sgF": ["devas", "povas", "volas", "bezonas"],
            "1pl": ["devas", "povas", "volas", "bezonas"],
            "2pl": ["devas", "povas", "volas", "bezonas"],
            "3pl": ["devas", "povas", "volas", "bezonas"],
        },
        "domains": {
            "combat": {
                "verbs": [
                    vdict("teni", "tenas", "tenis", "tenu"),
                    vdict("defendi", "defendas", "defendis", "defendu"),
                    vdict("haltigi", "haltigas", "haltigis", "haltigu"),
                    vdict("okupi", "okupas", "okupis", "okupu"),
                    vdict("gardostari", "gardostaras", "gardostaris", "gardostaru"),
                    vdict("cheki", "chekas", "chekis", "cheku"),
                ],
                "objects": ["la sektoron", "la perimetron", "la pozicion", "la bazon", "la koridoron", "la spionon", "la enirejon"],
                "subjects": ["la patrolo", "la brigado", "la gardisto", "la militisto", "la sekcio"],
                "places": ["en la sektoro", "che la enirejo", "sur la bazo", "en la koridoro", "apud la kluzo"],
                "genNouns": ["la sektoro", "la imperio", "la perimetro", "la sekureco", "la patrolo"],
                "locNouns": ["la sektoro", "la enirejo", "la koridoro", "la bazo", "la kluzo"],
                "germanDer": ["Imperio", "Administracio", "Sekureco", "Ordono", "Kolegaro"],
            },
            "tech": {
                "verbs": [
                    vdict("ripari", "riparas", "riparis", "riparu"),
                    vdict("cheki", "chekas", "chekis", "cheku"),
                    vdict("kalibri", "kalibras", "kalibris", "kalibru"),
                    vdict("shalti", "shaltas", "shaltis", "shaltu"),
                    vdict("malshalti", "malshaltas", "malshaltis", "malshaltu"),
                    vdict("skani", "skanas", "skanis", "skanu"),
                ],
                "objects": ["la generatoron", "la reaktoron", "la kablon", "la panelon", "la logojn", "la statuson", "la terminalon"],
                "subjects": ["la injeniero", "la teknikisto", "la sistemo", "la operatoro"],
                "places": ["en la mashinejo", "apud la reaktoro", "sur la panelo", "en la laboratorio", "en la stacio"],
                "genNouns": ["la reaktoro", "la generatoro", "la statuso", "la sistemo", "la energio"],
                "locNouns": ["la mashinejo", "la stacio", "la laboratorio", "la reaktoro"],
                "germanDer": ["Statuso", "Sistemo", "Energiaro", "Administracio", "Imperio"],
            },
            "docs": {
                "verbs": [
                    vdict("subskribi", "subskribas", "subskribis", "subskribu"),
                    vdict("cheki", "chekas", "chekis", "cheku"),
                    vdict("transdoni", "transdonas", "transdonis", "transdonu"),
                    vdict("registri", "registras", "registris", "registru"),
                    vdict("aprobi", "aprobas", "aprobis", "aprobu"),
                ],
                "objects": ["la raporton", "la logojn", "la dokumenton", "la ordonon", "la permesilon", "la statuson", "la protokolon"],
                "subjects": ["la rektoro", "la oficiro", "la administracio", "la sekretario"],
                "places": ["en la administracio", "en la oficejo", "che la kontrolejo", "en la arkivo", "en la stacio"],
                "genNouns": ["la raporto", "la administracio", "la ordono", "la imperio", "la dokumento"],
                "locNouns": ["la administracio", "la oficejo", "la arkivo", "la kontrolejo"],
                "germanDer": ["Administracio", "Rektoro", "Statuso", "Imperio", "Ordono"],
            },
            "casual": {
                "verbs": [
                    vdict("preni", "prenas", "prenis", "prenu"),
                    vdict("alporti", "alportas", "alportis", "alportu"),
                    vdict("manji", "manjas", "manjis", "manju", ["la manghon", "la panon", "la supon"]),
                    vdict("trinki", "trinkas", "trinkis", "trinku", ["la kafon", "la akvon", "la teon"]),
                    vdict("servi", "servas", "servis", "servu"),
                ],
                "objects": ["la manghon", "la kafon", "la akvon", "la panon", "la supon", "la teon"],
                "subjects": ["la kolego", "la skipo", "la laboristo", "la kamarado"],
                "places": ["en la kantine", "en la magazeno", "en la chambro", "en la stacio", "che la tablo"],
                "genNouns": ["la kantine", "la mangho", "la stacio", "la tablo"],
                "locNouns": ["la kantine", "la magazeno", "la chambro", "la stacio"],
                "germanDer": ["Kantine", "Statuso", "Imperio", "Kolegaro"],
            },
            "med": {
                "verbs": [
                    vdict("ekzameni", "ekzamenas", "ekzamenis", "ekzamenu"),
                    vdict("izoli", "izolas", "izolis", "izolu"),
                    vdict("kuraci", "kuracas", "kuracis", "kuracu"),
                    vdict("analizi", "analizas", "analizis", "analizu"),
                    vdict("doni", "donas", "donis", "donu"),
                ],
                "objects": ["la pacienton", "la vundon", "la analizon", "la toksinon", "la kuracilon", "la statuson"],
                "subjects": ["la kuracisto", "la flegisto", "la laboratorio", "la brigado"],
                "places": ["en la kliniko", "en la kuracejo", "en la laboratorio", "en la izolejo", "en la stacio"],
                "genNouns": ["la paciento", "la kuracejo", "la analizo", "la kliniko"],
                "locNouns": ["la kliniko", "la kuracejo", "la laboratorio", "la izolejo"],
                "germanDer": ["Kliniko", "Statuso", "Administracio", "Sekureco"],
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
    out = repo / "Resources" / "ADT" / "Languages" / "elysian_lexicon.json"
    out.parent.mkdir(parents=True, exist_ok=True)
    lex = build_lexicon()
    errors, unique = validate(lex)
    if errors:
        print("VALIDATION ERRORS:", errors[:20])
        raise SystemExit(1)
    with open(out, "w", encoding="utf-8") as f:
        json.dump(lex, f, ensure_ascii=True, separators=(",", ":"))
    print(f"elysian_lexicon.json: {len(unique)} unique tokens, {os.path.getsize(out)/1024:.1f} KB, VALIDATION: OK")


if __name__ == "__main__":
    main()
