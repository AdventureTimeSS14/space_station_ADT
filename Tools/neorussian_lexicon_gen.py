#!/usr/bin/env python3
"""
Domain-grouped, grammatically strict Neorussian (СССП / USSP) lexicon generator.

Key guarantees:
  - 5 strict semantic domains: combat, tech, docs, casual, med.
  - Inside each domain, verbs, direct objects (nounAcc), genitive nouns (nounGen),
    prepositional place phrases (places), and German 'der' nouns are ALWAYS compatible.
  - Strict case-paired prepositional phrases (no wrong cases like 'pod berichte').
  - Full person/number/gender agreement subgroups for pronouns, modals, verbs, adjectives.
  - Pure ASCII Latin ONLY, NO diacritics, NO Cyrillic, NO duplicate entries.
  - Canonical Neorussian orthography: w (instead of v/в), z (instead of zh/ж),
    sh (instead of ш), sc/cz (щ/ч), simplified German loans (Aktung, Kontrol, Befel, Ordnung...).

Outputs: Resources/ADT/Languages/neorussian_lexicon.json
"""

from __future__ import annotations

import json
import os
import re
import unicodedata
from pathlib import Path
from typing import Dict, Iterable, List, Set


def clean_word(raw: str) -> str:
    s = unicodedata.normalize("NFKD", raw.strip().lower()).encode("ascii", "ignore").decode("ascii")
    s = re.sub(r"[^a-z]", "", s)
    return s


def clean_phrase(raw: str) -> str:
    parts = [clean_word(p) for p in raw.strip().split()]
    parts = [p for p in parts if p]
    return " ".join(parts)


def uniq_words(items: Iterable[str]) -> List[str]:
    seen: Set[str] = set()
    out: List[str] = []
    for item in items:
        w = clean_word(item)
        if w and w not in seen:
            seen.add(w)
            out.append(w)
    return sorted(out)


def uniq_phrases(items: Iterable[str], title: bool = False) -> List[str]:
    seen: Set[str] = set()
    out: List[str] = []
    for item in items:
        p = clean_phrase(item)
        if not p:
            continue
        if title:
            p = p[0].upper() + p[1:]
        if p not in seen:
            seen.add(p)
            out.append(p)
    return sorted(out)


# ---------------------------------------------------------------------------
# Short phrases (1-2 words) split by pragmatic intent
# ---------------------------------------------------------------------------

SHORT_GREETING = [
    "Dobry den", "Priwet", "Zdraste", "Dobro utro", "Dobry weczer",
    "Zdrawstwuj", "Zdrawstwujte", "Salut", "Dobry den brat", "Priwet tovarisc",
]

SHORT_COMMAND = [
    "Aktung", "Wnimanje", "Stoj", "Nazad", "Wpered", "Ogon", "Tishina",
    "Ostorozno", "Na post", "Ordnung", "Befel", "Smirno", "Slushaj",
    "Bystro", "Czekaj", "Derzi", "Otdaj", "Zakryto", "Otkryto", "Trewozno",
    "Alarm", "Propusk", "Ne panikuj", "Idemo", "Prodolzaj",
]

SHORT_CONFIRM = [
    "Tak toczno", "Gut", "Jasno", "Prinjato", "Werno", "Wykonano", "Tak",
    "Gotowo", "Prawilno", "Dobra", "Spasibo", "Spokojno", "Wse gut",
    "Razreshite", "Dozwoleno", "Net", "Ne", "Nelzja", "Pauza", "Otboj",
]

SHORT_QUESTION = [
    "Kto tam", "Gde ty", "Chto eto", "Kogda", "Kak tak", "Zachem",
    "Skolko", "Werno", "Gotow", "Ponjato", "Slyshish", "Gde on",
]

# ---------------------------------------------------------------------------
# Agreement subgroups
# ---------------------------------------------------------------------------

PRON_GROUPS = {
    "1sg": ["ja"],
    "2sg": ["ty"],
    "3sgM": ["on", "komandir", "kapitan", "oficer", "inzener", "doktor", "bojec", "straz", "grazdanin", "inspektor"],
    "3sgF": ["ona", "brigada", "komanda", "ohrana", "smena", "gruppa", "zastawa"],
    "1pl": ["my"],
    "2pl": ["wy"],
    "3pl": ["oni", "grazdane", "tovarisci", "bojci", "ludi", "soldaty", "ohraniki", "kolegi", "operatory", "tehniki"],
}

