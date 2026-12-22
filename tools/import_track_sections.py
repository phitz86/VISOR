#!/usr/bin/env python3
"""Rebuild Data/TrackSections.json from lovely-track-data's measured corners.

Data source: https://github.com/Lovely-Sim-Racing/lovely-track-data
(c) Lovely Sim Racing (https://lsr.gg), CC BY-NC-SA 4.0. Turn names and
lap-fraction positions imported with attribution; see the catalog _readme.

Fetch the data first (not committed to this repo), review what changed upstream
since the commit recorded as "_upstream" in the catalog, then run:
    git clone https://github.com/Lovely-Sim-Racing/lovely-track-data /tmp/lovely
    python3 tools/import_track_sections.py --data-dir /tmp/lovely/data
The same upstream commit always gives the same catalog, so the diff shows
exactly what an update changes.

Every position comes from the measured data; only names are ours. An entry is
rebuilt from one upstream layout, its slug, like this:
  - a corner runs from its measured start, brought forward by LEAD_IN_M so the
    name can be read while braking, to its measured end. It never starts before
    the previous corner has ended;
  - a named straight runs until the next corner's name takes over;
  - anything else (an unnamed corner, an unnamed straight) is left blank;
  - LAYOUTS below holds what the data can't know: our spelling of a name
    ("names"; neighbours given one name become one section), features to leave
    out ("skip"), names for straights the source leaves unnamed ("straights",
    keyed by the corner before), and the name of the start/finish straight.
Entries with no upstream layout are hand-made and left alone.

Nothing is written unless every measured corner shows its own name halfway
round it: a wrong name on a corner is worse than no name.
"""

import argparse
import json
import re
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
CATALOG = ROOT / "Data" / "TrackSections.json"

LEAD_IN_M = 50           # how far before a corner its name appears
APEX_HALF_M = 60         # half-length assumed for a corner known only by its apex
DEFAULT_FRONT = "Start/Finish Straight"
MAX_NAME_LENGTH = 40

# Which upstream layout each venue-matching entry is built from (newest scan where
# several exist). Entries matching one exact slug ("=slug") are built from that slug.
ENTRY_SLUGS = {
    "Spa-Francorchamps": "spa 2024 up",
    "Monza": "monza full",
    "Silverstone": "silverstone 2019 gp",
    "Nürburgring Nordschleife": "nurburgring nordschleife",
    "Nürburgring Combined (24h/VLN)": "nurburgring combined",
    "Watkins Glen (Boot)": "watkinsglen 2021 fullcourse",
    "Road America": "roadamerica full",
    "Suzuka": "suzuka grandprix",
    "Interlagos": "interlagos gp",
    "Mount Panorama": "bathurst",
    "Brands Hatch": "brandshatch grandprix",
    "Zandvoort": "zandvoort 2023 gp",
    "Red Bull Ring": "spielberg gp",
    "Imola": "imola gp",
    "Sebring": "sebring international",
    "Circuit of the Americas": "cota-gp",
    "Lime Rock Park": "limerock 2019 classic",
    "Le Mans (Circuit de la Sarthe)": "lemans full",
    "Le Mans (No Chicanes)": "lemans nochicane",
    "Hockenheimring": "hockenheim gp",
    "Mugello": "mugello gp",
    "Circuit de Barcelona-Catalunya": "barcelona gp",
    "Road Atlanta": "roadatlanta full",
    "Okayama International Circuit": "okayama full",
    "Virginia International Raceway": "virginia 2022 full",
}

# Rescans upstream hasn't measured: use the old scan's positions until it has.
PROVISIONAL = {
    "lagunaseca 2026": ("lagunaseca", "Laguna Seca 2026",
                        ["=lagunaseca 2026", "=lagunaseca 2026 full"]),
}

# Rescans upstream has measured, which would otherwise get the old scan's entry.
OWN_ENTRY = {"roadamerica 2026 full"}

