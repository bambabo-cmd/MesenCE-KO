#!/usr/bin/env python3
"""Verify pinned Slang runtimes, OpenGL exports, and Windows app-local dependencies."""
import argparse
import hashlib
import json
import struct
from pathlib import Path

ROOT = Path(__file__).resolve().parent
PINNED = {
    "windows": {
        "relative_path": "native/windows/librashader.dll",
        "size": 15157760,
        "sha256": "1890f647c7fbe52d4cc591526db24367caca284996855c4565c6003c7e46f8cc",
        "source": "https://github.com/SnowflakePowered/librashader/releases/tag/librashader-v0.12.0",
        "dependencies": [
            {"file": "msvcp140.dll", "size": 557728, "sha256": "0f885b509a685d2bbfa652fed26b5fb31d88fbdab0a978c641d1c7b8aa460aa9"},
            {"file": "vcruntime140.dll", "size": 124544, "sha256": "d5e4d9a3e835fa679450145d6a7d94e36573a509317111904d9b3712c30d9066"},
            {"file": "vcruntime140_1.dll", "size": 49792, "sha256": "1f2d41c4aa5db0bc33ebf7b66d72943a817d7ce6cbe880502a9403823633093f"},
            {"file": "D3DX9_43.dll", "size": 2404248, "sha256": "36b84dfa0ef9d3ff3549a7ad54d2a8032bd22c879219ee1a959137c4ef8786c4"},
            {"file": "D3DCompiler_43.dll", "size": 2529176, "sha256": "ffedb064adc25328b24dcf145b04045a867a5574c931516d7845babf2a08937f"},
            {"file": "dxcompiler.dll", "size": 22274872, "sha256": "0689e2fee0a1c9df8662a59680469f24e2a3ad7ce6bbbcc9284f7a83172bfc59"},
            {"file": "dxil.dll", "size": 1995584, "sha256": "64be2368211d257a038a7d4ea6bb3e24c878eb8d588c7b8414fccf759b69c2ac"},
        ],
    },
    "linux": {
        "relative_path": "native/librashader.so",
        "size": 11544896,
        "sha256": "d3a01ad5611708cfe667afc89de832162e4e9ae8cd186687df0047fab06ea1a8",
        "source": "https://github.com/SourMesen/librashader/commit/01febce641d9e97ff99bfa266bcb17343609e296",
    },
}
REQUIRED_EXPORTS = {
    "libra_instance_abi_version", "libra_instance_api_version",
    "libra_preset_create_with_options", "libra_preset_free",
    "libra_preset_get_runtime_params", "libra_preset_free_runtime_params",
    "libra_preset_get_param", "libra_preset_set_param",
    "libra_gl_filter_chain_create", "libra_gl_filter_chain_frame",
    "libra_gl_filter_chain_free", "libra_gl_filter_chain_get_active_pass_count",
    "libra_gl_filter_chain_set_param", "libra_error_write", "libra_error_free",
    "libra_error_free_string",
}
# This distribution targets Windows 10/11 x64, which supply UCRT and D3DCompiler 47.
WINDOWS_SYSTEM_IMPORTS = {
    "advapi32.dll", "bcrypt.dll", "bcryptprimitives.dll", "combase.dll",
    "d3d9.dll", "d3d10.dll", "d3d10_1.dll", "d3d11.dll", "d3d12.dll",
    "d3dcompiler_47.dll", "dxgi.dll", "gdi32.dll", "kernel32.dll",
    "msvcrt.dll", "ntdll.dll", "ole32.dll", "oleaut32.dll", "rpcrt4.dll",
    "sechost.dll", "shell32.dll", "shlwapi.dll", "ucrtbase.dll", "user32.dll",
    "userenv.dll", "version.dll", "winmm.dll", "ws2_32.dll",
}


def verify_file(path, expected):
    if not path.is_file():
        raise SystemExit(f"Missing required Slang runtime file: {path}")
    actual_size = path.stat().st_size
    with path.open("rb") as source:
        digest = hashlib.file_digest(source, "sha256").hexdigest()
    if actual_size != expected["size"] or digest != expected["sha256"]:
        raise SystemExit(f"Slang runtime verification FAILED: {path}\nsize={actual_size}, sha256={digest}")
    return {"path": str(path), "size": actual_size, "sha256": digest}


