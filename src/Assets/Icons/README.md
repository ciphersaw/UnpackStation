# UnpackStation Icon Assets

## Purpose

This directory holds the application identity icon for UnpackStation, a WPF desktop tool that extracts Windows installers without running them. The icon follows a Windows 11 / Fluent visual language and is intentionally distinct from the in-app command glyphs, which continue to use WPF-UI `SymbolIcon`.

## File structure

| File | Format | Size | Role |
| --- | --- | --- | --- |
| `AppIcon.svg` | SVG | `viewBox="0 0 512 512"` | Source of truth. Vector master used to derive every raster asset. Not shipped or loaded at runtime. |
| `AppIcon.ico` | ICO | 16, 24, 32, 48, 64, 128, 256 px | Multi-resolution Windows icon. Baked into `UnpackStation.exe` via `ApplicationIcon`; it is not loaded as a WPF resource. |
| `AppIcon-256.png` | PNG | 256 x 256 | Embedded WPF resource used by `Window.Icon` and by the custom `TitleBar.Icon`, where a single crisp frame is preferable to the ICO's first frame. |
| `AppIcon-512.png` | PNG | 512 x 512 | High-resolution asset for documentation, repository previews, and possible future store/package listings. Not embedded in the assembly. |

No other image files are part of the icon set. The release script (`PackRelease.cs`) needs no changes: the icon is compiled into the executable, so the published zip contains no extra icon files.

## Design rationale

### Motif

The mark combines an open archive box with an upward arrow, expressing the core action of the product: taking content out of an installer and placing it into a chosen folder.

### Letter forms

The geometry carries three layered references that are visible at large sizes:

- **S** - the two box sides are mirrored S-curves rather than straight lines.
- **U** - the two S-curved sides plus the bottom arc suggest an open container. The bottom is deliberately separated from the sides by a small gap, so the letter is read optically instead of being drawn literally.
- **W** - the widened box silhouette together with the arrow head makes the overall outline read as a W, standing for Windows, the platform of the packages this tool handles.

The arrow is an independent shape. It is not connected to the box strokes, and it is proportionally smaller than the box so the W-like silhouette stays dominant. Its shaft reaches into the middle of the box.

### Colour and depth

- Background: rounded square with a diagonal gradient from `#3AA0F0` to `#005A9E`, radius 112 in the 512-unit canvas.
- Backplate: inset rounded rectangle with a white gradient fading from 10% opacity to transparent, adding subtle depth without a solid panel.
- Highlight: a soft top-left sheen over the blue surface.
- Shadows: a low-opacity, blurred cast shadow beneath every white stroke. There is intentionally no dark shape behind the arrow; an earlier version had one and it was visually too heavy.
- Strokes: white, round caps and joins, with a thin translucent highlight offset slightly up and left to lift the lines off the background.

### Small-size legibility

At 16 and 24 pixels the S, U, and W details cannot survive. Those two ICO frames use a simplified design: a bold upward arrow plus a short horizontal output line. From 32 pixels upward the full geometry is used, with slightly heavier strokes at 32/48 px.

## Geometry reference

All coordinates are in the 512-unit SVG canvas:

- Box left side: cubic from `(128,220)` through `(200,260)` and `(108,328)` to `(164,364)`.
- Box bottom: quadratic from `(180,388)` through `(256,420)` to `(332,388)`.
- Box right side: horizontal mirror of the left side.
- Arrow shaft: `(256,298)` to `(256,94)`.
- Arrow head: `(198,157)` to `(256,94)` to `(314,157)`.

The motif is shifted upward relative to the raw canvas so its visual centre sits near `(256,256)`.

## Project integration

- `src/UnpackStation.csproj` sets `<ApplicationIcon>Assets\Icons\AppIcon.ico</ApplicationIcon>` and declares the 256 PNG as a WPF `Resource` item.
- `MainWindow` and `AboutWindow` set `Icon="pack://application:,,,/Assets/Icons/AppIcon-256.png"` on the window.
- `CrashReportWindow` sets the same image on `Icon` in code.
- WPF-UI draws its own title bar, so `Window.Icon` alone is not visible there. Each `TitleBar` also sets `TitleBar.Icon` to an `ImageIcon` pointing at the same PNG, with a small negative right margin to tighten the gap before the title. Title font size is 14.

## Maintenance notes

1. Treat `AppIcon.svg` as the editable master. Update it first, then re-export every raster from the same geometry so the PNGs and the seven ICO frames stay consistent.
2. Preserve the simplified 16/24 px variants when regenerating; a plain downscale of the 256 px frame becomes muddy.
3. After replacing `AppIcon.ico` or `AppIcon-256.png`, run `dotnet build` so the Win32 icon resource in the executable and the embedded WPF resource are refreshed.
4. Keep the transparent rounded-square silhouette and the restrained white stroke work. Avoid adding gradients or shading inside the white strokes, which reduces contrast at small sizes.