_ROAD_AMERICA = {"front": "Front Straight"}
_LAGUNA_SECA = {"names": {"Turn 9": "Rainey Curve"}}
_LIME_ROCK = {"names": {"Uphill": "The Uphill", "Downhill": "The Downhill"}}
_BARCELONA = {
    "names": {
        "Grid Lane": "Main Straight",
        "Elf": "Elf (Turn 1)",
        "Renault": "Renault (Turn 3)",
        "Repsol": "Repsol (Turn 4)",
        "Seat": "Seat (Turn 5)",
        "Würth": "Würth (Turn 7)",
        "Campsa": "Campsa (Turn 9)",
        "La Caixa": "La Caixa (Turn 10)",
        "Banc Sabadell": "Banc Sabadell (Turn 12)",
        "Chicane RACC": "Chicane",
    },
    "straights": {"Campsa (Turn 9)": "Back Straight"},
}
_LE_MANS = {
    "names": {
        "Courbe Dunlop": "Dunlop Curve",
        "Ralentisseur Dunlop": "Dunlop Chicane",
        "Descente de la Chapelle": "La Chapelle",
        "S du Tetre Rouge": "Esses de la Forêt",
        "Virage du Tertre Rouge": "Tertre Rouge",
        "Courbe d'Antares": "Mulsanne Straight",
        "Hundaudieres": "Mulsanne Straight",
        "1er Ralentisseur": "First Chicane",
        "2e Ralentisseur": "Second Chicane",
        "Courbe des Hunaudieres": "Mulsanne Straight",
        "Virage de Mulsanne": "Mulsanne Corner",
        "Esses d'Indianapolis": "Indianapolis",
        "Virage d'Arnage": "Arnage",
        "Virage Porsche": "Porsche Curves",
        "Virage du Pont": "Porsche Curves",
        "Esses du Karting": "Porsche Curves",
        "Virage Corvette": "Porsche Curves",
        "Virage Ford": "Ford Chicanes",
        "Virage du Raccordement": "Ford Chicanes",
    },
    "front": "Pit Straight",
}