def read_pe(path):
    """Read PE32+ import/export names without requiring platform-specific tools."""
    data = path.read_bytes()
    def u16(offset): return struct.unpack_from("<H", data, offset)[0]
    def u32(offset): return struct.unpack_from("<I", data, offset)[0]
    pe = u32(0x3C)
    if data[:2] != b"MZ" or data[pe:pe + 4] != b"PE\0\0":
        raise SystemExit(f"Not a PE DLL: {path}")
    coff = pe + 4
    if u16(coff) != 0x8664:
        raise SystemExit(f"Not an x64 DLL: {path}")
    optional = coff + 20
    if u16(optional) != 0x20B:
        raise SystemExit(f"Not a PE32+ DLL: {path}")
    sections = optional + u16(coff + 16)
    ranges = []
    for index in range(u16(coff + 2)):
        offset = sections + index * 40
        virtual_size, rva, raw_size, raw_offset = struct.unpack_from("<IIII", data, offset + 8)
        ranges.append((rva, max(virtual_size, raw_size), raw_offset, raw_size))
    def file_offset(rva):
        for begin, size, raw, raw_size in ranges:
            if begin <= rva < begin + size and rva - begin < raw_size:
                return raw + rva - begin
        raise SystemExit(f"Invalid PE RVA 0x{rva:x} in {path}")
    def name(rva):
        offset = file_offset(rva)
        end = data.find(b"\0", offset, offset + 4096)
        if end < 0: raise SystemExit(f"Invalid PE string in {path}")
        return data[offset:end].decode("ascii")
    export_rva = u32(optional + 112)
    import_rva = u32(optional + 120)
    delay_import_rva = u32(optional + 112 + 13 * 8)
    exports = set()
    if export_rva:
        directory = file_offset(export_rva)
        count = u32(directory + 24)
        if count > 100000: raise SystemExit(f"Invalid PE export count in {path}")
        names = file_offset(u32(directory + 32)) if count else 0
        for index in range(count): exports.add(name(u32(names + index * 4)))
    imports = []
    if import_rva:
        directory = file_offset(import_rva)
        for index in range(4096):
            entry = directory + index * 20
            fields = struct.unpack_from("<IIIII", data, entry)
            if not any(fields): break
            imports.append(name(fields[3]))
        else: raise SystemExit(f"Invalid PE import count in {path}")
    delay_imports = []
    if delay_import_rva:
        directory = file_offset(delay_import_rva)
        image_base = struct.unpack_from("<Q", data, optional + 24)[0]
        for index in range(4096):
            fields = struct.unpack_from("<IIIIIIII", data, directory + index * 32)
            if not any(fields): break
            # ImgDelayDescr.grAttrs bit 0 selects RVAs rather than absolute VAs.
            name_rva = fields[1] if fields[0] & 1 else fields[1] - image_base
            delay_imports.append(name(name_rva))
        else: raise SystemExit(f"Invalid PE delay-import count in {path}")
    return {"exports": exports, "imports": imports, "delay_imports": delay_imports}


def verify_windows(path, dependencies):
    primary = read_pe(path)
    missing = sorted(REQUIRED_EXPORTS - primary["exports"])
    if missing:
        raise SystemExit("Slang runtime lacks required OpenGL C API exports: " + ", ".join(missing))
    local = {path.name.lower(), *(item["file"].lower() for item in dependencies)}
    import_report = {}
    for file in [path, *(path.parent / item["file"] for item in dependencies)]:
        pe = read_pe(file)
        imports = pe["imports"] + pe["delay_imports"]
        unresolved = [name for name in imports if name.lower() not in local and name.lower() not in WINDOWS_SYSTEM_IMPORTS and not name.lower().startswith(("api-ms-win-", "ext-ms-win-"))]
        if unresolved:
            raise SystemExit(f"Unbundled native imports in {file.name}: " + ", ".join(unresolved))
        import_report[file.name] = {"imports": pe["imports"], "delay_imports": pe["delay_imports"]}
    return {"required_exports_verified": sorted(REQUIRED_EXPORTS), "imports": import_report}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--platform", choices=PINNED, default="windows")
    parser.add_argument("--path", type=Path, help="Override the runtime path to verify a packaged copy.")
    args = parser.parse_args()
    expected = PINNED[args.platform]
    path = args.path or ROOT / expected["relative_path"]
    runtime = verify_file(path, expected)
    required_dependencies = expected.get("dependencies", [])
    dependencies = [verify_file(path.parent / item["file"], item) for item in required_dependencies]
    native = verify_windows(path, required_dependencies) if args.platform == "windows" else {}
    print(json.dumps({"verified": True, "platform": args.platform, **runtime, "source": expected["source"], "dependencies": dependencies, **native}))


if __name__ == "__main__":
    main()
