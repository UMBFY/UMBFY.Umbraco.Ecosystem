#!/usr/bin/env python3
"""Internal package-only gate. No publish, upload, live credentials or existing databases."""
from __future__ import annotations

import argparse
import json
import os
from pathlib import Path
import secrets
import shutil
import socket
import subprocess
import sys
import tempfile
import time
import urllib.error
import urllib.request
import xml.etree.ElementTree as ET
import zipfile

from database_fixture import (SqliteDatabase, count, database_context, fixture_records, seed_records, verify_records)

ROOT = Path(__file__).resolve().parents[3]
PREFIX = "UMBFY.Umbraco."
VERSION = "0.1.0-alpha.1"
INQIVO = PREFIX + "Inqivo"
HUB = PREFIX + "Hub"
SHARED = PREFIX + "Shared"
STARTER = PREFIX + "StarterKit"
RANGE = "[1.2.0,2.0.0)"
PUBLIC_SOURCE = "https://api.nuget.org/v3/index.json"
PUBLIC_DEPENDENCIES = (SHARED, HUB)
ASSETS = "App_Plugins/UMBFY.Inqivo/"
FILES = ("umbraco-package.json", "umbfy-inqivo.js", "public-form.css")
TABLES = {"umbfyInqivo" + name for name in (
    "Form", "FormVersion", "Submission", "Consent", "SubmissionErasure", "WorkflowVersion",
    "WorkflowExecution", "WorkflowOutbox", "WorkflowStep", "Contact", "Lead", "LeadSubmission",
    "LeadActivity", "LeadWork", "LeadNote", "LeadErasure", "WorkflowLeadOrigin",
)}
API = "/umbraco/management/api/v1/umbfy/inqivo/status"
STARTER_GRID = "a1000001-0005-4000-8000-000000000020"
CONTACT_BLOCK = "a1000001-0008-4000-8000-000000000020"
CONTACT_SETTINGS = "a1000001-0008-4000-8000-000000000021"
INQIVO_BLOCK = "a1000001-0007-4000-8000-000000000054"
INQIVO_SETTINGS = "a1000001-0007-4000-8000-000000000055"
INQIVO_PICKER = "63780c56-7d8d-417f-a82c-a5740481a9dd"


def require(condition, message):
    if not condition:
        raise RuntimeError(message)


def run(args, cwd=ROOT, env=None):
    subprocess.run(args, cwd=cwd, env=env, check=True, timeout=900)


def project(package):
    name = package.removeprefix(PREFIX)
    area = ROOT / "src" / ("Shared" if name == "Shared" else f"Extensions/{name}")
    return area / package / f"{package}.csproj"


def pack_file(feed, package, version):
    return feed / f"{package}.{version}.nupkg"


def metadata(path):
    with zipfile.ZipFile(path) as archive:
        names = archive.namelist()
        nuspec = [n for n in names if n.endswith(".nuspec")]
        require(len(nuspec) == 1, "Expected one nuspec.")
        root = ET.fromstring(archive.read(nuspec[0]))
    return root.find("{*}metadata")