LAYOUTS = {
    "spa 2024 up": {
        "names": {
            "Kemmel": "Kemmel Straight",
            "Bruxelles": "Rivage",
            "Speaker's Corner": "No Name",
            "Double Gauche": "Pouhon",
            "Les Fagnes": "Fagnes",
            "Courbe Paul Frere": "Paul Frère",
            "Chicane": "Bus Stop",
        },
        "front": "Pit Straight",
    },
    "monza full": {
        "names": {
            "Prima Variante": "Variante del Rettifilo",
            "Curva Biassono": "Curva Grande",
            "Seconda Variante": "Variante della Roggia",
            "Prima Curva di Lesmo": "Lesmo 1",
            "Seconda Curva di Lesmo": "Lesmo 2",
            "Curva del Serraglio": "Serraglio",
            "Curva Parabolica": "Parabolica",
        },
        "straights": {"Variante Ascari": "Back Straight"},
        "front": "Main Straight",
    },
    "silverstone 2019 gp": {
        "names": {"Maggots": "Maggotts"},
        "straights": {"Woodcote": "National Straight"},
    },
    "nurburgring combined": {
        "names": {
            "Yokohama-S": "Castrol-S",
            "Valvoline Kurve": "Valvoline-Kurve",
            "ADVAN-Bogen": "Advan-Bogen",
            "Turn 13": "Nordschleife Entry",
        },
    },
    "watkinsglen 2021 fullcourse": {
        "names": {
            "The 90": "The Ninety",
            "Esses": "The Esses",
            "Chute": "The Chute",
            "Toe": "Toe of the Boot",
            "Heel": "Heel of the Boot",
        },
        "front": "Front Straight",
    },
    "roadamerica full": _ROAD_AMERICA,
    "roadamerica bend": _ROAD_AMERICA,
    "roadamerica 2026 full": _ROAD_AMERICA,
    "roadamerica 2026 bend": _ROAD_AMERICA,
    "lagunaseca": _LAGUNA_SECA,
    "lagunaseca 2026": _LAGUNA_SECA,
    "lagunaseca school": _LAGUNA_SECA,
    "suzuka grandprix": {
        "names": {
            "Snake": "S Curves",
            "Dunlop": "Dunlop Curve",
            "Degner": "Degner Curves",
            "Backstretch": "Back Straight",
        },
        "front": "Main Straight",
    },
    "interlagos gp": {
        "names": {
            "S do Senna": "Senna S",
            "Juncao": "Junção",
            "Turn 13": "Subida dos Boxes",
            "Turn 14": "Subida dos Boxes",
            "Turn 15": "Arquibancadas",
        },
        "front": "Main Straight",
    },
    "bathurst": {
        "names": {"Quarry Bend": "Griffins' Bend", "Forest's Elbow": "Forrest's Elbow"},
    },
    "brandshatch grandprix": {
        "names": {
            "Pilgrim's Rise": "Hailwood Hill",
            "Westfield Bend": "Westfield",
            "Sheene's": "Sheene Curve",
        },
    },
    "zandvoort 2023 gp": {
        "names": {
            "Hugenholzbocht": "Hugenholtzbocht",
            "Hunserug": "Hunzerug",
            "Rob Slotemakerbocht": "Slotemakerbocht",
            "Bocht 9": "Turn 9",
            "Bocht 10": "Turn 10",
            "Arie Luyendijk Bocht": "Arie Luyendijkbocht",
        },
        "front": "Main Straight",
    },
    "imola gp": {
        "names": {
            "Variante Tamburello": "Tamburello",
            "Variante Villeneuve": "Villeneuve",
            "Gresini": "Variante Alta",
        },
    },
    "sebring international": {
        "names": {"Turn One": "Turn 1", "Turn Two": "Turn 2"},
    },
    "cota-gp": {
        "names": {
            "Turn 2": "The Esses",
            "Turn 3": "The Esses",
            "Turn 4": "The Esses",
            "Turn 5": "The Esses",
            "Turn 6": "The Esses",
            "Turn 7": "Turns 7-9",
            "Turn 8": "Turns 7-9",
            "Turn 9": "Turns 7-9",
            "Turn 11": "Turn 11 Hairpin",
            "Turn 13": "Stadium Section",
            "Turn 14": "Stadium Section",
            "Turn 15": "Stadium Section",
            "Turn 16": "Triple Apex",
            "Turn 17": "Triple Apex",
            "Turn 18": "Triple Apex",
        },
        "straights": {"Turn 11 Hairpin": "Back Straight"},
        "front": "Main Straight",
    },
    "limerock 2019 classic": _LIME_ROCK,
    "limerock 2019 gp": _LIME_ROCK,
    "lemans full": _LE_MANS,
    "lemans nochicane": _LE_MANS,
    "mugello gp": {
        "names": {
            "Poggiosecco": "Poggio Secco",
            "Biondetti 1": "Biondetti",
            "Biondetti 2": "Biondetti",
        },
        "front": "Main Straight",
    },
    "barcelona gp": _BARCELONA,
    "barcelona historic": _BARCELONA,
    "roadatlanta full": {
        # Turns 8 and 9 are the kinks along the back straight.
        "names": {
            "Turn 8": "Back Straight",
            "Turn 9": "Back Straight",
            "Turn 10A": "Turn 10a",
            "Turn 10B": "Turn 10b",
        },
        "front": "Front Straight",
    },
    "okayama full": {
        "names": {
            "Hairpin Corner": "Hairpin",
            "Revolver Corner": "Revolver",
            "Piper Corner": "Piper",
            "Redman Corner": "Redman",
            "Hobbs Corner": "Hobbs",
            "Mike Knight Corner": "Mike Knight",
        },
        "straights": {"Attwood Curve": "Back Straight"},
        "front": "Main Straight",
    },
    "virginia 2022 full": {
        "names": {
            "Nascar Bend": "NASCAR Bend",
            "Turn 4b": "Left Hook",
            "Turn 5a": "The Snake",
            "Snake": "The Snake",
            "Turn 8a": "Climbing Esses",
            "Turn 8b": "Climbing Esses",
            "Turn 9": "Climbing Esses",
        },
        "skip": [("Turn 18", 0.049)],  # lies on top of Horseshoe
        "front": "Front Straight",
    },
    "virginia 2022 north": {
        "skip": [("Front Straight", 0.813)],  # too short to read
        "front": "Front Straight",
    },
    "montreal": {
        "names": {
            "T3/T4": "Turns 3-4",
            "T6/T7": "Turns 6-7",
            "T8/T9": "Turns 8-9",
            "T14 - Wall of Champions": "Wall of Champions",
        },
    },
    "algarve gp": {"skip": [("Turn 4", 0.049)]},  # a second Turn 4, before Turn 1
    "mexicocity gp": {"front": "Main Straight"},
}

