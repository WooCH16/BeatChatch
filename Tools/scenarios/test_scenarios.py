"""Tests for scenarios.py. Run: python -I Tools/scenarios/test_scenarios.py"""
import json
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import scenarios as sc  # noqa: E402


def write(root, rel, text):
    p = root / rel
    p.parent.mkdir(parents=True, exist_ok=True)
    p.write_text(text, encoding="utf-8")
    return p


class ScenarioCacheTests(unittest.TestCase):
    def setUp(self):
        self._tmp = tempfile.TemporaryDirectory()
        self.root = Path(self._tmp.name)
        self.cache = self.root / "cache.json"
        beat = "Assets/_Project/Scripts/Beat/"
        write(self.root, beat + "A.cs", "class A { B b; }")
        write(self.root, beat + "B.cs", "class B { }")
        write(self.root, beat + "C.cs", "class C { }")          # nothing refers to it
        write(self.root, "Assets/_Project/Data/x.asset", "x: 1")
        write(self.root, "Assets/_Project/Tests/Editor/ATests.cs",
              'namespace N.Tests { class ATests { [Test] void T() { A a; var p = "Assets/_Project/Data/x.asset"; } } }')
        write(self.root, "Assets/_Project/Tests/Editor/PureTests.cs",
              "namespace N.Tests { class PureTests { [Test] void T() { B b; } } }")
        write(self.root, "Assets/_Project/Tests/Editor/SceneTests.cs",
              "namespace N.Tests { class SceneTests { [Test] void T() { EditorSceneManager.OpenScene(x); } } }")
        write(self.root, "Assets/_Project/Scenes/s.unity", "scene: 1")
        write(self.root, "play/h.txt", "int idx = @@idx@@;")
        self.manifest = {"play": [{
            "id": "play:one", "harness": "play/h.txt", "params": {"idx": 3}, "expect": "OK \\d+",
            "watches": ["Assets/_Project/Scripts/Beat/C.cs", "play/h.txt"]}]}

    def tearDown(self):
        self._tmp.cleanup()

    def states(self):
        found = sc.discover(self.root, self.manifest)
        cache = sc.load_cache(self.cache)
        return {s["id"]: (st, ch) for s, st, ch in sc.status(self.root, found, cache)}

    def mark(self, *ids):
        sc.mark(self.root, self.manifest, self.cache, list(ids))

    def test_everything_is_new_until_it_has_passed(self):
        st = self.states()
        self.assertEqual({"edit:ATests", "edit:PureTests", "edit:SceneTests", "play:one"}, set(st))
        self.assertTrue(all(v[0] == "new" for v in st.values()))

    def test_a_scenario_that_passed_is_fresh_while_nothing_it_watches_changed(self):
        self.mark("edit:ATests", "play:one")
        st = self.states()
        self.assertEqual("fresh", st["edit:ATests"][0])
        self.assertEqual("fresh", st["play:one"][0])
        self.assertEqual("new", st["edit:PureTests"][0])

    def test_changing_a_script_the_test_reaches_only_stales_what_reaches_it(self):
        self.mark("edit:ATests", "edit:PureTests", "play:one")
        write(self.root, "Assets/_Project/Scripts/Beat/B.cs", "class B { int x; }")   # A refers to B, and so does PureTests
        st = self.states()
        self.assertEqual("stale", st["edit:ATests"][0])
        self.assertEqual("stale", st["edit:PureTests"][0])
        self.assertEqual("fresh", st["play:one"][0])
        self.assertIn("Assets/_Project/Scripts/Beat/B.cs", st["edit:ATests"][1])

    def test_a_script_nothing_refers_to_changes_nothing_for_tests(self):
        self.mark("edit:ATests")
        write(self.root, "Assets/_Project/Scripts/Beat/C.cs", "class C { int y; }")
        self.assertEqual("fresh", self.states()["edit:ATests"][0])

    def test_an_asset_named_in_the_test_stales_it(self):
        self.mark("edit:ATests", "edit:PureTests")
        write(self.root, "Assets/_Project/Data/x.asset", "x: 2")
        st = self.states()
        self.assertEqual("stale", st["edit:ATests"][0])
        self.assertEqual("fresh", st["edit:PureTests"][0], "a test that never names an asset does not watch it")

    def test_a_test_that_opens_scenes_watches_the_asset_folders(self):
        self.mark("edit:SceneTests")
        write(self.root, "Assets/_Project/Scenes/s.unity", "scene: 2")
        self.assertEqual("stale", self.states()["edit:SceneTests"][0])

    def test_a_type_only_named_in_a_comment_or_a_string_is_not_a_dependency(self):
        write(self.root, "Assets/_Project/Scripts/Beat/D.cs", "class D { }")
        write(self.root, "Assets/_Project/Tests/Editor/QuietTests.cs",
              'class QuietTests { [Test] void T() { /* D is mentioned here */ var s = "D"; // and D here\n B b; } }')
        self.mark("edit:QuietTests")
        write(self.root, "Assets/_Project/Scripts/Beat/D.cs", "class D { int z; }")
        self.assertEqual("fresh", self.states()["edit:QuietTests"][0])
        write(self.root, "Assets/_Project/Scripts/Beat/B.cs", "class B { int w; }")
        self.assertEqual("stale", self.states()["edit:QuietTests"][0], "B is really used")

    def test_a_file_that_is_no_longer_watched_does_not_stale_it_but_a_newly_watched_one_does(self):
        self.mark("play:one")
        self.manifest["play"][0]["watches"] = ["play/h.txt"]          # C.cs dropped from the list
        self.assertEqual("fresh", self.states()["play:one"][0])
        self.manifest["play"][0]["watches"] = ["play/h.txt", "Assets/_Project/Scripts/Beat/B.cs"]   # B.cs added
        st = self.states()["play:one"]
        self.assertEqual("stale", st[0])
        self.assertEqual(["Assets/_Project/Scripts/Beat/B.cs"], st[1])

    def test_touching_a_file_without_changing_it_keeps_it_fresh(self):
        self.mark("edit:ATests")
        p = self.root / "Assets/_Project/Scripts/Beat/B.cs"
        p.write_text(p.read_text(encoding="utf-8"), encoding="utf-8")   # new mtime, same bytes
        self.assertEqual("fresh", self.states()["edit:ATests"][0])

    def test_a_play_scenario_watches_the_files_it_lists_and_its_harness(self):
        self.mark("play:one")
        write(self.root, "play/h.txt", "int idx = @@idx@@; // changed")
        self.assertEqual("stale", self.states()["play:one"][0])

    def test_verify_marks_only_when_the_log_line_matches_the_expectation(self):
        self.assertFalse(sc.verify(self.root, self.manifest, self.cache, "play:one", "FAIL 3"))
        self.assertEqual("new", self.states()["play:one"][0])
        self.assertTrue(sc.verify(self.root, self.manifest, self.cache, "play:one", "log OK 12 done"))
        self.assertEqual("fresh", self.states()["play:one"][0])

    def test_show_fills_in_the_parameters(self):
        self.assertEqual("int idx = 3;", sc.show(self.root, self.manifest, "play:one").splitlines()[0])

    def test_common_watches_apply_to_every_play_scenario(self):
        self.manifest["common_watches"] = ["Assets/_Project/Scripts/Beat/B.cs"]
        self.mark("play:one")
        write(self.root, "Assets/_Project/Scripts/Beat/B.cs", "class B { int q; }")
        st = self.states()["play:one"]
        self.assertEqual("stale", st[0])
        self.assertEqual(["Assets/_Project/Scripts/Beat/B.cs"], st[1])

    def test_each_expands_one_scenario_per_entry(self):
        self.manifest = {"play": [{
            "id": "play:a:{name}", "harness": "play/h.txt", "params": {"idx": "{idx}"}, "expect": "{name}",
            "each": [{"name": "x", "idx": 0}, {"name": "y", "idx": 1}], "watches": ["play/h.txt"]}]}
        found = {s["id"]: s for s in sc.discover(self.root, self.manifest) if s["kind"] == "play"}
        self.assertEqual({"play:a:x", "play:a:y"}, set(found))
        self.assertEqual(1, found["play:a:y"]["params"]["idx"])

    def test_forget_makes_a_scenario_run_again(self):
        self.mark("edit:ATests")
        sc.forget(self.cache, ["edit:ATests"])
        self.assertEqual("new", self.states()["edit:ATests"][0])

    def test_a_type_is_found_by_its_declaration_not_only_by_its_file_name(self):
        # Several types live in one file: the test reaches Kind through a file that is not called Kind.cs.
        write(self.root, "Assets/_Project/Scripts/Beat/Runner.cs", "enum Kind { X } struct Timing { } class Runner { }")
        write(self.root, "Assets/_Project/Tests/Editor/KindTests.cs",
              "class KindTests { [Test] void T() { var k = Kind.X; } }")
        self.mark("edit:KindTests")
        write(self.root, "Assets/_Project/Scripts/Beat/Runner.cs", "enum Kind { X, Y } struct Timing { } class Runner { }")
        self.assertEqual("stale", self.states()["edit:KindTests"][0])

    def test_a_meta_file_of_a_watched_asset_counts(self):
        # An import setting (scale, clips) lives in the .meta next to the asset.
        write(self.root, "Assets/_Project/Art/Map/m.glb", "bytes")
        write(self.root, "Assets/_Project/Art/Map/m.glb.meta", "scale: 1")
        write(self.root, "Assets/_Project/Tests/Editor/MapTests.cs",
              "class MapTests { [Test] void T() { AssetDatabase.LoadAssetAtPath(x); } }")
        self.mark("edit:MapTests")
        write(self.root, "Assets/_Project/Art/Map/m.glb", "bytes2")
        self.assertEqual("stale", self.states()["edit:MapTests"][0], "the map folder is watched")
        self.mark("edit:MapTests")
        write(self.root, "Assets/_Project/Art/Map/m.glb.meta", "scale: 2")
        self.assertEqual("stale", self.states()["edit:MapTests"][0])

    def test_a_script_meta_file_does_not_count(self):
        self.mark("edit:ATests")
        write(self.root, "Assets/_Project/Scripts/Beat/B.cs.meta", "guid: 1")
        self.assertEqual("fresh", self.states()["edit:ATests"][0])

    def test_a_watched_file_that_was_deleted_stales_the_scenario(self):
        self.mark("play:one")
        (self.root / "Assets/_Project/Scripts/Beat/C.cs").unlink()
        st = self.states()["play:one"]
        self.assertEqual("stale", st[0])
        self.assertEqual(["Assets/_Project/Scripts/Beat/C.cs"], st[1])

    def test_a_glob_that_lost_a_file_stales_the_scenario(self):
        write(self.root, "Assets/_Project/Data/m/a.asset", "a")
        write(self.root, "Assets/_Project/Data/m/b.asset", "b")
        self.manifest["play"][0]["watches"] = ["Assets/_Project/Data/m/*.asset", "play/h.txt"]
        self.mark("play:one")
        (self.root / "Assets/_Project/Data/m/b.asset").unlink()
        self.assertEqual("stale", self.states()["play:one"][0])

    def test_full_test_name_includes_the_namespace(self):
        found = {s["id"]: s for s in sc.discover(self.root, self.manifest)}
        self.assertEqual("N.Tests.ATests", found["edit:ATests"]["full_name"])


if __name__ == "__main__":
    unittest.main()
