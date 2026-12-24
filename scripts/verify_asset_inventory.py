"""B31: validate shipped PNG dimensions, registrations and static local crop references."""
from pathlib import Path
import json
import re
import struct
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]


def png_size(path):
    with path.open("rb") as f:
        header = f.read(33)
    if len(header) != 33 or header[:16] != b"\x89PNG\r\n\x1a\n\x00\x00\x00\x0dIHDR":
        raise ValueError(f"Invalid PNG header: {path}")
    width, height = struct.unpack(">II", header[16:24])
    if not (0 < width <= 2**31-1 and 0 < height <= 2**31-1):
        raise ValueError(f"Invalid PNG dimensions: {path}")
    return width, height


def enum_members(source, name):
    match = re.search(r"\benum\s+" + re.escape(name) + r"\s*\{([^}]+)\}", source)
    if not match:
        raise ValueError(f"Missing asset enum: {name}")
    return [x.strip() for x in match[1].split(",") if x.strip()]


def check_rect(size, rect):
    w, h = size
    x, y, rw, rh = (rect[k] for k in ("X", "Y", "Width", "Height"))
    return x >= 0 and y >= 0 and rw > 0 and rh > 0 and x + rw <= w and y + rh <= h


def verify(root=ROOT):
    images, disk, errors = {}, {}, []
    for mod in ("EggsInWild", "RoosterControl", "LetMeHatch"):
        for base in (root / mod / "assets", root / mod / "data"):
            if not base.exists():
                continue
            for path in sorted(base.rglob("*")):
                relative = path.relative_to(root).as_posix()
                key = relative.casefold()
                if key in disk and disk[key] != path:
                    errors.append(f"Case collision: {disk[key]} / {relative}")
                disk[key] = path
                if path.is_symlink():
                    errors.append(f"Unexpected symlink: {relative}")
                if path.is_file() and path.suffix.lower() == ".png":
                    try:
                        images[relative] = png_size(path)
                    except ValueError as exc:
                        errors.append(str(exc))

    registrations = [
        ("EggsInWild", "WeggObjectTexture", "objects", "png", "objects"),
        ("EggsInWild", "WeggBigCraftableTexture", "bigcraftables", "png", "bigcraftables"),
        ("EggsInWild", "WeggMiscTexture", "misc", "png", "misc"),
        ("EggsInWild", "WeggMineMap", "mines", "tmx", "Maps/Mines"),
        ("EggsInWild", "WeggMineTexture", "mines", "png", "Maps/Mines"),
        ("EggsInWild", "WeggMonsterTexture", "mines", "png", "Characters/Monsters"),
        ("RoosterControl", "Textures", "Textures", "png", "roosters"),
    ]
    names = set()
    count = 0
    for mod, enum, folder, ext, prefix in registrations:
        source = root / mod / ("Infrastructure/Assets/WeggBoafAssets.cs" if mod == "EggsInWild" else "Enums.cs")
        for member in enum_members(source.read_text(), enum):
            name = f"{prefix}/{member}".casefold()
            if name in names:
                errors.append(f"Duplicate virtual asset: {name}")
            names.add(name)
            relative = f"{mod}/assets/{folder}/{member}.{ext}"
            actual = disk.get(relative.casefold())
            if actual is None or not actual.is_file():
                errors.append(f"Missing registered asset: {relative}")
            count += 1

    crops = 0
    for path in sorted((root / "EggsInWild/assets/mines").glob("*.tmx")):
        for tileset in ET.parse(path).getroot().iter("tileset"):
            for image in tileset.iter("image"):
                source = image.attrib["source"]
                if Path(source).name != source or "/" in source or "\\" in source:
                    errors.append(f"Unsafe TMX image path: {path.name}: {source}")
                    continue
                relative = (path.parent / source).relative_to(root).as_posix()
                size = images.get(relative)
                expected = (int(image.attrib["width"]), int(image.attrib["height"]))
                if size != expected:
                    errors.append(f"TMX image size mismatch: {relative}: {size} != {expected}")
                    continue
                tw, th = int(tileset.attrib["tilewidth"]), int(tileset.attrib["tileheight"])
                columns = int(tileset.attrib.get("columns", size[0] // tw))
                count_tiles = int(tileset.attrib.get("tilecount", columns * (size[1] // th)))
                if tw <= 0 or th <= 0 or columns <= 0 or columns * tw > size[0] or count_tiles > columns * (size[1] // th):
                    errors.append(f"TMX tile bounds: {path.name}: {source}")
                crops += 1

    pack = root / "LetMeHatch/data/Integrations/Vanilla Game"
    for animal, entry in json.loads((pack / "content.json").read_text()).items():
        for file in ("Adult.png", "Baby.png", "shop.png"):
            relative = (pack / "textures" / animal / file).relative_to(root).as_posix()
            if relative not in images:
                errors.append(f"Missing integration asset: {relative}")
            elif file == "shop.png":
                rect = entry["CloneConfig"]["AnimalData"]["ShopSourceRect"]
                if not check_rect(images[relative], rect):
                    errors.append(f"Invalid shop crop: {relative}: {rect}")
                crops += 1
    if errors:
        raise ValueError("\n".join(errors))
    return {"images": len(images), "registrations": count, "static_crop_or_sheet_checks": crops}


if __name__ == "__main__":
    print(json.dumps(verify(), sort_keys=True))