# ASCII transliterations and known misspellings in the source data, on any track.
NAME_FIXES = {
    "Hoheneichen": "Hocheichen",
    "Quiddelbacher Hoehe": "Quiddelbacher Höhe",
    "Fuchsroehre": "Fuchsröhre",
    "ExMuehle": "Ex-Mühle",
    "Ex-Muehle": "Ex-Mühle",
    "Bruennchen": "Brünnchen",
    "Hedwigshoehe": "Hedwigshöhe",
    "Doettinger Hoehe": "Döttinger Höhe",
    "Schwedenkreutz": "Schwedenkreuz",
    "Suedkurve": "Südkurve",
    "Wuerth": "Würth",
    "Nuerburgring": "Nürburgring",
    "Hasseroeder": "Hasseröder",
    "Chateaou d'Eau": "Château d'Eau",
    "Complexe du Lycee": "Complexe du Lycée",
}

# Named straights the source lists among the turns.
STRAIGHTS = {"Döttinger Höhe"}

# Lap lengths the source leaves out, in metres.
LENGTHS = {"adelaide": 3220}


def pretty_name(name: str) -> str:
    name = NAME_FIXES.get(name, name)
    m = re.fullmatch(r"T(\d+[a-d]?)", name, re.IGNORECASE)
    if m:
        return f"Turn {m.group(1)}"
    if name.isupper() and len(name) > 3:
        return name.title()
    return name


def features(slug: str, data: dict) -> list[dict]:
    """Corners and straights in lap order, under our names (None if unnamed).

    A corner without an end is dropped, unless the layout has no ends at all: then
    each is given a nominal length around its apex.
    """
    spec = LAYOUTS.get(slug, {})
    length = data.get("length") or LENGTHS.get(slug)
    turns = data.get("turn") or []
    apex_only = all(t.get("end") is None for t in turns)

    feats = []
    for kind, items in (("turn", turns), ("straight", data.get("straight") or [])):
        for item in items:
            start, end = item.get("start"), item.get("end")
            if apex_only and kind == "turn":
                start = item["marker"] - APEX_HALF_M / length
                end = item["marker"] + APEX_HALF_M / length
            if start is None or end is None or end <= start:
                continue
            name = pretty_name(str(item.get("name") or "").strip()) or None
            if (name, start) in spec.get("skip", []):
                continue
            name = spec.get("names", {}).get(name, name)
            straight = kind == "straight" or name in STRAIGHTS or "Straight" in (name or "")
            feats.append({"name": name, "start": start, "end": end, "straight": straight})
    feats.sort(key=lambda f: f["start"])

    # One name, one section; where two overlap, the first keeps its measured end.
    out = []
    for f in feats:
        if out and f["name"] and out[-1]["name"] == f["name"]:
            out[-1]["end"] = max(out[-1]["end"], f["end"])
            continue
        if out:
            f["start"] = max(f["start"], out[-1]["end"])
        if f["end"] > f["start"]:
            out.append(f)
    return out


