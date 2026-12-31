# HeicConverter

A small console utility that batch-converts Apple HEIC photos (`.heic`) to resized PNG files.

## What it does

- Scans the specified directory (top level only) for files ending in `.heic` (case-insensitive).
- Decodes each file with [Openize.Heic.Decoder](https://www.nuget.org/packages/Openize.HEIC) and writes a resized PNG named `{prefix}_{original-name}.png` next to the source file.
- Detects files that are actually JPEGs despite the `.heic` extension (magic bytes `FF D8 FF`) and simply renames them to `{prefix}_{original-name}.jpg` without re-encoding.
- Processes files in parallel (up to 4 at a time) for faster batch conversion.
- Moves files that fail to convert into a `failed` subfolder of the target directory.
- Prints a summary at the end with the converted/failed counts, failure details with messages, and total elapsed time.

## Requirements

- Windows
- .NET 11 SDK/runtime
- Single-file (file-based) .NET app; NuGet packages are declared at the top of `HeicConverter.cs`:
  - `Openize.HEIC`
  - `System.Drawing.Common`

## Usage

```text
dotnet run HeicConverter.cs -- <directory> [ratio] [prefix]
```

| Argument    | Required | Default | Description                                              |
|-------------|----------|---------|----------------------------------------------------------|
| `directory` | yes      | -       | Directory containing the `.heic` files to convert        |
| `ratio`     | no       | `0.25`  | Resize factor relative to the original dimensions        |
| `prefix`    | no       | `out`   | Prefix added to generated file names                     |

Example:

```powershell
dotnet run HeicConverter.cs -- "C:\tmp" 0.25 out
```

Produces resized `out_*.png` files in `C:\tmp`, moves any unreadable/failed files into `C:\tmp\failed`, and prints a summary with elapsed time.

Example output:

```text
Found 10 HEIC files to convert in C:\tmp.
Ratio 0.25.
1. Converting C:\tmp\IMG_0001.HEIC...
2. Converting C:\tmp\IMG_0002.HEIC...
   IMG_0002.HEIC is actually a JPEG; renamed to out_IMG_0002.jpg.
Converting done in 12.4s. Converted 9 of 10.
Failed: 1
  - IMG_0010.HEIC: Not a HEIC image. (moved to C:\tmp\failed\IMG_0010.HEIC)
```

## Build

```powershell
dotnet build HeicConverter.cs
```
