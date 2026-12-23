from pathlib import Path
import sys
import unittest

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))
from verify_r1_eiw import check, NORMAL, DEBUG


class CurrentR1Inventory(unittest.TestCase):
    def setUp(self):
        self.normal = (ROOT / NORMAL).read_text()
        self.debug = (ROOT / DEBUG).read_text()

    def test_current_inventory(self):
        self.assertEqual(check(self.normal, self.debug), [])

    def test_action_rename_or_duplicate_cannot_pass(self):
        self.assertTrue(check(self.normal.replace('optionId: "wildAnimals.openEditor"', 'optionId: "wrong"'), self.debug))
        self.assertTrue(check(self.normal.replace('root.Action(', 'page.Action(', 1), self.debug))

    def test_missing_option_or_link_cannot_pass(self):
        self.assertTrue(check(self.normal.replace('optionId: "general.progressionMode"', 'optionId: "general.changed"'), self.debug))
        self.assertTrue(check(self.normal.replace('root.Link("prices"', 'root.Link("items"'), self.debug))

    def test_dev_guard_and_page_removal_cannot_pass(self):
        self.assertTrue(check(self.normal, self.debug.replace('layout.Page("debug.monsters"', 'layout.Page("debug.changed"')))
        self.assertTrue(check(self.normal, self.debug.removeprefix("#if WEGG_DEV\n")))
        self.assertTrue(check(self.normal.replace('#if WEGG_DEV\n            root.Link', '#if OTHER\n            root.Link'), self.debug))
