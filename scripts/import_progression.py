"""Import Japanese MH3G quest ranks from an Athena MH3U-ASS checkout (see docs/PROGRESSION.md)."""
import csv
import json
import sys
import unicodedata
from pathlib import Path


def rows(path):
    with path.open(encoding="utf-8-sig", newline="") as stream:
        return [row for row in csv.reader(stream) if row and not row[0].startswith("#")]


def key(name):
    return unicodedata.normalize("NFKC", name)


ALIASES = {"バギィフォールド": "バギィコイル", "ジンオウコイル": "ジンオウフォールド",
           "天城・真【鉢金】": "天城・真【陣笠】", "天城・極【鉢金】": "天城・極【陣笠】"}
CEADEUS_ONLY = {"湾曲した龍角", "大海龍の鱗", "大海龍の甲皮", "大海龍の鎧毛"}
JHEN_HIGH = {"峯山龍の上蒼鱗", "峯山龍の堅岩殻", "峯山龍の上腕甲", "猛々しい龍鋭牙"}
JHEN_G = {"峯山龍の重蒼鱗", "峯山龍の重岩殻", "峯山龍の重腕甲"}


def routes(name, village, port, recipes, event_materials):
    # Apply a material restriction only when every production recipe needs it.
    def needs(predicate):
        return all(any(predicate(material) for material in recipe) for recipe in recipes)

    # Routes are (village, port/HR, optional unlocks). Combine independent material
    # requirements before removing dominated routes, e.g. Abyss legs need *both* rare species.
    def route(village=0, port=0, special=None):
        return village, port, frozenset([special] if special else [])

    if name in {"エスカドラスケル", "エスカドラスクレ"}:
        port = 5  # The event Alatreon can also yield the high-rank gem.
    candidates = set()
    if village != 99:
        candidates.add(route(village=village))
    if port != 99:
        candidates.add(route(port=port))

    def require(*alternatives):
        nonlocal candidates
        candidates = {(max(v, av), max(p, ap), flags | extra)
                      for v, p, flags in candidates for av, ap, extra in alternatives}

    if name in {"剣聖のピアス", "増弾のピアス"}:
        require(route(port=7, special="Arena"))
    if needs(event_materials.__contains__):
        require(route(port=port, special="Event"))
    if needs(JHEN_G.__contains__):
        require(route(port=8, special="Event"))
    if needs(lambda m: m.startswith("煌黒龍") or m in {"天をつらぬく角", "砕けた天角"}):
        require(route(village=11), route(port=5, special="Event"))
    if needs(lambda m: m.startswith("月迅竜") or m == "朧月の欠片"):
        require(route(port=40), route(port=8, special="Event"))
    if needs(lambda m: m.startswith("冥海竜")):
        require(route(port=70), route(port=8, special="Event"))
    if needs(lambda m: m.startswith("霊山龍") or m in {"霊水晶", "神々しい龍牙", "大地の龍神玉"}):
        # The shared fang and gem also drop in the regular-species G event.
        require(route(port=8, special="SandFestival"), route(port=8, special="Event"))
    if needs(CEADEUS_ONLY.__contains__):
        require(route(village=5))
    if needs(JHEN_HIGH.__contains__):
        require(route(village=7), route(port=8, special="Event"))

    result = []
    for v, p, flags in sorted(candidates, key=lambda x: (x[1], x[0], sorted(x[2]))):
        if any((av, ap, extra) != (v, p, flags) and av <= v and ap <= p and extra <= flags
               for av, ap, extra in candidates):
            continue
        entry = {}
        if v:
            entry["village"] = v
        if p:
            entry["port"] = p
        if flags:
            special, = flags
            entry["special"] = special
        result.append(entry)
    return result


def import_items(path, source, events, armor):
    items = json.loads(path.read_text(encoding="utf-8"))
    for item in items:
        name = key(item["name"])
        row = source.pop(ALIASES.get(name, name))
        if armor:
            part, row = row
            if part != item["part"]:
                raise ValueError(f"Armor mismatch: {name}")
            port, village = map(int, row[5:7])
            recipes = [row[24:32:2]]
        else:
            port, village = map(int, row[3:5])
            recipes = [recipe for recipe in (row[9:17:2], row[17:25:2]) if any(recipe)]
            if not recipes:
                raise ValueError(f"No decoration recipe: {name}")
        item["routes"] = routes(name, village, port, recipes, events)
        if not item["routes"]:
            raise ValueError(f"No route: {name}")
    if source:
        raise ValueError(f"Unmatched source entries: {list(source)}")
    return items


if __name__ == "__main__":
    source_dir = Path(sys.argv[1]) / "Athena's ASS MH3G" / "Data"
    data = Path(__file__).resolve().parents[1] / "src/Mh3gSim.Core/Data"
    event_items = {row[1] for row in rows(source_dir / "components.txt") if {"Event", "jEvent"}.intersection(row[2:])}
    armors = {key(row[0]): (part, row) for file, part in zip(("head", "body", "arms", "waist", "legs"), "頭胴腕腰脚")
              for row in rows(source_dir / (file + ".txt"))}
    decorations = {key(row[0]): row for row in rows(source_dir / "decorations.txt")}
    armor_path, deco_path = data / "armors.json", data / "decorations.json"
    outputs = {armor_path: import_items(armor_path, armors, event_items, True),
               deco_path: import_items(deco_path, decorations, event_items, False)}
    for path, items in outputs.items():
        with path.open("w", encoding="utf-8", newline="\n") as stream:
            stream.write("[\n" + ",\n".join(json.dumps(item, ensure_ascii=False) for item in items) + "\n]\n")
        print(f"{path.name}: {len(items)}")