def inspect_package(path, umbraco_range):
    meta = metadata(path)
    require(meta.findtext("{*}id") == INQIVO, "Wrong candidate package ID.")
    require(meta.findtext("{*}version") == VERSION, "Unexpected candidate version.")
    require(meta.findtext("{*}license") == "LICENSE", "Missing rights-reserved notice.")
    require(meta.findtext("{*}readme") == "INTERNAL-PACKAGE.md", "Missing internal readme.")
    repository = meta.find("{*}repository")
    require(repository is None or not repository.get("url"), "Unexpected repository URL.")
    dependencies = {d.get("id"): d.get("version", "").replace(" ", "")
                    for d in meta.findall(".//{*}dependency")}
    require({p: v for p, v in dependencies.items() if p.startswith("UMBFY.")} ==
            {SHARED: RANGE, HUB: RANGE}, "Unexpected UMBFY dependency contract.")
    for name in ("Core", "Infrastructure", "Web.Common", "Web.Website"):
        require(dependencies.get("Umbraco.Cms." + name) == umbraco_range,
                f"Unexpected Umbraco {name} range.")
    require("Umbraco.Cms.Api.Management" not in dependencies, "Management must remain host-provided.")
    with zipfile.ZipFile(path) as archive:
        names = archive.namelist()
        require(f"lib/net10.0/{INQIVO}.dll" in names, "Missing Inqivo assembly.")
        require("LICENSE" in names and "INTERNAL-PACKAGE.md" in names, "Missing internal notices.")
        require(not any(n.endswith(".dll") and n.split("/")[-1].startswith("UMBFY.")
                        and n.split("/")[-1] != INQIVO + ".dll" for n in names),
                "Bundled sibling UMBFY assembly.")
        require(not any(n.lower().endswith((".cs", ".ts", ".tsx", ".map", ".lock.json", ".pdb", ".pem"))
                        or "/node_modules/" in n.lower() or "/client/" in n.lower()
                        for n in names), "Unexpected source, lock, debug, key or client input in package.")
        for asset in FILES:
            entry = "staticwebassets/" + ASSETS + asset
            require(names.count(entry) == 1 and archive.getinfo(entry).file_size > 0,
                    f"Missing or empty static asset: {entry} "
                    f"({sum(n.startswith('staticwebassets/') for n in names)} static web asset entries)")

            if asset == "umbraco-package.json":
                manifest = json.loads(archive.read(entry))
                require(manifest["id"] == INQIVO and manifest["version"] == VERSION and
                        any(e.get("js") == "/" + ASSETS + FILES[1] for e in manifest["extensions"]),
                        "Incorrect manifest identity, version or bundle.")


def pack_projects(feed, versions, published_dependencies=False):
    # The SDK evaluates the wwwroot Content glob when each project is loaded.
    # Emitting Vite assets from a build target is too late for a cold pack.
    # Follow Pack-Extension.ps1: build every frontend before the first pack
    # (including transitive Hub), then keep those files stable during MSBuild.
    for package in (HUB, STARTER, INQIVO):
        directory = project(package).parent
        workspace = json.loads((directory / "Client/package.json").read_text(encoding="utf-8"))["name"]
        run(["npm", "run", "build", "--workspace", workspace])
        assets = directory / "wwwroot/App_Plugins" / ("UMBFY." + package.removeprefix(PREFIX))
        required = FILES if package == INQIVO else ("umbraco-package.json",)
        for name in required:
            asset = assets / name
            require(asset.is_file() and asset.stat().st_size > 0,
                    f"Frontend build did not generate {package}/{name}.")
    for package, version in versions.items():
        if published_dependencies and package in PUBLIC_DEPENDENCIES:
            continue  # never introduce a same-version local substitute for the public package
        args = ["dotnet", "pack", str(project(package)), "-c", "Release", "-o", str(feed),
                "-p:UmbracoChannel=17", "-p:SkipClientBuild=true"]
        if package == INQIVO:
            args.append("-p:InqivoInternalPackageValidation=true")
        run(args)
        require(pack_file(feed, package, version).is_file(), f"Missing local package {package}.")