MODAL_GROUPS = {
    "1sg": ["mogu", "choczu", "dolzen", "objazan", "gotow"],
    "2sg": ["mozesh", "hoczesh", "dolzen", "objazan", "gotow"],
    "3sgM": ["mozet", "hoczet", "dolzen", "objazan", "gotow"],
    "3sgF": ["mozet", "hoczet", "dolzna", "objazana", "gotowa"],
    "1pl": ["mozemo", "hoczemo", "dolzny", "objazany", "gotowy"],
    "2pl": ["mozete", "hoczete", "dolzny", "objazany", "gotowy"],
    "3pl": ["mogut", "hoczut", "dolzny", "objazany", "gotowy"],
}

# Prepositions strictly grouped by case they govern
PREP_GEN = ["bez", "do", "iz", "ot", "okolo", "u", "posle"]
PREP_LOC = ["na", "w", "pri", "o"]
PREP_ACC = ["cherez", "pod", "na", "w"]

ADDRESSES = [
    "tovarisci", "tovarisc", "brat", "sestra", "komandir", "kapitan", "oficer",
    "grazdane", "grazdanin", "komisar", "inzener", "doktor", "medik", "tehnik",
    "soldat", "bojci", "bojec", "ohranik", "straz", "nacalnik", "operator",
    "kolegi", "major", "serzant", "inspektor", "konwoir", "master",
]

QWORDS_ADV = ["gde", "kogda", "pochemu", "zachem", "kak", "kuda", "otkuda"]

CONJUNCTIONS = ["i", "a", "no", "bo", "poka", "kogda", "jesli", "zato", "odnako"]

ADVERBS = [
    "bystro", "tiho", "gut", "uspeshno", "strogo", "prawilno", "silno",
    "spokojno", "ostorozno", "toczno", "jasno", "chisto", "wsegda", "czasto",
    "zdes", "tut", "tam", "polnostju", "wpered", "nazad", "wmeste", "otdelno",
    "otkryto", "zakonno", "bezopasno", "opasno", "sroczno", "planowo", "stabilno",
]

ADVERBS_TIME = [
    "segodnja", "sejchas", "skoro", "wczera", "zavtra", "utrom", "dnom",
    "weczrom", "nochju", "srazu", "potom", "teper", "nedawno", "opjat", "nakonec",
]

# Helper to pack a verb tuple into a clean dict
# (inf, pres1sg, pres2sg, pres3sg, pres1pl, pres2pl, pres3pl, pastM, pastF, pastPl, impSg, impPl)
def vdict(inf, p1s, p2s, p3s, p1p, p2p, p3p, pm, pf, ppl, isg, ipl):
    return {
        "inf": clean_word(inf),
        "pres": {
            "1sg": clean_word(p1s),
            "2sg": clean_word(p2s),
            "3sg": clean_word(p3s),
            "1pl": clean_word(p1p),
            "2pl": clean_word(p2p),
            "3pl": clean_word(p3p),
        },
        "past": {
            "m": clean_word(pm),
            "f": clean_word(pf),
            "pl": clean_word(ppl),
        },
        "imp": {
            "sg": clean_word(isg),
            "pl": clean_word(ipl),
        },
    }


# ---------------------------------------------------------------------------
# 5 Strict Thematic Domains (verb + object + place + gen + der are ALWAYS coherent)
# ---------------------------------------------------------------------------

