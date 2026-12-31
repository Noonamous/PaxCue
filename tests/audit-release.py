"""Offline source/export and Windows ZIP review. Never print matched values.

Run after Check-Portable.ps1. Pass the exact git archive and the review ZIP.
This is a heuristic check of the two archives, not a scan of history or a legal opinion.
"""
from collections import Counter
from hashlib import sha256
from pathlib import Path, PurePosixPath
import argparse
import re
import sys
import xml.etree.ElementTree as ET
from zipfile import ZipFile

RULES = {
    "private key": rb"-----BEGIN (?:[A-Z0-9 ]{1,32} )?PRIVATE KEY-----",
    "repository token": rb"(?:gh[pousr]_[a-zA-Z0-9]{32,}|github_pat_[A-Za-z0-9_]{70,}|glpat-[A-Za-z0-9_-]{18,})",
    "cloud identifier": rb"(?<![A-Z0-9])(?:AKIA|ASIA)[A-Z0-9]{16}(?![A-Z0-9])",
    "service token": rb"(?:xox[abprs]-[A-Za-z0-9-]{16,}|sk-(?:proj-)?[A-Za-z0-9_-]{32,}|AIza[A-Za-z0-9_-]{35})",
    "signed token": rb"eyJ[A-Za-z0-9_-]{16,}\.[A-Za-z0-9_-]{16,}\.[A-Za-z0-9_-]{16,}",
    "basic or bearer value": rb"(?i)\b(?:Basic|Bearer) [A-Za-z0-9/+._~-]{24,}={0,2}\b",
    "literal credential": rb'''(?i)\b(?:client[_-]?secret|api[_-]?key|stream[_-]?key|access[_-]?token|password|refresh[_-]?token|private[_-]?key|accountkey)\b["']?\s*[:=]\s*["'][A-Za-z0-9/+=_.~-]{16,}["']''',
    "embedded login": rb"(?i)(?:https?|rtmps?|srt|ftp)://[a-z0-9_.-]{1,64}:[a-z0-9_.~%+-]{6,}@",
    "developer path": rb"(?i)(?:[A-Z]:[\\/]{1,2}(?:Users|Pax)[\\/]{1,2}|/(?:Users|home)/[A-Za-z0-9_.-]+/)",
}
CHECKS = {label: re.compile(pattern) for label, pattern in RULES.items()}
SOURCE_TYPES = {".cs", ".csproj", ".xaml", ".props", ".cmd", ".ps1", ".py", ".mjs",
                ".md", ".txt", ".json", ".yml", ".png", ".ico"}
ASSETS = {"PaxCue/Brand/" + name for name in
          ("Classic-preview.png", "Pax-preview.png", "Dove.png", "PaxCue-white.ico", "PaxCue-white.png")}
PROHIBITED = {".env", "credentials", ".npmrc", "nuget.config", ".pypirc", ".netrc", "id_rsa", "session.json"}
PROJECTS = {"PaxCue", "PaxCue.Classic", "Studio.Core", "PaxCue.Worker"}
LIMIT = 32 * 1024 * 1024
# These exact fictional path literals exercise cross-platform import in the
# existing MacDeviceTests.cs and OldNativeTests.cs. Keep any other path visible.
# In the .NET string heap the next entry may begin with a length byte of 0x69
# directly after the JSON fixture, followed by the fixed test assertion.
TEST_PATHS = re.compile(rb"/Users/(?:a/(?:b\.png|b\.mov|b\.exe|s\.presenter\.json|Clips)|church/missing%20clip\.mp4)(?:(?![A-Za-z0-9_./])|(?=ithe other system))")


def inspect(path, source):
    problems = []
    counts = Counter()
    fixture_paths = 0
    projects = set()
    assets = set()
    with ZipFile(path) as archive:
        names = set()
        for item in archive.infolist():
            if item.is_dir():
                continue
            name = item.filename
            part = PurePosixPath(name)
            ext = part.suffix.lower()
            if (name.casefold() in names or part.is_absolute() or "\\" in name or ".." in part.parts
                    or part.name.lower() in PROHIBITED or item.file_size > LIMIT):
                problems.append(("unexpected or unsafe member", name))
                continue
            names.add(name.casefold())
            raw = archive.read(item)
            counts[ext or "root"] += 1
            if source:
                if ext not in SOURCE_TYPES and name not in {"LICENSE", ".gitignore"}:
                    problems.append(("unreviewed source file type", name))
                if ext in {".png", ".ico"}:
                    assets.add(name)
                if ext in {".csproj", ".props"}:
                    project = ET.fromstring(raw)
                    if ext == ".csproj" and not name.startswith("tests/"):
                        projects.add(part.stem)
                    for entry in project.iter():
                        tag = entry.tag.split("}")[-1]
                        if tag in {"PackageReference", "PackageDownload", "COMReference", "Reference", "NativeReference"}:
                            problems.append(("manual dependency review required", name))
                        if tag == "ProjectReference" and not name.startswith("tests/"):
                            ref = PurePosixPath(entry.attrib["Include"].replace("\\", "/")).stem
                            if ref not in PROJECTS:
                                problems.append(("unknown project reference", name))
            if ext in {".dll", ".ico", ".png"}:
                # Include .NET user strings in the scan, including UTF-16LE.
                raw = raw.replace(b"\0", b"")
            if part.name in {"MacDeviceTests.cs", "OldNativeTests.cs", "PaxCue.dll", "PaxCue.Classic.dll", "audit-release.py"}:
                raw, count = TEST_PATHS.subn(b"<fixture>", raw)
                fixture_paths += count
            for label, pattern in CHECKS.items():
                if pattern.search(raw):
                    problems.append((label, name))
    if source and (assets != ASSETS or projects != PROJECTS):
        problems.append(("unexpected asset or application project list", "source"))
    title = "Source" if source else "Windows"
    print(f"{title}  SHA256 {sha256(path.read_bytes()).hexdigest()}")
    print(f"{title}  {sum(counts.values())} files  {len(problems)} findings")
    print(f"{fixture_paths} recognized fictional path literals from import tests")
    if source:
        print(f"{len(projects)} app projects  {len(assets)} brand assets  {counts['.csproj']} project files including tests")
    for label, name in problems:
        print(f"REVIEW  {label}  {name}")
    return problems


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    parser.add_argument("package", type=Path)
    args = parser.parse_args()
    print(f"Checking {len(RULES)} secret and local-path patterns. Findings omit matched text.")
    problems = inspect(args.source, True) + inspect(args.package, False)
    if problems:
        return 1
    print("PASS  No matching values or undeclared source dependencies in these archives.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