def pack(feed, published_dependencies=False):
    versions = {p: ET.parse(project(p)).findtext(".//Version") for p in (SHARED, HUB, STARTER, INQIVO)}
    require(versions[INQIVO] == VERSION and versions[SHARED] == versions[HUB] == "1.2.0",
            "Candidate versions changed; review internal contract.")
    def evaluated(*options):
        return subprocess.check_output(
            ["dotnet", "msbuild", str(project(INQIVO)), "-nologo", "-getProperty:IsPackable", *options],
            cwd=ROOT, text=True, timeout=60).strip().lower()
    require(evaluated() == "false", "Default Inqivo packability changed.")
    require(evaluated("-p:InqivoInternalPackageValidation=true") == "true", "Internal gate not enabled.")
    # Exercise the actual MSBuild fence without producing an unapproved package.
    for options, error in (
        (["-p:IsPackable=true"], "public packing is disabled"),
        (["-p:InqivoInternalPackageValidation=true", "-p:UmbracoChannel=18"], "restricted to the reviewed"),
        (["-p:InqivoInternalPackageValidation=true", "-p:UmbracoChannel=17", "-p:Version=1.0.0"],
         "restricted to the reviewed"),
    ):
        result = subprocess.run(
            ["dotnet", "msbuild", str(project(INQIVO)), "-nologo", "-t:GuardInqivoInternalPack", *options],
            cwd=ROOT, text=True, capture_output=True, timeout=60)
        require(result.returncode != 0 and error in result.stdout + result.stderr,
                "MSBuild internal-only package guard did not reject the invalid request.")
    lower = ET.parse(ROOT / "Directory.Build.props").findtext(".//Umbraco17HostVersion")
    umbraco_range = f"[{lower},19.0.0)"
    pack_projects(feed, versions, published_dependencies)
    # Match the repository's existing dependency-rewrite convention, but only in the disposable feed.
    rewrite = [sys.executable, str(ROOT / "scripts/rewrite-nupkg-shared-range.py")]
    for package in (HUB, STARTER, INQIVO):
        if published_dependencies and package == HUB:
            continue
        options = []
        if package != HUB:
            options += ["--dep", HUB + "=" + RANGE]
        if package == INQIVO:
            for name in ("Core", "Infrastructure", "Web.Common", "Web.Website"):
                options += ["--dep", "Umbraco.Cms." + name + "=" + umbraco_range]
        run(rewrite + options + [RANGE, str(pack_file(feed, package, versions[package]))])
    inspect_package(pack_file(feed, INQIVO, VERSION), umbraco_range)
    if published_dependencies:
        require(not any(p.name.lower().startswith(tuple(x.lower() + "." for x in PUBLIC_DEPENDENCIES))
                        for p in feed.iterdir()),
                "Published dependency mode must not contain local Shared or Hub packages.")
    print("PASS: internal candidate nuspec, private notice, dependency boundaries and static assets.", flush=True)
    return versions


def nuget_config(path, feed, published_dependencies=False):
    root = ET.Element("configuration")
    sources = ET.SubElement(root, "packageSources")
    ET.SubElement(sources, "clear")
    ET.SubElement(sources, "add", key="packed", value=str(feed))
    ET.SubElement(sources, "add", key="nuget.org", value=PUBLIC_SOURCE)
    mapping = ET.SubElement(root, "packageSourceMapping")
    packed = ET.SubElement(mapping, "packageSource", key="packed")
    public = ET.SubElement(mapping, "packageSource", key="nuget.org")
    if published_dependencies:
        for package in (INQIVO, STARTER):
            ET.SubElement(packed, "package", pattern=package)
        for package in PUBLIC_DEPENDENCIES:
            ET.SubElement(public, "package", pattern=package)
    else:
        ET.SubElement(packed, "package", pattern="UMBFY.*")
    ET.SubElement(public, "package", pattern="*")
    ET.ElementTree(root).write(path, encoding="utf-8", xml_declaration=True)


def inspect_graph(path, expected, cache=None):
    assets = json.loads(path.read_text())
    libraries = assets["libraries"]
    if cache is not None:
        folders = {Path(folder).resolve() for folder in assets.get("packageFolders", {})}
        require(folders == {cache.resolve()}, "Unexpected consumer package cache or fallback directory.")
    require(not any(v["type"] == "project" for v in libraries.values()), "Consumer has project references.")
    actual = dict(k.split("/", 1) for k, v in libraries.items()
                  if k.startswith("UMBFY.") and v["type"] == "package")
    require(actual == expected, f"Unexpected UMBFY package graph: {actual}")


