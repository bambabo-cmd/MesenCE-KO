# librashader v0.12.0 dependency notices

This directory accompanies the **official full Windows x86_64 librashader v0.12.0 DLL** distributed with Mesen KO. It preserves third-party copyright and license notices; it contains no replacement libraries.

## Exact source and binary

- Upstream: https://github.com/SnowflakePowered/librashader
- Source commit: `87e8a97b50516d997defeaa168173dcd185d4022` (release tag `librashader-v0.12.0`).
- Distributed DLL SHA-256: `1890f647c7fbe52d4cc591526db24367caca284996855c4565c6003c7e46f8cc`.
- Root package: `librashader-capi 0.12.0`, default features (`runtime-all`), host and target `x86_64-pc-windows-msvc`.
- The original upstream `Cargo.lock`, MPL-2.0/GPL-3.0 texts and C API header license are in the parent directory.

## What is preserved

The target-specific manifest/feature closure contains **149 external normal dependencies** and **15 librashader workspace crates**. The nine build-only companions are recorded separately; generated-code providers and procedural macros in the normal dependency graph retain their own notices. Unrelated workspace CLI, tests, examples and non-Windows dependency trees are omitted. A normal dependency may be compiled and subsequently eliminated by link-time optimization; this notice inventory conservatively retains the complete selected closure.

`DEPENDENCY_GRAPH.json` records packages, requested features and normal dependency edges. `INVENTORY.json` records versions, declared license expressions, authors where supplied, archive URLs and checksums, original notice paths and supplemental repository commits. `PACKAGES.md` is the readable index. `SHA256SUMS.txt` covers every delivered notice and metadata file except itself.

Every crates.io archive was downloaded at its pinned version and verified against the unchanged upstream Cargo.lock SHA-256 before extraction. Original license files are preserved byte for byte. When a package omitted its repository's root license, the supplementary copy came from the commit in the package's `.cargo_vcs_info.json`; `UPSTREAM_SOURCE.json` records each URL and hash. One package reports a dirty publication worktree in that upstream metadata; the archive checksum remains the authoritative package identity. UTF-16 licenses retain their original bytes and also have explicitly named UTF-8 reading copies.

## Native compiler components

- `glslang-sys 0.8.1+275822a`: the original glslang license collection and 92 distinct in-source notice blocks.
- `spirv-cross-sys 0.7.2+38681a3`: original SPIRV-Cross license files and 16 distinct in-source notice blocks.
- `spirv-to-dxil-sys 0.4.7`: 834 distinct notice blocks from the bundled Mesa sources. That published package omits a top-level Mesa license collection, so its original per-file copyright and permission notices are preserved in `NATIVE_SOURCE_NOTICES.txt` with source-path mappings.

Native notice collections include bundled tools, alternative backends and headers as a conservative attribution record; they do not assert that every bundled source file is linked into the DLL. `NATIVE_BUILD.rs` preserves the package build-selection metadata. The Rust wrappers' own licenses are separate from the native components' licenses.

## Packages that provide declarations without separate license files

`sptr 0.3.2` declares `MIT OR Apache-2.0`; `vec_extract_if_polyfill 0.1.0` declares `MIT`. Neither checksum-verified package nor its recorded repository revision contains a standalone license or copyright file. Their original Cargo declarations and available README/VCS metadata are retained. Canonical SPDX license texts are supplied in `standard-license-texts/`; no copyright holder, date or missing upstream notice has been invented.

## Rust runtime and Microsoft runtime notices

`rust-runtime/` preserves the Rust project's original copyright/license material at compiler source commit `2d8144b7880597b6e6d3dfd63a9a9efae3f533d3`, identified from `/rustc/<commit>/...` paths embedded in the distributed DLL. The source's license metadata records additional standard-library attribution, including Unicode and Crossbeam. Compiler/library provenance is kept separate from the Cargo graph above.

Microsoft Visual C++, DirectX D3DX9 and DirectX Shader Compiler redistribution notices are maintained in their separate sibling directories under `THIRD_PARTY_NOTICES`; they are not crates.io dependencies.

## Reproduce the dependency selection

With the pinned source checkout and Rust/Cargo available:

```text
cargo tree --locked -p librashader-capi --target x86_64-pc-windows-msvc --edges normal
cargo tree --locked -p librashader-capi --target x86_64-pc-windows-msvc --edges normal,build
```

The collection used the same normal target/feature rules against the pinned manifests and lockfile. The interrupted initial Cargo download inventory was also cross-checked; the missing `rayon-core 1.13.0` entry was recovered by following the complete manifest closure. License collection does not change any shader, rendering code, native binary or license grant.
