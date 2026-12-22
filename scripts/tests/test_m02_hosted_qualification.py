"""Regression checks for the B01 local evidence contract and workflow projection."""
import importlib.util
from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[2]
SPEC = importlib.util.spec_from_file_location("m02", ROOT / "scripts/m02_hosted_qualification.py")
m02 = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(m02)


class M02ContractTests(unittest.TestCase):
    def test_artifacts_unique_per_host_node_and_attempt(self):
        names = {m02.artifact(p, j, 4, 1) for p in m02.HOSTS for j in m02.JOBS}
        self.assertEqual(len(names), 12)
        self.assertFalse(names & {m02.artifact(p, j, 4, 2)
                                  for p in m02.HOSTS for j in m02.JOBS})
        with self.assertRaises(ValueError):
            m02.artifact("other", "test_pure", 4, 1)

    def test_host_receipt_refuses_wrong_identity_and_trust(self):
        graph = {"graph_sha256": "g"}
        job = {"node": "test_pure"}
        host = {"kind": "devtool.dn02-dotnet-host", "sdk_version": m02.SDK,
                "verified_runtimes": [{"family": "Microsoft.NETCore.App", "version": m02.RUNTIME}],
                "installed_versions_checked": True, "authenticated_host": False,
                "release_qualified": False, "source_commit": "s", "graph_sha256": "g",
                "node": "test_pure", "run_id": "4", "attempt": 1}
        m02.verify_host(host, graph, job, "s", 4, 1)
        for field, value in [("sdk_version", "10.0.101"), ("attempt", 2),
                             ("source_commit", "wrong"), ("release_qualified", True),
                             ("authenticated_host", True), ("verified_runtimes", [])]:
            with self.subTest(field=field), self.assertRaises(ValueError):
                m02.verify_host({**host, field: value}, graph, job, "s", 4, 1)

    def test_workflow_chains_and_always_gate(self):
        source = (ROOT / ".github/workflows/devtool-m02-hosted-native-dag.yml").read_text()
        for p in m02.HOSTS:
            prior = None
            for j in m02.JOBS:
                key = m02.key(p, j)
                block = source.split(f"  {key}:\n", 1)[1].split("\n  ", 1)[0]
                # Verify the explicit dependency in the complete node block.
                start = source.index(f"  {key}:\n")
                tail = source[start:].splitlines()
                stop = next((i for i, line in enumerate(tail[1:], 1)
                             if line.startswith("  ") and not line.startswith("    ")), len(tail))
                block = "\n".join(tail[:stop])
                self.assertIn(f"      profile: {p}", block)
                self.assertIn(f"      job: {j}", block)
                if prior:
                    self.assertIn(f"    needs: [{prior}]", block)
                    self.assertIn(f"      parent: {prior}", block)
                else:
                    self.assertNotIn("needs:", block)
                prior = key
        self.assertIn("if: always()", source)
        self.assertIn('len(n)==12', source)
        self.assertIn("merge-multiple: false", source)


if __name__ == "__main__":
    unittest.main()
