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
import sqlite3
import subprocess
import sys
import tempfile
import time
import urllib.error
import urllib.request
import xml.etree.ElementTree as ET
import zipfile

ROOT = Path(__file__).resolve().parents[3]
PREFIX = "UMBFY.Umbraco."
VERSION = "0.1.0-alpha.1"
INQIVO = PREFIX + "Inqivo"
HUB = PREFIX + "Hub"
SHARED = PREFIX + "Shared"
STARTER = PREFIX + "StarterKit"
RANGE = "[1.2.0,2.0.0)"
ASSETS = "App_Plugins/UMBFY.Inqivo/"
FILES = ("umbraco-package.json", "umbfy-inqivo.js", "public-form.css")
TABLES = {"umbfyInqivo" + name for name in (
    "Form", "FormVersion", "Submission", "Consent", "SubmissionErasure", "WorkflowVersion",
    "WorkflowExecution", "WorkflowOutbox", "WorkflowStep", "Contact", "Lead", "LeadSubmission",
    "LeadActivity", "LeadWork", "LeadNote", "LeadErasure", "WorkflowLeadOrigin",
)}
API = "/umbraco/management/api/v1/umbfy/inqivo/status"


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


def pack_projects(feed, versions):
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
        args = ["dotnet", "pack", str(project(package)), "-c", "Release", "-o", str(feed),
                "-p:UmbracoChannel=17", "-p:SkipClientBuild=true"]
        if package == INQIVO:
            args.append("-p:InqivoInternalPackageValidation=true")
        run(args)
        require(pack_file(feed, package, version).is_file(), f"Missing local package {package}.")


def pack(feed):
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
    pack_projects(feed, versions)
    # Match the repository's existing dependency-rewrite convention, but only in the disposable feed.
    rewrite = [sys.executable, str(ROOT / "scripts/rewrite-nupkg-shared-range.py")]
    for package in (HUB, STARTER, INQIVO):
        options = []
        if package != HUB:
            options += ["--dep", HUB + "=" + RANGE]
        if package == INQIVO:
            for name in ("Core", "Infrastructure", "Web.Common", "Web.Website"):
                options += ["--dep", "Umbraco.Cms." + name + "=" + umbraco_range]
        run(rewrite + options + [RANGE, str(pack_file(feed, package, versions[package]))])
    inspect_package(pack_file(feed, INQIVO, VERSION), umbraco_range)
    print("PASS: internal candidate nuspec, private notice, dependency boundaries and static assets.", flush=True)
    return versions


def nuget_config(path, feed):
    root = ET.Element("configuration")
    sources = ET.SubElement(root, "packageSources")
    ET.SubElement(sources, "clear")
    ET.SubElement(sources, "add", key="packed", value=str(feed))
    ET.SubElement(sources, "add", key="nuget.org", value="https://api.nuget.org/v3/index.json")
    mapping = ET.SubElement(root, "packageSourceMapping")
    ET.SubElement(ET.SubElement(mapping, "packageSource", key="packed"), "package", pattern="UMBFY.*")
    ET.SubElement(ET.SubElement(mapping, "packageSource", key="nuget.org"), "package", pattern="*")
    ET.ElementTree(root).write(path, encoding="utf-8", xml_declaration=True)


def inspect_graph(path, expected):
    assets = json.loads(path.read_text())
    libraries = assets["libraries"]
    require(not any(v["type"] == "project" for v in libraries.values()), "Consumer has project references.")
    actual = dict(k.split("/", 1) for k, v in libraries.items()
                  if k.startswith("UMBFY.") and v["type"] == "package")
    require(actual == expected, f"Unexpected local UMBFY package graph: {actual}")


def publish(site, config, cache, host_version, direct, expected):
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
    run(["dotnet", "restore", "Site.csproj", "--configfile", str(config)], site, env)
    inspect_graph(site / "obj/project.assets.json", expected)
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
    require(database.is_file(), "Disposable database was not created.")
    with sqlite3.connect(database.as_uri() + "?mode=ro", uri=True) as db:
        actual = {row[0] for row in db.execute("SELECT name FROM sqlite_master WHERE type='table'")}
        require(TABLES <= actual, "Missing migrated Inqivo tables: " + ", ".join(sorted(TABLES - actual)))
        # A migration table alone is insufficient: verify the last migration's persisted checkpoint.
        state = db.execute("SELECT COUNT(*) FROM umbracoKeyValue WHERE value = ?",
                           ("inqivo-workflow-lead-origin-v1",)).fetchone()[0]
        require(state > 0, "Migration checkpoint missing.")