def inspect_public_dependency_origin(cache, expected):
    # NuGet writes the installation source in the fresh global-packages cache.
    # A matching version alone is insufficient: a local or fallback package can
    # have the same ID/version but different contents. Fail closed on no origin.
    for package in PUBLIC_DEPENDENCIES:
        version = expected[package]
        metadata_path = cache / package.lower() / version.lower() / ".nupkg.metadata"
        try:
            source = json.loads(metadata_path.read_text(encoding="utf-8")).get("source")
        except (OSError, ValueError, AttributeError):
            source = None
        require(source == PUBLIC_SOURCE,
                f"Missing verified nuget.org restore origin for {package} {version}.")


def publish(site, config, cache, host_version, direct, expected, published_dependencies=False):
    site.mkdir()
    root = ET.Element("Project", Sdk="Microsoft.NET.Sdk.Web")
    props = ET.SubElement(root, "PropertyGroup")
    for key, value in {"TargetFramework": "net10.0", "Nullable": "enable",
                       "ImplicitUsings": "enable", "CompressionEnabled": "false"}.items():
        ET.SubElement(props, key).text = value
    refs = ET.SubElement(root, "ItemGroup")
    ET.SubElement(refs, "PackageReference", Include="Umbraco.Cms", Version=f"[{host_version}]")
    for package, version in direct.items():
        ET.SubElement(refs, "PackageReference", Include=package, Version=f"[{version}]")
    ET.ElementTree(root).write(site / "Site.csproj", encoding="utf-8")
    shutil.copyfile(Path(__file__).with_name("Program.cs"), site / "Program.cs")
    env = {**os.environ, "NUGET_PACKAGES": str(cache)}
    restore = ["dotnet", "restore", "Site.csproj", "--configfile", str(config)]
    if published_dependencies:
        # Do not reuse a machine-level HTTP cache or fallback package directory.
        env["NUGET_HTTP_CACHE_PATH"] = str(cache.parent / "http-cache")
        restore += ["--packages", str(cache), "--no-http-cache", "-p:RestoreFallbackFolders=",
                    "-p:RestoreAdditionalProjectFallbackFolders="]
    run(restore, site, env)
    inspect_graph(site / "obj/project.assets.json", expected, cache if published_dependencies else None)
    if published_dependencies:
        inspect_public_dependency_origin(cache, expected)
    out = site / "out"
    run(["dotnet", "publish", "Site.csproj", "-c", "Release", "--no-restore", "-o", str(out)], site, env)
    installed = INQIVO in expected
    require((out / (INQIVO + ".dll")).is_file() == installed, "Unexpected published Inqivo assembly.")
    require((out / "wwwroot" / ASSETS / FILES[0]).is_file() == installed,
            "Unexpected published Inqivo asset.")
    return out


class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        return None


OPENER = urllib.request.build_opener(urllib.request.ProxyHandler({}), NoRedirect())


def get(url):
    try:
        with OPENER.open(url, timeout=10) as response:
            return response.status, response.read(8 * 1024 * 1024)
    except urllib.error.HTTPError as error:
        return error.code, b""


def verify_database(database):
    if isinstance(database, Path):
        database = SqliteDatabase(database)
    actual = database.tables()
    require(TABLES <= actual, "Missing migrated Inqivo tables: " + ", ".join(sorted(TABLES - actual)))
    # A migration table alone is insufficient: verify the last migration's persisted checkpoint.
    state = count(database, "SELECT COUNT(*) FROM [umbracoKeyValue] "
                           "WHERE [value] = 'inqivo-workflow-lead-origin-v1'")
    require(state > 0, "Migration checkpoint missing.")

