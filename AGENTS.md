# EasyLib — Agent & CLI Guide

EasyLib is a standalone .NET Framework 4.x WinForms + CLI application for managing Altium Designer libraries (`EasyLib.SchLib` and `EasyLib.PcbLib`).

## Building

```bat
build.bat ci
```

This compiles `src\*.cs` into `EasyLib.exe` using the built-in Windows `csc.exe`. Note that the compiler targets **C# 5** (`.NET Framework 4.x`) — avoid C# 6+ syntax (`$""`, `?.`, `nameof`, expression-bodied members, inline `out var`).

## Using the Agent CLI (`--json`)

When running `EasyLib.exe` from PowerShell, pipe stdout (`| Out-String`) and set UTF-8 encoding because `EasyLib.exe` uses `/target:winexe`:

```powershell
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
.\EasyLib.exe --help --json | Out-String
```

Key commands:
- `--config --json` — active `libDir`, `schLibPath`, `pcbLibPath`, `cacheDir`, settings
- `--search <query> [--source all|lcsc|user|kicad] [--exact] [--page N] [--limit N] --json`
- `--inspect <id|file> [--shops] [--png <base>] [--gost] [--gost-kind <k>] --json` — inspect pins, pads, footprint analysis, BOM params
- `--add <id|file>... [--lib <dir>] [--no3d] [--gost] [--gost-kind <k>] --json` — supports LCSC IDs (`C6186`), EasyEDA UUIDs, KiCad keys (`kicad:Lib:Sym`), and `.json` files
- `--import <files...> [--lib <dir>] [--no3d] [--png <dir>] [--gost] --json`
- `--gost-config [show|reset|set <Kind.Prop=Val>...] --json` — view, customize per component type, or reset GOST (ESKD) defaults
- `--shops <mpn> [lcsc] --json`
- `--lib-info [<dir>] --json`
- `--lib-delete` / `--lib-strip3d` / `--lib-prune` / `--repair` (all support `--json`)
