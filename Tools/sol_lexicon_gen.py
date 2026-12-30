#!/usr/bin/env python3
"""
SolCommon (Sol) lexicon generator for SS14 (ADT) GrammarTemplateObfuscation.
Style: westernized Esperanto (Romance + Germanic roots, minimal Slavic/Asian), pure ASCII.
Lore refs:
  "Federacia Land De armades"
  "Sahs Republik"
  "Lalande Statkomunumo"
"""

from __future__ import annotations

import json
import os
import re
from pathlib import Path
from typing import Dict, Set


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
        "exPrefixes": ["Atencion!", "Halt!", "Stop!", "Alarm!", "Kamarado!", "Guard!"],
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
                "{Prefix} {Address}, {VerbImp} {Obj} {Place} e {VerbImp2} {Obj2} {Adv}",
                "{Prefix} {Pron} {Modal} {VerbInf} {Obj} {Place}, post {VerbImp2} {Obj2} che {GenNoun}",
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
            "Bon jorn", "Salute", "Bon maten", "Ave kamarado", "Bon vesper", "Salute amiko",
        ],
        "shortCommand": [
            "Atencion", "Halt", "Stop", "Alarm", "Avance", "Retro", "Guard", "Silenc", "Kautio", "Rapide",
        ],
        "shortConfirm": [
            "Jes", "Bon", "Klar", "Akcept", "Komplet", "Es bon", "Ne", "No", "Dankon", "Stat bon",
        ],
        "shortQuestion": [
            "Kiu es", "Kie vi", "Kio es", "Kiam", "Kiel", "Klar", "Kompren",
        ],
        "address": [
            "kamarado", "kamaradoj", "amiko", "komandant", "kapitan", "oficer",
            "injenier", "doktor", "civitano", "kolego", "soldato", "tekniker",
        ],
        "qwordsAdv": ["kie", "kiam", "kial", "kiel"],
        "conj": ["e", "ma", "sed", "kar", "kiam", "se"],
        "adv": ["rapide", "kalme", "bon", "klare", "fort", "sekur", "direkt", "pront", "totale"],
        "advTime": ["hodiau", "nun", "balda", "morgen", "post", "subite", "semper"],
        "prepGen": ["de", "ex", "sen", "post", "apud"],
        "prepLoc": ["en", "al", "che", "sur"],
        "prepAcc": ["vers", "al", "tra", "sub"],
        "pron": {
            "1sg": ["mi"],
            "2sg": ["vi"],
            "3sgM": ["li", "la komandant", "la oficer", "la injenier", "la doktor"],
            "3sgF": ["shi", "la brigad", "la grupo", "la staciono"],
            "1pl": ["ni"],
            "2pl": ["vi"],
            "3pl": ["ili", "la kamaradoj", "la gardistoj", "la teknikeroj"],
        },
        "modal": {
            "1sg": ["devas", "povas", "volas", "pretas"],
            "2sg": ["devas", "povas", "volas", "pretas"],
            "3sgM": ["devas", "povas", "volas", "pretas"],
            "3sgF": ["devas", "povas", "volas", "pretas"],
            "1pl": ["devas", "povas", "volas", "pretas"],
            "2pl": ["devas", "povas", "volas", "pretas"],
            "3pl": ["devas", "povas", "volas", "pretas"],
        },
        "domains": {
            "combat": {
                "verbs": [
                    vdict("tenar", "tenas", "tenas", "tenas", "tenas", "tenas", "tenas", "tenis", "tenu"),
                    vdict("defendar", "defendas", "defendas", "defendas", "defendas", "defendas", "defendas", "defendis", "defendu"),
                    vdict("stopar", "stopas", "stopas", "stopas", "stopas", "stopas", "stopas", "stopis", "stopu"),
                    vdict("kontrolar", "kontrolas", "kontrolas", "kontrolas", "kontrolas", "kontrolas", "kontrolas", "kontrolis", "kontrolu"),
                    vdict("okupar", "okupas", "okupas", "okupas", "okupas", "okupas", "okupas", "okupis", "okupu"),
                    vdict("trovar", "trovas", "trovas", "trovas", "trovas", "trovas", "trovas", "trovis", "trovu"),
                ],
                "objects": ["la sektoron", "la perimetron", "la bazon", "la pozicion", "la koridoron", "la spionon", "la pordon"],
                "subjects": ["la patrolo", "la brigad", "la gardisto", "la soldato", "la grupo"],
                "places": ["en la sektoro", "che la pordo", "sur la bazo", "en la koridoro", "apud la muro", "en la posteno"],
                "genNouns": ["la sektoro", "la bazo", "la armades", "la perimetro", "la gardisto"],
                "locNouns": ["la sektoro", "la bazo", "la koridoro", "la posteno", "la pordo"],
                "germanDer": ["Armades", "Republik", "Statkomunumo", "Federacia", "Sahs", "Land"],
            },
            "tech": {
                "verbs": [
                    vdict("reparar", "reparas", "reparas", "reparas", "reparas", "reparas", "reparas", "reparis", "reparu"),
                    vdict("kontrolar", "kontrolas", "kontrolas", "kontrolas", "kontrolas", "kontrolas", "kontrolas", "kontrolis", "kontrolu"),
                    vdict("aktivar", "aktivas", "aktivas", "aktivas", "aktivas", "aktivas", "aktivas", "aktivis", "aktivu"),
                    vdict("stopar", "stopas", "stopas", "stopas", "stopas", "stopas", "stopas", "stopis", "stopu"),
                    vdict("kalibrar", "kalibras", "kalibras", "kalibras", "kalibras", "kalibras", "kalibras", "kalibris", "kalibru"),
                    vdict("skanar", "skanas", "skanas", "skanas", "skanas", "skanas", "skanas", "skanis", "skanu"),
                ],
                "objects": ["la generatoron", "la reaktoron", "la kablon", "la panelon", "la sistemon", "la valvon", "la terminalon"],
                "subjects": ["la injenier", "la tekniker", "la operator", "la sistemo"],
                "places": ["en la mashinejo", "apud la reaktoro", "sur la panelo", "en la laboratorio", "en la staciono"],
                "genNouns": ["la reaktoro", "la generatoro", "la sistemo", "la staciono", "la energio"],
                "locNouns": ["la mashinejo", "la staciono", "la laboratorio", "la reaktoro"],
                "germanDer": ["Statkomunumo", "Energio", "Kontrola", "Sistem", "Land"],
            },
            "docs": {
                "verbs": [
                    vdict("signar", "signas", "signas", "signas", "signas", "signas", "signas", "signis", "signu"),
                    vdict("kontrolar", "kontrolas", "kontrolas", "kontrolas", "kontrolas", "kontrolas", "kontrolas", "kontrolis", "kontrolu"),
                    vdict("transdonar", "transdonas", "transdonas", "transdonas", "transdonas", "transdonas", "transdonas", "transdonis", "transdonu"),
                    vdict("registri", "registras", "registras", "registras", "registras", "registras", "registras", "registris", "registru"),
                    vdict("aprobar", "aprobas", "aprobas", "aprobas", "aprobas", "aprobas", "aprobas", "aprobis", "aprobu"),
                ],
                "objects": ["la dokumenton", "la raporton", "la identiton", "la pasporton", "la ordonon", "la protokolon", "la karton"],
                "subjects": ["la oficer", "la administrant", "la komandant", "la konsilio"],
                "places": ["en la oficejo", "che la kontrola", "en la arkivo", "en la staciono", "sur la ponteto"],
                "genNouns": ["la dokumento", "la identito", "la republik", "la federacia", "la raporto"],
                "locNouns": ["la oficejo", "la arkivo", "la staciono", "la kontrola"],
                "germanDer": ["Republik", "Federacia", "Statkomunumo", "Identito", "Kontrola", "Sahs"],
            },
            "casual": {
                "verbs": [
                    vdict("prenar", "prenas", "prenas", "prenas", "prenas", "prenas", "prenas", "prenis", "prenu"),
                    vdict("portar", "portas", "portas", "portas", "portas", "portas", "portas", "portis", "portu"),
                    vdict("manjar", "manjas", "manjas", "manjas", "manjas", "manjas", "manjas", "manjis", "manju", ["la manghon", "la panon", "la supon"]),
                    vdict("trinkar", "trinkas", "trinkas", "trinkas", "trinkas", "trinkas", "trinkas", "trinkis", "trinku", ["la kafon", "la akvon"]),
                    vdict("servir", "servas", "servas", "servas", "servas", "servas", "servas", "servis", "servu"),
                ],
                "objects": ["la manghon", "la kafon", "la akvon", "la panon", "la supon", "la tason"],
                "subjects": ["la kamarado", "la amiko", "la laboristo", "la grupo"],
                "places": ["en la kantine", "en la magazeno", "en la staciono", "en la chambro", "che la tablo"],
                "genNouns": ["la kantine", "la staciono", "la magazeno", "la mangho"],
                "locNouns": ["la kantine", "la magazeno", "la chambro", "la staciono"],
                "germanDer": ["Statkomunumo", "Land", "Republik", "Staciono"],
            },
            "med": {
                "verbs": [
                    vdict("ekzamenar", "ekzamenas", "ekzamenas", "ekzamenas", "ekzamenas", "ekzamenas", "ekzamenas", "ekzamenis", "ekzamenu"),
                    vdict("izolar", "izolas", "izolas", "izolas", "izolas", "izolas", "izolas", "izolis", "izolu"),
                    vdict("kuracar", "kuracas", "kuracas", "kuracas", "kuracas", "kuracas", "kuracas", "kuracis", "kuracu"),
                    vdict("analizar", "analizas", "analizas", "analizas", "analizas", "analizas", "analizas", "analizis", "analizu"),
                    vdict("donar", "donas", "donas", "donas", "donas", "donas", "donas", "donis", "donu"),
                ],
                "objects": ["la pacienton", "la vundon", "la analizon", "la toksinon", "la pilolon", "la medikamenton"],
                "subjects": ["la doktor", "la medikisto", "la laboristo", "la brigad"],
                "places": ["en la kliniko", "en la medcentro", "en la laboratorio", "en la izolejo", "en la staciono"],
                "genNouns": ["la paciento", "la analizo", "la toksino", "la kliniko"],
                "locNouns": ["la kliniko", "la medcentro", "la laboratorio", "la izolejo"],
                "germanDer": ["Kliniko", "Kontrola", "Statkomunumo", "Sektoro"],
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
    out = repo / "Resources" / "ADT" / "Languages" / "sol_lexicon.json"
    out.parent.mkdir(parents=True, exist_ok=True)
    lex = build_lexicon()
    errors, unique = validate(lex)
    if errors:
        print("VALIDATION ERRORS:", errors[:20])
        raise SystemExit(1)
    with open(out, "w", encoding="utf-8") as f:
        json.dump(lex, f, ensure_ascii=True, separators=(",", ":"))
    print(f"sol_lexicon.json: {len(unique)} unique tokens, {os.path.getsize(out)/1024:.1f} KB, VALIDATION: OK")


if __name__ == "__main__":
    main()