def boot(out, database, keyring, host_version, installed, coexist, password):
    with socket.socket() as sock:
        sock.bind(("127.0.0.1", 0))
        port = sock.getsockname()[1]
    url = f"http://127.0.0.1:{port}"
    env = {key: value for key, value in os.environ.items()
           if not key.lower().startswith(("umbfy", "umbraco", "connectionstrings", "aspnetcore", "validationkeyring"))}
    env.update({
           "ASPNETCORE_ENVIRONMENT": "Production",
           "ConnectionStrings__umbracoDbDSN": f"Data Source={database};Cache=Shared;Foreign Keys=True;Pooling=True",
           "ConnectionStrings__umbracoDbDSN_ProviderName": "Microsoft.Data.Sqlite",
           "Umbraco__CMS__Global__UseHttps": "false",
           "Umbraco__CMS__Unattended__InstallUnattended": "true",
           "Umbraco__CMS__Unattended__PackageMigrationsUnattended": "true",
           "Umbraco__CMS__Unattended__UnattendedUserName": "Internal install check",
           "Umbraco__CMS__Unattended__UnattendedUserEmail": "install-check@example.invalid",
           "Umbraco__CMS__Unattended__UnattendedUserPassword": password,
           "UMBFY__Ecosystem__Enabled": "false",
           "UMBFY__Inqivo__WorkflowProcessor__Enabled": "false",
           "ValidationKeyRing": str(keyring)})
    # Never export host logs, secrets, package files, databases or key rings as CI artifacts.
    print(f"Boot U{host_version}: installed={installed}, StarterKit={coexist}", flush=True)
    with tempfile.TemporaryFile() as log:
        process = subprocess.Popen(["dotnet", "Site.dll", "--urls", url], cwd=out,
                                   env=env, stdout=log, stderr=log)
        try:
            deadline = time.monotonic() + 240
            while time.monotonic() < deadline and process.poll() is None:
                try:
                    status, body = get(url + "/install-check")
                    check = json.loads(body) if status == 200 else {}
                    if check.get("level") == "Run":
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
            verify_database(database)
        finally:
            if process.poll() is None:
                process.terminate()
                try:
                    process.wait(timeout=20)
                except subprocess.TimeoutExpired:
                    process.kill()
                    process.wait(timeout=10)


def scenario(work, config, cache, versions, host_version, coexist):
    work.mkdir()
    database = work / "site.sqlite"
    keyring = work / "keys"
    keyring.mkdir(mode=0o700)
    password = secrets.token_hex(24) + "aA1!"
    direct = {INQIVO: VERSION}
    if coexist:
        direct[STARTER] = versions[STARTER]
    expected = direct | {HUB: versions[HUB], SHARED: versions[SHARED]}
    out = publish(work / "installed", config, cache, host_version, direct, expected)
    boot(out, database, keyring, host_version, True, coexist, password)
    boot(out, database, keyring, host_version, True, coexist, password)
    print(f"PASS: U{host_version} {'with Starter Kit' if coexist else 'standalone'} install and restart.", flush=True)
    # Retain Hub explicitly and keep all other installed packages, rather than wiping the site.
    removed = direct.copy()
    del removed[INQIVO]
    removed[HUB] = versions[HUB]
    del expected[INQIVO]
    out = publish(work / "removed", config, cache, host_version, removed, expected)
    boot(out, database, keyring, host_version, False, coexist, password)
    print("PASS: uninstall boot, retained migration state/tables and remaining package assets.", flush=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--channel", choices=("17", "18"), required=True)
    channel = parser.parse_args().channel
    host_version = ET.parse(ROOT / "Directory.Build.props").findtext(f".//Umbraco{channel}HostVersion")
    with tempfile.TemporaryDirectory(prefix="umbfy-inqivo-package-") as temporary:
        work = Path(temporary).resolve()
        require(not work.is_relative_to(ROOT), "Consumer must be outside source checkout.")
        feed = work / "feed"
        feed.mkdir()
        versions = pack(feed)
        config = work / "NuGet.Config"
        nuget_config(config, feed)
        cache = work / "consumer-cache"
        for coexist in (False, True):
            scenario(work / ("coexist" if coexist else "standalone"), config, cache, versions, host_version, coexist)


if __name__ == "__main__":
    main()
