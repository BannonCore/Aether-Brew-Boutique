"""Validate the SDK-produced ZIP and prepare a candidate release (never publishes)."""
import argparse
import hashlib
import json
import re
import shutil
import time
import zipfile
from pathlib import Path, PurePosixPath
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
PROJECT = ROOT / "AetherWardrobe"
INTERNAL = "AetherWardrobe"


def read_manifest(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def validate_archive(archive, expected):
    with zipfile.ZipFile(archive) as z:
        if z.testzip():
            raise ValueError("Archive integrity failure")
        names = [x.filename for x in z.infolist()]
        if len({x.casefold() for x in names}) != len(names):
            raise ValueError("Duplicate archive entries")
        for name in names:
            p = PurePosixPath(name)
            if p.is_absolute() or ".." in p.parts or "\\" in name or ":" in name:
                raise ValueError(f"Unsafe path: {name}")
            if p.name.lower() in {"dalamud.dll", "ffxivclientstructs.dll", "lumina.dll", "newtonsoft.json.dll"}:
                raise ValueError(f"Game/framework reference must not be distributed: {name}")
        for required in (f"{INTERNAL}.dll", f"{INTERNAL}.json"):
            if required not in names or z.getinfo(required).file_size == 0:
                raise ValueError(f"Missing or empty root-level {required}")
        if z.read(f"{INTERNAL}.dll")[:2] != b"MZ":
            raise ValueError("DLL is not a Windows PE assembly")
        actual = json.loads(z.read(f"{INTERNAL}.json").decode("utf-8-sig"))
        for key in ("InternalName", "Name", "AssemblyVersion", "DalamudApiLevel"):
            left, right = actual.get(key), expected.get(key)
            if key == "AssemblyVersion":
                left, right = normalize_version(left), normalize_version(right)
            if left != right:
                raise ValueError(f"Built manifest {key} mismatch: {actual.get(key)!r}")
        return actual


def normalize_version(value):
    if not isinstance(value, str) or not re.fullmatch(r"\d+\.\d+\.\d+(?:\.\d+)?", value):
        raise ValueError("Invalid version")
    fields = tuple(map(int, value.split(".")))
    return fields + (0,) * (4 - len(fields))


def prepare(repo, commit, archive, out):
    if not re.fullmatch(r"[A-Za-z0-9_-]+/[A-Za-z0-9_.-]+", repo):
        raise ValueError("Expected GitHub owner/repository")
    if not re.fullmatch(r"[0-9a-f]{40}", commit):
        raise ValueError("Expected full source commit SHA")
    expected = read_manifest(PROJECT / f"{INTERNAL}.json")
    version = expected["AssemblyVersion"]
    project_version = ET.parse(PROJECT / f"{INTERNAL}.csproj").findtext(".//Version")
    if normalize_version(version) != normalize_version(project_version):
        raise ValueError("Project and source manifest versions differ")
    actual = validate_archive(archive, expected)
    if out.exists() and any(out.iterdir()):
        raise ValueError("Output folder must be empty")
    out.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(archive, out / "latest.zip")
    tag = f"v{version}"
    url = f"https://github.com/{repo}"
    download = f"{url}/releases/download/{tag}/latest.zip"
    entry = {k: actual.get(k, expected[k]) for k in (
        "Author", "Name", "Description", "InternalName", "AssemblyVersion",
        "ApplicableVersion", "DalamudApiLevel", "Punchline")}
    entry.update(RepoUrl=url, IsHide=False, IsTestingExclusive=False,
                 DownloadLinkInstall=download, DownloadLinkUpdate=download,
                 IconUrl=f"https://raw.githubusercontent.com/{repo}/{commit}/AetherWardrobe/Assets/boutique-mascot.png",
                 LastUpdate=str(int(time.time())))
    (out / "pluginmaster.candidate.json").write_text(json.dumps([entry], indent=2) + "\n", encoding="utf-8")
    with zipfile.ZipFile(out / "Aether-Brew-Boutique-Companion.zip", "w", zipfile.ZIP_DEFLATED) as z:
        for f in sorted((PROJECT / "Companion").iterdir()):
            if f.is_file():
                z.write(f, "Companion/" + f.name)
    shutil.copyfile(ROOT / "docs/Aether_Brew_Boutique_Installation_Guide.pdf", out / "Aether_Brew_Boutique_Installation_Guide.pdf")
    meta = {"tag": tag, "source_commit": commit, "repo": repo, "sha256": hashlib.sha256((out / "latest.zip").read_bytes()).hexdigest()}
    (out / "candidate.json").write_text(json.dumps(meta, indent=2) + "\n", encoding="utf-8")
    print(f"Prepared {tag} candidate. No release or index was published.")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--repo", required=True)
    parser.add_argument("--commit", required=True)
    parser.add_argument("--archive", type=Path)
    parser.add_argument("--out", type=Path, default=ROOT / "artifacts")
    args = parser.parse_args()
    candidates = [args.archive] if args.archive else list((PROJECT / "bin/Release").rglob("latest.zip"))
    if len(candidates) != 1:
        raise SystemExit(f"Expected exactly one SDK-generated latest.zip, found {len(candidates)}")
    prepare(args.repo, args.commit, candidates[0], args.out)


if __name__ == "__main__":
    main()