def verify_starter_schema(schema, *, installed, first_install=False):
    require(schema.get("grid") == STARTER_GRID, "Missing Starter Kit Block Grid.")
    require(schema.get("contact") == CONTACT_BLOCK and schema.get("contactSettings") == CONTACT_SETTINGS,
            "Original Contact Form element identity changed or is missing.")
    blocks = schema.get("blocks", [])
    keys = [block.get("content") for block in blocks]
    require(all(keys) and len(keys) == len(set(keys)), "Missing or duplicate Starter Kit grid block keys.")
    contact = [block for block in blocks if block.get("content") == CONTACT_BLOCK]
    require(len(contact) == 1 and contact[0].get("settings") == CONTACT_SETTINGS,
            "Original Contact Form grid entry missing, duplicated or changed.")
    inqivo = [block for block in blocks if block.get("content") == INQIVO_BLOCK]
    if installed:
        require(schema.get("inqivo") == INQIVO_BLOCK and schema.get("inqivoSettings") == INQIVO_SETTINGS
                and schema.get("picker") == INQIVO_PICKER, "Missing native optional Inqivo schema.")
        require(len(inqivo) == 1 and inqivo[0].get("settings") == INQIVO_SETTINGS,
                "Inqivo Form grid entry missing, duplicated or changed.")
    elif first_install:
        require(not inqivo and all(schema.get(key) is None for key in ("inqivo", "inqivoSettings", "picker")),
                "Starter Kit alone unexpectedly installed optional Inqivo schema.")
    # Removal need not remove the optional schema: existing content must remain intact.
    return set(keys)


def verify_no_inqivo_schema(database):
    require(not (TABLES & database.tables()), "Starter Kit alone unexpectedly migrated Inqivo tables.")


def boot(out, database, keyring, host_version, installed, coexist, password, *, first_install=False):
    with socket.socket() as sock:
        sock.bind(("127.0.0.1", 0))
        port = sock.getsockname()[1]
    url = f"http://127.0.0.1:{port}"
    env = {key: value for key, value in os.environ.items()
           if not key.lower().startswith(("umbfy", "umbraco", "connectionstrings", "aspnetcore", "validationkeyring"))}
    env.update({
           "ASPNETCORE_ENVIRONMENT": "Production",
           "ConnectionStrings__umbracoDbDSN": database.connection_string,
           "ConnectionStrings__umbracoDbDSN_ProviderName": database.provider,
           "Umbraco__CMS__Global__UseHttps": "false",
           "Umbraco__CMS__Unattended__InstallUnattended": "true",
           "Umbraco__CMS__Unattended__UpgradeUnattended": "true",
           "Umbraco__CMS__Unattended__PackageMigrationsUnattended": "true",
           "Umbraco__CMS__Unattended__UnattendedUserName": "Internal install check",
           "Umbraco__CMS__Unattended__UnattendedUserEmail": "install-check@example.invalid",
           "Umbraco__CMS__Unattended__UnattendedUserPassword": password,
           "UMBFY__Ecosystem__Enabled": "false",
           "UMBFY__Inqivo__WorkflowProcessor__Enabled": "false",
           "ValidationKeyRing": str(keyring)})
    # Never export host logs, secrets, package files, databases or key rings as CI artifacts.
    print(f"Boot U{host_version}: provider={database.provider}, installed={installed}, StarterKit={coexist}", flush=True)
    with tempfile.TemporaryFile() as log:
        process = subprocess.Popen(["dotnet", "Site.dll", "--urls", url], cwd=out,
                                   env=env, stdout=log, stderr=log)
        try:
            deadline = time.monotonic() + 240
            while time.monotonic() < deadline and process.poll() is None:
                try:
                    status, body = get(url + "/install-check")
                    check = json.loads(body) if status == 200 else {}
                    if check.get("level") == "Run" and check.get("migrationsReady") is True:
                        break
                except (OSError, ValueError):
                    pass
                time.sleep(1)
            else:
                raise RuntimeError(f"Disposable host did not reach Run (exit={process.poll()}).")
            require(check["umbraco"].split(".")[0] == host_version.split(".")[0], "Wrong host channel.")
            require(check["inqivo"] == (VERSION if installed else None), "Unexpected Inqivo registry entry.")
            require(check["formComponent"] == installed and check["compiledFormView"] == installed,
                    "Unexpected Razor form component or view.")
            require(HUB in check["packages"], "Hub not discovered.")
            require((STARTER in check["packages"]) == coexist, "Unexpected Starter Kit registry entry.")
            require(get(url + "/App_Plugins/UMBFY.Hub/umbraco-package.json")[0] == 200,
                    "Hub manifest not served.")
            if coexist:
                require(get(url + "/App_Plugins/UMBFY.StarterKit/umbraco-package.json")[0] == 200,
                        "Starter Kit manifest not served.")
            for asset in FILES:
                status, body = get(url + "/" + ASSETS + asset)
                if installed:
                    require(status == 200 and bool(body), f"Asset not served: {asset}")
                    if asset == FILES[0]:
                        require(json.loads(body)["id"] == INQIVO, "Wrong served manifest.")
                else:
                    require(status == 404, f"Asset still served after uninstall: {asset}")
            require(get(url + API)[0] == (401 if installed else 404), "Unexpected anonymous API status.")
            if first_install:
                verify_no_inqivo_schema(database)
            else:
                verify_database(database)
            if coexist:
                # Starter Kit's provisioning gate normally completes before the first request.
                # Allow the actual native schema to settle after unattended host migration.
                schema_deadline = time.monotonic() + 120
                while time.monotonic() < schema_deadline and process.poll() is None:
                    try:
                        status, body = get(url + "/starter-schema-check")
                        schema = json.loads(body) if status == 200 else {}
                        if schema.get("grid") == STARTER_GRID and (not installed or schema.get("inqivo") == INQIVO_BLOCK):
                            return verify_starter_schema(schema, installed=installed, first_install=first_install)
                    except (OSError, ValueError):
                        pass
                    time.sleep(1)
                raise RuntimeError("Starter Kit native schema did not become ready.")
            return set()
        finally:
            if process.poll() is None:
                process.terminate()
                try:
                    process.wait(timeout=20)
                except subprocess.TimeoutExpired:
                    process.kill()
                    process.wait(timeout=10)