def build_sections(slug: str, data: dict) -> list[dict]:
    spec = LAYOUTS.get(slug, {})
    length = data.get("length") or LENGTHS.get(slug)
    lead = LEAD_IN_M / length
    feats = features(slug, data)

    # The straight through the start/finish line has two ends: the lap's first and last sections.
    front = spec.get("front") or next(
        (f["name"] for f in (feats[-1], feats[0])
         if f["straight"] and (f["start"] <= 0.002 or f["end"] >= 0.99)), DEFAULT_FRONT)
    if feats[0]["name"] != front:
        feats.insert(0, {"name": front, "start": 0.0, "end": feats[0]["start"], "straight": True})
    if feats[-1]["name"] != front and feats[-1]["end"] < 1.0:
        feats.append({"name": front, "start": feats[-1]["end"], "end": 1.0, "straight": True})
    feats[0]["start"] = 0.0

    # Straights the source leaves unnamed, and named ones, run on to the next corner.
    spans = []
    for f, following in zip(feats, feats[1:] + [None]):
        until = following["start"] if following else 1.0
        spans.append(dict(f, end=until) if f["straight"] else f)
        named = spec.get("straights", {}).get(f["name"])
        if named:
            spans.append({"name": named, "start": f["end"], "end": until, "straight": True})

    # Bring each corner's name forward, over the straight or gap before it but not over a corner.
    for before, f in zip(spans, spans[1:]):
        if f["straight"] or not f["name"]:
            continue
        if before["straight"]:
            f["start"] = before["end"] = max(
                f["start"] - lead, (before["start"] + before["end"]) / 2)
        else:
            f["start"] = max(f["start"] - lead, before["end"])

    sections = [{"pct": round(s["start"], 3), "end": round(s["end"], 3), "name": s["name"]}
                for s in spans if s["name"]]
    return [s for s in sections if s["end"] > s["pct"]]


def shown_at(sections: list[dict], pct: float):
    """Mirrors TrackSectionSet.IndexAt."""
    current = None
    for s in sections:
        if s["pct"] <= pct:
            current = s
    return current["name"] if current and pct <= current.get("end", 1.0) else None


def problems(slug: str, data: dict, sections: list[dict]) -> list[str]:
    found = []
    for f in features(slug, data):
        # The next corner's name may take over up to halfway along a straight.
        along = 0.25 if f["straight"] else 0.5
        shown = shown_at(sections, f["start"] + along * (f["end"] - f["start"]))
        if shown != f["name"]:
            found.append(f"{slug}: shows '{shown}' in the middle of '{f['name']}'")
    for s in sections:
        if len(s["name"]) > MAX_NAME_LENGTH or not s["name"].isprintable():
            found.append(f"{slug}: unusable name {s['name']!r}")
    used = {f["name"] for f in features(slug, data)}
    for corner in LAYOUTS.get(slug, {}).get("straights", {}):
        if corner not in used:
            found.append(f"{slug}: no corner '{corner}' for the straight after it")
    return found


def source_label(data: dict) -> str:
    label = "lovely-track-data"
    if all(t.get("end") is None for t in data["turn"]):
        label += " (corner ends estimated)"
    return label


