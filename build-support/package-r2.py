#!/usr/bin/env python3
"""Package the verified R2 Windows publish and corresponding source, without caches."""
import argparse
import hashlib
import json
from pathlib import Path
import subprocess
import sys
import zipfile

STEM = "MesenCE_KO_2.2.1_R2_TEST_20261123_01"
ZIP_DATE = (2026, 11, 23, 0, 0, 0)


def sha256(data):
    return hashlib.sha256(data).hexdigest()


def source_file(path):
    if any(part in {"bin", "obj", ".git", ".vs", "__pycache__"} for part in path.parts):
        return False
    name = path.as_posix()
    if name == "UI/Dependencies.zip" or path.suffix in {".pyc", ".rgba"}:
        return False
    if name.startswith("build-support/native/"):
        if "/microsoft/" in name or "/windows-mesen/" in name:
            return False
        if path.suffix in {".zip", ".nupkg", ".lib", ".exp", ".pdb", ".d", ".exe", ".cab"}:
            return False
        if path.name == "windows-mesen-provenance.json":
            return False
    return path.name not in {"FILE_SHA256SUMS.txt", "SOURCE_FILE_SHA256SUMS.txt"}


def add_file(archive, name, data, mode=0o644):
    entry = zipfile.ZipInfo(name, ZIP_DATE)
    entry.compress_type = zipfile.ZIP_DEFLATED
    entry.create_system = 3
    entry.external_attr = (0o100000 | mode) << 16
    archive.writestr(entry, data, compress_type=zipfile.ZIP_DEFLATED, compresslevel=9)


def archive_tree(root, target, prefix, predicate=lambda _: True):
    hashes = []
    with zipfile.ZipFile(target, "w", compression=zipfile.ZIP_DEFLATED, compresslevel=9) as archive:
        for file in sorted(root.rglob("*")):
            if not file.is_file() or file.is_symlink():
                continue
            relative = file.relative_to(root)
            if relative.name == "FILE_SHA256SUMS.txt" or not predicate(relative):
                continue
            data = file.read_bytes()
            name = relative.as_posix()
            add_file(archive, prefix + "/" + name, data, file.stat().st_mode & 0o777)
            hashes.append(sha256(data) + "  " + name)
        add_file(archive, prefix + "/FILE_SHA256SUMS.txt", ("\n".join(hashes) + "\n").encode())
    with zipfile.ZipFile(target) as archive:
        corrupt = archive.testzip()
        if corrupt:
            raise RuntimeError("Archive CRC check failed: " + corrupt)
    return {"name": target.name, "files": len(hashes) + 1,
            "bytes": target.stat().st_size, "sha256": sha256(target.read_bytes())}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source", required=True, type=Path)
    parser.add_argument("--published", required=True, type=Path)
    parser.add_argument("--output", required=True, type=Path)
    args = parser.parse_args()
    source, published, output = (p.resolve() for p in (args.source, args.published, args.output))
    if output in {source, published}:
        raise ValueError("The archive output must be a separate directory.")
    required = ["Mesen.exe", "Mesen.dll", "Mesen.runtimeconfig.json", "settings.json",
                "librashader.dll", "msvcp140.dll", "vcruntime140.dll", "vcruntime140_1.dll",
                "D3DX9_43.dll", "D3DCompiler_43.dll", "README_KO_R2.txt", "QA_KO_R2.txt",
                "SOURCE_NOTICE_KO.txt", "LICENSE", "shaders/crt-mattias.glsl",
                "shaders/crt-mattias.glslp"]
    for name in required:
        if not (published / name).is_file():
            raise FileNotFoundError("Incomplete Windows publish: " + name)
    if "2.2.1.2" not in (source / "UI/UI.csproj").read_text(encoding="utf-8"):
        raise ValueError("Source version is not R2.")
    subprocess.run([sys.executable, str(source / "build-support/verify_dependencies.py"),
                    str(source / "build-support/Dependencies.zip")], check=True)
    subprocess.run([sys.executable, str(source / "build-support/verify_librashader.py"),
                    "--platform", "windows", "--path", str(published / "librashader.dll")], check=True)
    output.mkdir(parents=True, exist_ok=True)
    def include_source(relative):
        full = source / relative
        return source_file(relative) and not full.is_relative_to(output) and not full.is_relative_to(published)
    result = [archive_tree(published, output / (STEM + "_Windows_x64.zip"), "MesenCE_KO"),
              archive_tree(source, output / (STEM + "_source.zip"), "MesenCE_KO_source", include_source)]
    (output / (STEM + "_SHA256SUMS.txt")).write_text(
        "".join(item["sha256"] + "  " + item["name"] + "\n" for item in result), encoding="utf-8")
    (output / (STEM + "_package_manifest.json")).write_text(
        json.dumps(result, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(json.dumps(result, ensure_ascii=False, indent=2))


if __name__ == "__main__":
    main()