DOMAINS = {
    "combat": {
        "verbs": [
            vdict("derzati", "derzu", "drzish", "drzit", "drzimo", "drzite", "drzat", "drzal", "drzala", "drzali", "drzi", "drzite"),
            vdict("zashcziti", "zashczu", "zashczish", "zashczit", "zashczimo", "zashczite", "zashczat", "zashczil", "zashczila", "zashczili", "zashczi", "zashczite"),
            vdict("ostanowiti", "ostanowju", "ostanowish", "ostanowit", "ostanowimo", "ostanowite", "ostanowjat", "ostanowil", "ostanowila", "ostanowili", "ostanow", "ostanowte"),
            vdict("zanjati", "zajmu", "zajmesh", "zajmet", "zajmemo", "zajmete", "zajmut", "zanjal", "zanjala", "zanjali", "zajmi", "zajmite"),
            vdict("proweriti", "prowerju", "prowerish", "prowerit", "prowerimo", "prowerite", "prowerjat", "proweril", "prowerila", "prowerili", "prower", "prowerte"),
            vdict("najti", "najdu", "najdesh", "najdet", "najdemo", "najdete", "najdut", "nashel", "nashla", "nashli", "najdi", "najdite"),
            vdict("likwidirowati", "likwidiruju", "likwidirujesh", "likwidirujet", "likwidirujemo", "likwidirujete", "likwidirujut", "likwidirowal", "likwidirowala", "likwidirowali", "likwidiruj", "likwidirujte"),
        ],
        "objects": ["poziciju", "sektor", "perimetr", "oboronu", "wroga", "shpiona", "bazu", "koridor", "zastawu"],
        "subjects": ["otrad", "patrul", "brigada", "komanda", "bojec", "straz", "konwoj"],
        "places": ["na poste", "u shluza", "na perimetri", "w sektore", "na baze", "w bunkere", "w koridore", "na zastawi"],
        "genNouns": ["sektora", "perimetra", "oborony", "bazy", "posta", "shluza", "wroga", "bezopasnost", "kontrolja"],
        "locNouns": ["poste", "sektore", "perimetri", "baze", "bunkere", "koridore", "boju"],
        "germanDer": ["Oborona", "Kontrol", "Sicherheit", "Befel", "Ordnung", "Aktung"],
    },
    "tech": {
        "verbs": [
            vdict("proweriti", "prowerju", "prowerish", "prowerit", "prowerimo", "prowerite", "prowerjat", "proweril", "prowerila", "prowerili", "prower", "prowerte"),
            vdict("pochiniti", "pochinju", "pochinish", "pochinit", "pochinimo", "pochinite", "pochinjat", "pochinil", "pochinila", "pochinili", "pochini", "pochinite"),
            vdict("otkljucziti", "otkljuczu", "otkljuczish", "otkljuczit", "otkljuczimo", "otkljuczite", "otkljuczat", "otkljuczil", "otkljuczila", "otkljuczili", "otkljucz", "otkljuczte"),
            vdict("wkljucziti", "wkljuczu", "wkljuczish", "wkljuczit", "wkljuczimo", "wkljuczite", "wkljuczat", "wkljuczil", "wkljuczila", "wkljuczili", "wkljucz", "wkljuczte"),
            vdict("kalibrowati", "kalibruju", "kalibrujesh", "kalibrujet", "kalibrujemo", "kalibrujete", "kalibrujut", "kalibrowal", "kalibrowala", "kalibrowali", "kalibruj", "kalibrujte"),
            vdict("skanirowati", "skaniruju", "skanirujesh", "skanirujet", "skanirujemo", "skanirujete", "skanirujut", "skanirowal", "skanirowala", "skanirowali", "skaniruj", "skanirujte"),
        ],
        "objects": ["generator", "reaktor", "kabel", "panel", "klapan", "shluz", "terminal", "datchik", "nasos"],
        "subjects": ["inzener", "tehnik", "operator", "master", "sistema", "lazer"],
        "places": ["w maschinnom", "u reaktora", "na paneli", "w koridore", "w cehe", "u generatora", "na stancii"],
        "genNouns": ["reaktora", "generatora", "kabelja", "klapana", "paneli", "terminala", "energii", "stancii"],
        "locNouns": ["reaktore", "generatore", "paneli", "terminale", "koridore", "cehe", "stancii"],
        "germanDer": ["Kontrol", "Energija", "System", "Signal", "Reaktor", "Werk"],
    },
    "docs": {
        "verbs": [
            vdict("podpisati", "podpishu", "podpishesh", "podpishet", "podpishemo", "podpishete", "podpishut", "podpisal", "podpisala", "podpisali", "podpishi", "podpishite"),
            vdict("proweriti", "prowerju", "prowerish", "prowerit", "prowerimo", "prowerite", "prowerjat", "proweril", "prowerila", "prowerili", "prower", "prowerte"),
            vdict("peredati", "peredam", "peredash", "peredast", "peredamo", "peredate", "peredut", "peredal", "peredala", "peredali", "peredaj", "peredajte"),
            vdict("prinjati", "primu", "primesh", "primet", "primemo", "primete", "primut", "prinjal", "prinjala", "prinjali", "primi", "primite"),
            vdict("wydati", "wydam", "wydash", "wydast", "wydamo", "wydate", "wydut", "wydal", "wydala", "wydali", "wydaj", "wydajte"),
            vdict("ostawiti", "ostawju", "ostawish", "ostawit", "ostawimo", "ostawite", "ostawjat", "ostawil", "ostawila", "ostawili", "ostaw", "ostawte"),
        ],
        "objects": ["dokument", "bericht", "propusk", "prikaz", "blank", "direktiwu", "raport", "protokol", "mandat"],
        "subjects": ["komandir", "oficer", "komisar", "inspektor", "nacalnik", "sekretar"],
        "places": ["na kpp", "w shtabe", "w ministeriume", "w administracji", "w archiwe", "na poste"],
        "genNouns": ["dokumenta", "berichta", "propuska", "prikaza", "direktiwy", "protokola", "shtaba", "identidad"],
        "locNouns": ["shtabe", "archiwe", "ministeriume", "administracji", "dokumente", "berichte", "poste"],
        "germanDer": ["Kontrol", "Dokument", "Direktiva", "Ordnung", "Befel", "Ministerium", "Abteilung", "Identidad"],
    },
    "casual": {
        "verbs": [
            vdict("wzjati", "wozmu", "wozmesh", "wozmet", "wozmemo", "wozmete", "wozmut", "wzjal", "wzjala", "wzjali", "wozmi", "wozmite"),
            vdict("prinesti", "prinesu", "prinesesh", "prineset", "prinesemo", "prinesete", "prinesut", "prines", "prinesla", "prinesli", "prinesi", "prinesite"),
            vdict("ostawiti", "ostawju", "ostawish", "ostawit", "ostawimo", "ostawite", "ostawjat", "ostawil", "ostawila", "ostawili", "ostaw", "ostawte"),
            vdict("sdelati", "sdelaju", "sdelajesh", "sdelajet", "sdelajemo", "sdelajete", "sdelajut", "sdelal", "sdelala", "sdelali", "sdelaj", "sdelajte"),
            vdict("zakoncziti", "zakonczu", "zakonczish", "zakonczit", "zakonczimo", "zakonczite", "zakonczat", "zakonczil", "zakonczila", "zakonczili", "zakoncz", "zakonczte"),
        ],
        "objects": ["instrument", "jedu", "wodu", "rabotu", "smenu", "klucz", "hleb", "czaj", "pajok"],
        "subjects": ["tovarisc", "brat", "raboczij", "master", "smena", "kolega"],
        "places": ["w stolowoj", "na sklade", "na rabote", "w komnate", "do doma", "w barake", "w cehe"],
        "genNouns": ["smeny", "raboty", "jedy", "wody", "sklada", "stolowoj", "doma", "pajka"],
        "locNouns": ["stolowoj", "sklade", "rabote", "komnate", "barake", "cehe", "smene"],
        "germanDer": ["Dienst", "Norm", "Plan", "Stadt", "Ordnung"],
    },
    "med": {
        "verbs": [
            vdict("osmotreti", "osmotrju", "osmotrish", "osmotrit", "osmotrimo", "osmotrite", "osmotrjat", "osmotrel", "osmotrela", "osmotreli", "osmotri", "osmotrite"),
            vdict("izolirovati", "izoliruju", "izolirujesh", "izolirujet", "izolirujemo", "izolirujete", "izolirujut", "izoliroval", "izolirovala", "izolirovali", "izoliruj", "izolirujte"),
            vdict("wylecziti", "wyleczu", "wyleczish", "wyleczit", "wyleczimo", "wyleczite", "wyleczat", "wyleczil", "wyleczila", "wyleczili", "wyleczi", "wyleczite"),
            vdict("peredati", "peredam", "peredash", "peredast", "peredamo", "peredate", "peredut", "peredal", "peredala", "peredali", "peredaj", "peredajte"),
            vdict("obrabotati", "obrabotaju", "obrabotajesh", "obrabotajet", "obrabotajemo", "obrabotajete", "obrabotajut", "obrabotal", "obrabotala", "obrabotali", "obrabotaj", "obrabotajte"),
        ],
        "objects": ["pacienta", "ranu", "analiz", "tabletku", "toksin", "lekarstwo", "kapsulu", "shpric"],
        "subjects": ["doktor", "medik", "sanitar", "laborant", "brigada"],
        "places": ["w medpunkte", "w klinike", "w izolatore", "w laboratorii", "na stancii"],
        "genNouns": ["pacienta", "rany", "analiza", "toksina", "medpunkta", "kliniki", "izolatora"],
        "locNouns": ["medpunkte", "klinike", "izolatore", "laboratorii", "stancii"],
        "germanDer": ["Sicherheit", "Analiz", "Status", "Kontrol", "Disciplin"],
    },
}