def scenario(work, config, cache, versions, host_version, coexist, sql_server, published_dependencies=False):
    work.mkdir()
    database = sql_server.database() if sql_server else SqliteDatabase(work / "site.sqlite")
    keyring = work / "keys"
    keyring.mkdir(mode=0o700)
    password = secrets.token_hex(24) + "aA1!"
    direct = {INQIVO: VERSION}
    if coexist:
        direct[STARTER] = versions[STARTER]
    expected = direct | {HUB: versions[HUB], SHARED: versions[SHARED]}
    out = publish(work / "installed", config, cache, host_version, direct, expected, published_dependencies)
    # Independent physical application directories avoid leaking local caches between sites.
    existing_installed_out = work / "starter-first-installed" if coexist else None
    if existing_installed_out:
        shutil.copytree(out, existing_installed_out)
    cold_blocks = boot(out, database, keyring, host_version, True, coexist, password)

    # Seed only after the owned host exits, then retain exact rows and associations.
    # These are migration fixtures, not a claim of submission or CRM API operation.
    records = fixture_records()
    seed_records(database, records)
    restarted_blocks = boot(out, database, keyring, host_version, True, coexist, password)
    require(cold_blocks == restarted_blocks, "Restart changed the Starter Kit grid catalogue.")
    verify_records(database, records)
    print(f"PASS: U{host_version} {database.provider} {'with Starter Kit' if coexist else 'standalone'} install and populated restart.", flush=True)

    # Retain Hub explicitly and keep all other installed packages, rather than wiping the site.
    removed = direct.copy()
    del removed[INQIVO]
    removed[HUB] = versions[HUB]
    removed_expected = {key: value for key, value in expected.items() if key != INQIVO}
    out = publish(work / "removed", config, cache, host_version, removed, removed_expected, published_dependencies)
    if coexist:
        # An independent, already-provisioned Starter Kit+Hub site receives Inqivo later.
        # Use the exact same consumer publishes as the cold/removed/reinstalled cases.
        existing_db = sql_server.database() if sql_server else SqliteDatabase(work / "starter-first.sqlite")
        existing_keys = work / "starter-first-keys"
        existing_keys.mkdir(mode=0o700)
        existing_removed_out = work / "starter-first-removed"
        shutil.copytree(out, existing_removed_out)
        original_blocks = boot(existing_removed_out, existing_db, existing_keys, host_version, False, True,
                               password, first_install=True)
        upgraded_blocks = boot(existing_installed_out, existing_db, existing_keys, host_version, True, True, password)
        require(original_blocks <= upgraded_blocks and upgraded_blocks == cold_blocks,
                "Installing Inqivo into Starter Kit lost existing or failed to add expected grid entries.")
        print("PASS: existing Starter Kit+Hub site accepts Inqivo; original and optional grid schema verified.", flush=True)
        # Exercise the rest of the populated lifecycle against the upgraded site as well.
        existing_records = fixture_records()
        seed_records(existing_db, existing_records)
        remaining = boot(existing_removed_out, existing_db, existing_keys, host_version, False, True, password)
        require(original_blocks <= remaining, "Uninstall removed original Starter Kit grid entries.")
        verify_records(existing_db, existing_records)
    remaining = boot(out, database, keyring, host_version, False, coexist, password)
    if coexist:
        require(cold_blocks - {INQIVO_BLOCK} <= remaining, "Uninstall removed original Starter Kit grid entries.")
    verify_records(database, records)
    print("PASS: uninstall boot, retained migration state, exact fixture rows and remaining package assets.", flush=True)

    out = publish(work / "reinstalled", config, cache, host_version, direct, expected, published_dependencies)
    if coexist:
        existing_reinstalled_out = work / "starter-first-reinstalled"
        shutil.copytree(out, existing_reinstalled_out)
    reinstalled_blocks = boot(out, database, keyring, host_version, True, coexist, password)
    if coexist:
        require(cold_blocks == reinstalled_blocks, "Reinstall changed the Starter Kit grid catalogue.")
        existing_reinstalled = boot(existing_reinstalled_out, existing_db, existing_keys, host_version, True, True, password)
        require(upgraded_blocks == existing_reinstalled, "Reinstall changed the upgraded Starter Kit grid catalogue.")
        verify_records(existing_db, existing_records)
    verify_records(database, records)
    print("PASS: package reinstall, retained migration state and exact fixture rows.", flush=True)

    # Rehearse DB + key-ring recovery into independent disposable locations.
    # Original fixture is retained and no production backup or server is touched.
    restored = database.restore_copy(work / "restored.sqlite")
    restored_keys = work / "restored-keys"
    shutil.copytree(keyring, restored_keys)
    verify_database(restored)
    verify_records(restored, records)
    restored_blocks = boot(out, restored, restored_keys, host_version, True, coexist, password)
    require(cold_blocks == restored_blocks, "Restored database changed the Starter Kit grid catalogue.")
    verify_records(restored, records)
    verify_records(database, records)
    print("PASS: restored database and copied private key ring boot, exact fixture rows retained.", flush=True)

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--channel", choices=("17", "18"), required=True)
    parser.add_argument("--database", choices=("sqlite", "sqlserver"), default="sqlite")
    parser.add_argument("--dependency-source", choices=("internal", "published"), default="internal",
                        help="Use checkout fixtures (default) or require exact Shared/Hub from nuget.org.")
    options = parser.parse_args()
    channel = options.channel
    published_dependencies = options.dependency_source == "published"
    host_version = ET.parse(ROOT / "Directory.Build.props").findtext(f".//Umbraco{channel}HostVersion")
    with tempfile.TemporaryDirectory(prefix="umbfy-inqivo-package-") as temporary:
        work = Path(temporary).resolve()
        require(not work.is_relative_to(ROOT), "Consumer must be outside source checkout.")
        feed = work / "feed"
        feed.mkdir()
        versions = pack(feed, published_dependencies)
        config = work / "NuGet.Config"
        nuget_config(config, feed, published_dependencies)
        cache = work / "consumer-cache"
        with database_context(options.database) as sql_server:
            for coexist in (False, True):
                scenario(work / ("coexist" if coexist else "standalone"), config, cache, versions,
                         host_version, coexist, sql_server, published_dependencies)
        if published_dependencies:
            print("PASS: exact published Shared/Hub package source and internal candidate lifecycle.", flush=True)


if __name__ == "__main__":
    main()
