"""B23: source integration and existing bundle inventory (runtime covered separately)."""
from pathlib import Path
import json
import struct
import unittest
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[2]
LMH = ROOT / "LetMeHatch"


class MaleCloneTextureContract(unittest.TestCase):
    def test_bundle_has_exact_24_cp_paths_with_correct_case(self):
        folder = LMH / "data/Integrations"
        mapping = {"Texture": "Adult.png", "BabyTexture": "Baby.png",
                   "HarvestedTexture": "Harvested.png", "ShopTexture": "shop.png"}
        expected = set()
        for pack in sorted(folder.iterdir()):
            for animal, entry in json.loads((pack / "content.json").read_text()).items():
                data = entry.get("CloneConfig", {}).get("AnimalData", {})
                for key, name in mapping.items():
                    if str(data.get(key)).lower() != "cp":
                        continue
                    path = pack / "textures" / animal / name
                    self.assertIn(name, [p.name for p in path.parent.iterdir()])
                    expected.add(path)
                    raw = path.read_bytes()
                    self.assertEqual(raw[:8], b"\x89PNG\r\n\x1a\n")
                    width, height = struct.unpack(">II", raw[16:24])
                    if key == "ShopTexture":
                        rect = data["ShopSourceRect"]
                        self.assertGreaterEqual(width, rect["X"] + rect["Width"])
                        self.assertGreaterEqual(height, rect["Y"] + rect["Height"])
                    else:
                        frame = 32 if animal == "Ostrich" else 16
                        self.assertGreaterEqual(width, 4 * frame)
                        self.assertGreaterEqual(height, 4 * frame)
                        self.assertEqual(width % frame, 0)
                        self.assertEqual(height % frame, 0)
        self.assertEqual(len(expected), 24)
        self.assertEqual(expected, set(folder.rglob("*.png")))

    def test_release_and_portable_test_share_real_embed_declaration(self):
        targets = ET.parse(ROOT / "Directory.Build.targets").getroot()
        resources = targets.findall(".//EmbeddedResource")
        self.assertEqual(len(resources), 1)
        self.assertEqual(resources[0].attrib["Include"], "$(_LmhIntegrationRoot)/**/*.png")
        self.assertEqual(resources[0].findtext("LogicalName"),
                         "LMH.Integration/%(RecursiveDir)%(Filename)%(Extension)")
        roots = [p.text for p in targets.findall(".//_LmhIntegrationRoot")]
        self.assertEqual(roots, ["data/Integrations", "../../LetMeHatch/data/Integrations"])
        loader = (LMH / "Breeding/BreedingDataLoader.cs").read_text()
        self.assertIn("GetManifestResourceNames()", loader)
        self.assertIn("EmbeddedTextFiles.Files", loader)
        self.assertIn("IntegrationPackMaterializer.Publish(", loader)
        self.assertNotIn('File.WriteAllText(Path.Combine(dir, "default.json")', loader)

    def test_loader_registered_and_cp_seeded_before_bookkeeping(self):
        pipeline = (LMH / "Infrastructure/Content/LetMeHatchContentPipeline.cs").read_text()
        self.assertEqual(pipeline.count("yield return new MaleCloneTextureLoader()"), 1)
        self.assertEqual(pipeline.count("yield return new DynamicCloneObjectTextureLoader("), 1)
        adapter = (LMH / "Infrastructure/ApplicationAdapters/FarmAnimalsAssetEditsAdapter.cs").read_text()
        for field in ("Texture", "BabyTexture", "HarvestedTexture", "ShopTexture"):
            self.assertIn(f"placeholder.{field} = configured.{field}", adapter)
        loader = (LMH / "Infrastructure/Content/Loaders/MaleCloneTextureLoader.cs").read_text()
        self.assertIn("c.Textures.TryGetValue(route.Type", loader)
        self.assertIn("MaleCloneTexturePolicy.FindPackFile", loader)
        self.assertIn("pack.ModContent.Load<Texture2D>(path)", loader)
        self.assertIn("!MaleCloneTexturePolicy.IsVirtual(fallback)", loader)
        self.assertIn("return Copy(source)", loader)