def build_lexicon() -> Dict:
    return {
        "shortGreeting": uniq_phrases(SHORT_GREETING, title=True),
        "shortCommand": uniq_phrases(SHORT_COMMAND, title=True),
        "shortConfirm": uniq_phrases(SHORT_CONFIRM, title=True),
        "shortQuestion": uniq_phrases(SHORT_QUESTION, title=True),
        "address": uniq_words(ADDRESSES),
        "qwordsAdv": uniq_words(QWORDS_ADV),
        "conj": uniq_words(CONJUNCTIONS),
        "adv": uniq_words(ADVERBS),
        "advTime": uniq_words(ADVERBS_TIME),
        "prepGen": uniq_words(PREP_GEN),
        "prepLoc": uniq_words(PREP_LOC),
        "prepAcc": uniq_words(PREP_ACC),
        "pron": {k: uniq_words(v) for k, v in PRON_GROUPS.items()},
        "modal": {k: uniq_words(v) for k, v in MODAL_GROUPS.items()},
        "domains": DOMAINS,
    }


def check_token(tok: str, cat: str, allow_spaces: bool, allow_title: bool, errors: List[str]) -> None:
    if not tok:
        errors.append(f"[{cat}] empty string")
        return
    if not all(ord(ch) < 128 for ch in tok):
        errors.append(f"[{cat}] non-ASCII in '{tok}'")
    if re.search(r"[\u0400-\u04FF]", tok):
        errors.append(f"[{cat}] Cyrillic in '{tok}'")
    if allow_spaces:
        pat = r"[A-Za-z ]+" if allow_title else r"[a-z ]+"
    else:
        pat = r"[A-Za-z]+" if allow_title else r"[a-z]+"
    if not re.fullmatch(pat, tok):
        errors.append(f"[{cat}] invalid chars in '{tok}'")