def write_catalog(d: dict) -> None:
    def jstr(s):
        return json.dumps(s, ensure_ascii=False)

    lines = ["{", '  "_readme": [']
    for i, s in enumerate(d["_readme"]):
        lines.append(f"    {jstr(s)}" + ("," if i < len(d["_readme"]) - 1 else ""))
    lines += ["  ],", f'  "_upstream": {jstr(d["_upstream"])},', '  "tracks": [']
    for ti, t in enumerate(d["tracks"]):
        lines.append("    {")
        lines.append(f'      "track": {jstr(t["track"])},')
        lines.append(f'      "source": {jstr(t["source"])},')
        lines.append(f'      "match": [{", ".join(jstr(m) for m in t["match"])}],')
        lines.append(f'      "configs": [{", ".join(jstr(c) for c in t["configs"])}],')
        lines.append('      "sections": [')
        for si, s in enumerate(t["sections"]):
            comma = "," if si < len(t["sections"]) - 1 else ""
            lines.append(f'        {{ "pct": {s["pct"]:.3f}, "end": {s["end"]:.3f}, '
                         f'"name": {jstr(s["name"])} }}{comma}')
        lines.append("      ]")
        lines.append("    }" + ("," if ti < len(d["tracks"]) - 1 else ""))
    lines += ["  ]", "}"]
    CATALOG.write_text("\n".join(lines) + "\n", encoding="utf-8")


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--data-dir", required=True,
                    help="lovely-track-data's data directory, in a git clone of it")
    args = ap.parse_args()
    data_dir = Path(args.data_dir).resolve()

    manifest = json.loads((data_dir / "manifest.json").read_text(encoding="utf-8"))
    lovely = {}
    for e in manifest["tracks"]["iracing"]:
        f = (data_dir / e["path"]).resolve()
        if f.is_relative_to(data_dir) and f.exists():
            lovely[e["trackId"]] = json.loads(f.read_text(encoding="utf-8"))

    catalog = json.loads(CATALOG.read_text(encoding="utf-8"))
    catalog["_upstream"] = subprocess.run(
        ["git", "-C", str(data_dir), "rev-parse", "HEAD"],
        check=True, capture_output=True, text=True).stdout.strip()

    errors = []

    def rebuild(entry: dict, slug: str, source: str) -> None:
        entry["sections"] = build_sections(slug, lovely[slug])
        entry["source"] = source
        errors.extend(problems(slug, lovely[slug], entry["sections"]))

    kept = []
    for entry in catalog["tracks"]:
        first = entry["match"][0]
        slug = ENTRY_SLUGS.get(entry["track"]) or (first[1:] if first.startswith("=") else None)
        if slug in PROVISIONAL and slug not in lovely:
            slug, _, _ = PROVISIONAL[slug]
            rebuild(entry, slug, f"lovely-track-data (provisional: positions from '{slug}')")
        elif slug in lovely:
            rebuild(entry, slug, source_label(lovely[slug]))
        else:
            kept.append(entry["track"])

    sys.path.insert(0, str(ROOT / "tools"))
    from validate_track_catalog import resolve

    added = []

    def add(track: str, match: list[str], slug: str, source: str) -> None:
        entry = {"track": track, "match": match, "configs": []}
        rebuild(entry, slug, source)
        catalog["tracks"].append(entry)
        added.append(track)

    known = {m for t in catalog["tracks"] for m in t["match"]}
    for slug, (old, track, match) in PROVISIONAL.items():
        if "=" + slug not in known and slug not in lovely:
            add(track, match, old, f"lovely-track-data (provisional: positions from '{old}')")
    for slug, data in sorted(lovely.items()):
        named = [t for t in data.get("turn") or [] if t.get("name")]
        if len(named) < 4 or "=" + slug in known:
            continue
        if slug in OWN_ENTRY or not resolve(catalog["tracks"], slug, data.get("name", "")):
            add(data["name"], ["=" + slug], slug, source_label(data))

    print(f"upstream {catalog['_upstream']}")
    print(f"{len(catalog['tracks'])} entries; added: {', '.join(added) or 'none'}; "
          f"left alone (no upstream layout): {', '.join(kept) or 'none'}")
    if errors:
        print("\nNOT WRITTEN:\n  " + "\n  ".join(errors))
        return 1
    write_catalog(catalog)
    return 0


if __name__ == "__main__":
    sys.exit(main())
