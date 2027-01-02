import json
from pathlib import Path
import sqlite3
import tempfile
import unittest
import xml.etree.ElementTree as ET
import zipfile

import validate as v


class PackagedHostTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        self.range = "[17.9.0,19.0.0)"

    def candidate(self, *, version=v.VERSION, extra_dependency=None, missing_asset=None, extra_file=None):
        path = self.root / "candidate.nupkg"
        root = ET.Element("package", xmlns="http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd")
        meta = ET.SubElement(root, "metadata")
        for key, value in {"id": v.INQIVO, "version": version, "license": "LICENSE",
                           "readme": "INTERNAL-PACKAGE.md"}.items():
            ET.SubElement(meta, key).text = value
        group = ET.SubElement(ET.SubElement(meta, "dependencies"), "group", targetFramework="net10.0")
        dependencies = {v.SHARED: v.RANGE, v.HUB: v.RANGE}
        dependencies.update({"Umbraco.Cms." + name: self.range for name in
                             ("Core", "Infrastructure", "Web.Common", "Web.Website")})
        if extra_dependency:
            dependencies.update(extra_dependency)
        for package, version_range in dependencies.items():
            ET.SubElement(group, "dependency", id=package, version=version_range)
        with zipfile.ZipFile(path, "w") as archive:
            archive.writestr(v.INQIVO + ".nuspec", ET.tostring(root))
            for name in ("LICENSE", "INTERNAL-PACKAGE.md", f"lib/net10.0/{v.INQIVO}.dll"):
                archive.writestr(name, "fixture")
            for asset in v.FILES:
                if asset != missing_asset:
                    payload = json.dumps({"id": v.INQIVO, "version": v.VERSION,
                                          "extensions": [{"js": "/" + v.ASSETS + v.FILES[1]}]})
                    archive.writestr("staticwebassets/" + v.ASSETS + asset, payload)
            if extra_file:
                archive.writestr(extra_file, "unexpected")
        return path

    def test_valid_candidate(self):
        v.inspect_package(self.candidate(), self.range)

    def test_bad_version(self):
        with self.assertRaisesRegex(RuntimeError, "version"):
            v.inspect_package(self.candidate(version="1.0.0"), self.range)

    def test_missing_asset(self):
        with self.assertRaisesRegex(RuntimeError, "static asset"):
            v.inspect_package(self.candidate(missing_asset="public-form.css"), self.range)

    def test_no_management_dependency(self):
        with self.assertRaisesRegex(RuntimeError, "Management"):
            v.inspect_package(self.candidate(extra_dependency={"Umbraco.Cms.Api.Management": self.range}), self.range)

    def test_no_sibling_dependency(self):
        with self.assertRaisesRegex(RuntimeError, "UMBFY dependency"):
            v.inspect_package(self.candidate(extra_dependency={v.STARTER: "1.0.0"}), self.range)

    def test_no_bundled_siblings(self):
        with self.assertRaisesRegex(RuntimeError, "Bundled sibling"):
            v.inspect_package(self.candidate(extra_file=f"lib/net10.0/{v.HUB}.dll"), self.range)

    def test_no_client_sources_or_keys(self):
        for name in ("Client/src/main.ts", "secret.pem", "packages.17.lock.json", "file.js.map"):
            with self.subTest(name=name), self.assertRaisesRegex(RuntimeError, "Unexpected source"):
                v.inspect_package(self.candidate(extra_file=name), self.range)

    def test_local_source_mapping(self):
        config = self.root / "NuGet.Config"
        feed = self.root / "feed & packages"
        v.nuget_config(config, feed)
        parsed = ET.parse(config)
        self.assertEqual(str(feed), parsed.find("./packageSources/add[@key='packed']").get("value"))
        self.assertEqual("UMBFY.*", parsed.find("./packageSourceMapping/packageSource[@key='packed']/package").get("pattern"))
        self.assertEqual("*", parsed.find("./packageSourceMapping/packageSource[@key='nuget.org']/package").get("pattern"))

    def test_consumer_graph_rejects_source_project_and_wrong_version(self):
        path = self.root / "assets.json"
        versions = {v.INQIVO: v.VERSION, v.SHARED: "1.2.0", v.HUB: "1.2.0"}
        libraries = {f"{p}/{ver}": {"type": "package"} for p, ver in versions.items()}
        path.write_text(json.dumps({"libraries": libraries}))
        v.inspect_graph(path, versions)
        path.write_text(json.dumps({"libraries": libraries | {"Other/1.0": {"type": "project"}}}))
        with self.assertRaisesRegex(RuntimeError, "project reference"):
            v.inspect_graph(path, versions)
        path.write_text(json.dumps({"libraries": libraries}))
        with self.assertRaisesRegex(RuntimeError, "Unexpected local"):
            v.inspect_graph(path, versions | {v.HUB: "1.2.1"})

    def test_migration_checkpoint_and_tables(self):
        db = self.root / "site.sqlite"
        with sqlite3.connect(db) as connection:
            for table in v.TABLES:
                connection.execute(f"CREATE TABLE {table} (id INTEGER)")
            connection.execute("CREATE TABLE umbracoKeyValue (value TEXT)")
            connection.execute("INSERT INTO umbracoKeyValue VALUES (?)", ("inqivo-workflow-lead-origin-v1",))
        v.verify_database(db)
        with sqlite3.connect(db) as connection:
            connection.execute("DELETE FROM umbracoKeyValue")
        with self.assertRaisesRegex(RuntimeError, "checkpoint"):
            v.verify_database(db)
        with sqlite3.connect(db) as connection:
            connection.execute("DROP TABLE umbfyInqivoForm")
        with self.assertRaisesRegex(RuntimeError, "Missing migrated"):
            v.verify_database(db)


if __name__ == "__main__":
    unittest.main()
