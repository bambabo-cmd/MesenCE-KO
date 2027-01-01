#!/usr/bin/env python3
"""Verify the unmodified 2.2.1 native dependency archive before UI publishing."""
import hashlib
from pathlib import Path
import sys
import zipfile

expected = '8ed7c11111ee6db28a77be04d56e3042230af1f9c27657f636039d31ebc0064b'
archive = Path(sys.argv[1])
if hashlib.sha256(archive.read_bytes()).hexdigest() != expected:
    raise SystemExit('Dependencies.zip SHA-256 mismatch; refusing to build.')
with zipfile.ZipFile(archive) as z:
    if z.testzip() is not None:
        raise SystemExit('Native dependency archive CRC failure.')
    if z.read('Internal/BuildSha.txt').decode().strip() != '20ba206cef5ba207c21203176d02cb9f43dda9fb':
        raise SystemExit('Native core does not match tag 2.2.1.')
print('PASS: official 2.2.1 native dependency archive hash and commit')
