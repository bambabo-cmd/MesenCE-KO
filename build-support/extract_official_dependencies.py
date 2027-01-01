#!/usr/bin/env python3
"""Recover the exact tagged Mesen native runtime from its public Windows release.

Usage: python extract_official_dependencies.py [official.zip] [Dependencies.zip]
If official.zip is missing, it is fetched from the immutable release URL.
No unverified executable is run. The ZIP and native DLL hashes are reported.
"""
from __future__ import annotations
import hashlib
import io
from pathlib import Path
import struct
import sys
import urllib.request
import zipfile

URL = "https://github.com/nesdev-org/MesenCE/releases/download/2.2.1/Mesen_2.2.1_Windows.zip"
SHA256 = "c19e10b3b3865eb0e86e4d01bf09a5027a4452081c04b5bd5b6cbbf76e346fd6"
COMMIT = "20ba206cef5ba207c21203176d02cb9f43dda9fb"

def extract(official: Path, destination: Path) -> None:
    if not official.is_file():
        official.parent.mkdir(parents=True, exist_ok=True)
        with urllib.request.urlopen(URL, timeout=120) as response:
            official.write_bytes(response.read())
    if hashlib.sha256(official.read_bytes()).hexdigest() != SHA256:
        raise RuntimeError("Official release SHA-256 mismatch; refusing to build.")
    with zipfile.ZipFile(official) as outer:
        exe = outer.read("Mesen.exe")
    cursor = 0
    while True:
        end = exe.find(b"PK\x05\x06", cursor)
        if end < 0:
            raise RuntimeError("Official Dependencies.zip was not found.")
        cursor = end + 1
        try:
            _, disk, cdisk, count, total, size, offset, comment = struct.unpack_from("<4s4H2IH", exe, end)
            if disk or cdisk or count != total or size > end or offset > end:
                continue
            start = end - size - offset
            data = exe[start:end + 22 + comment]
            with zipfile.ZipFile(io.BytesIO(data)) as archive:
                if "MesenCore.dll" not in archive.namelist():
                    continue
                if archive.read("Internal/BuildSha.txt").decode().strip() != COMMIT:
                    raise RuntimeError("The embedded native core does not match tag 2.2.1.")
                if archive.testzip() is not None:
                    raise RuntimeError("Embedded dependency archive CRC failure.")
                core_hash = hashlib.sha256(archive.read("MesenCore.dll")).hexdigest()
            destination.parent.mkdir(parents=True, exist_ok=True)
            destination.write_bytes(data)
            print("Dependencies.zip SHA256:", hashlib.sha256(data).hexdigest())
            print("MesenCore.dll SHA256:", core_hash)
            print("Native core commit:", COMMIT)
            return
        except (zipfile.BadZipFile, struct.error):
            continue

if __name__ == "__main__":
    base = Path(__file__).resolve().parent
    extract(Path(sys.argv[1]) if len(sys.argv) > 1 else base / "Mesen_2.2.1_Windows.zip",
            Path(sys.argv[2]) if len(sys.argv) > 2 else base / "Dependencies.zip")