def validate_lexicon(lex: Dict) -> None:
    errors: List[str] = []
    unique_words: Set[str] = set()
    total = 0

    for cat in ("shortGreeting", "shortCommand", "shortConfirm", "shortQuestion"):
        items = lex[cat]
        total += len(items)
        for s in items:
            check_token(s, cat, allow_spaces=True, allow_title=True, errors=errors)
            unique_words.add(s.lower())

    for cat in ("address", "qwordsAdv", "conj", "adv", "advTime", "prepGen", "prepLoc", "prepAcc"):
        items = lex[cat]
        total += len(items)
        for w in items:
            check_token(w, cat, allow_spaces=False, allow_title=False, errors=errors)
            unique_words.add(w)

    for gcat in ("pron", "modal"):
        for g, items in lex[gcat].items():
            total += len(items)
            for w in items:
                check_token(w, f"{gcat}.{g}", allow_spaces=False, allow_title=False, errors=errors)
                unique_words.add(w)

    print("=== Domain-Grouped Neorussian Lexicon Stats ===")
    for dname, d in lex["domains"].items():
        d_total = 0
        for v in d["verbs"]:
            check_token(v["inf"], f"{dname}.verb.inf", False, False, errors)
            unique_words.add(v["inf"])
            d_total += 1
            for k, val in v["pres"].items():
                check_token(val, f"{dname}.verb.pres.{k}", False, False, errors)
                unique_words.add(val)
                d_total += 1
            for k, val in v["past"].items():
                check_token(val, f"{dname}.verb.past.{k}", False, False, errors)
                unique_words.add(val)
                d_total += 1
            for k, val in v["imp"].items():
                check_token(val, f"{dname}.verb.imp.{k}", False, False, errors)
                unique_words.add(val)
                d_total += 1
        for field, allow_sp, allow_ti in [
            ("objects", False, False),
            ("subjects", False, False),
            ("places", True, False),
            ("genNouns", False, False),
            ("locNouns", False, False),
            ("germanDer", False, True),
        ]:
            items = d[field]
            if len(items) != len(set(items)):
                errors.append(f"[{dname}.{field}] duplicate entries")
            for w in items:
                check_token(w, f"{dname}.{field}", allow_sp, allow_ti, errors)
                unique_words.add(w.lower())
                d_total += 1
        total += d_total
        print(f"  domain.{dname:<8}: {d_total:>4} entries ({len(d['verbs'])} verbs, {len(d['objects'])} obj, {len(d['places'])} places)")

    print(f"  {'TOTAL':<15}: {total:>4}")
    print(f"  {'UNIQUE':<15}: {len(unique_words):>4}")

    if errors:
        print("\nVALIDATION ERRORS:")
        for e in errors[:25]:
            print("  -", e)
        raise SystemExit(1)

    print("VALIDATION: OK (100% pure ASCII, no diacritics, no Cyrillic, no duplicates)")


def main() -> None:
    repo_root = Path(__file__).resolve().parent.parent
    out_path = repo_root / "Resources" / "ADT" / "Languages" / "neorussian_lexicon.json"
    out_path.parent.mkdir(parents=True, exist_ok=True)

    lex = build_lexicon()
    validate_lexicon(lex)

    with open(out_path, "w", encoding="utf-8") as f:
        json.dump(lex, f, ensure_ascii=True, separators=(",", ":"))

    size_kb = os.path.getsize(out_path) / 1024.0
    print(f"\nSaved: {out_path} ({size_kb:.1f} KB)")


if __name__ == "__main__":
    main()
