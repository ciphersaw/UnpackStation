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

The mark is an opened archive box drawn in an oblique projection with an upward arrow rising out of it, expressing the core action of the product: taking content out of an installer and placing it into a chosen folder.

The box is built from three groups of white line work:

- **Back flaps** - the two upper flaps are open outlines. Each one is drawn as a three-sided shape that stops short of the arrow, so the opening reads as a gap rather than a closed panel.
- **Front flaps** - the two lower flaps are closed parallelograms that meet in the middle of the box. Their inner corners overlap slightly on the vertical axis, which produces the small solid junction in the centre of the mark.
- **Box body** - two outer walls, one centre edge and a V-shaped bottom. The body is separated from the flaps by a gap, so the container reads as an independent volume.

The arrow is an independent filled shape. Its head is a triangle with a softly rounded tip and rounded base corners, and its shaft is deliberately heavier than the box strokes so the direction of travel stays readable at small sizes.

### Proportions

Every edge runs in one of two directions: the shallow edges at about 25 degrees (`dy/dx` close to 0.47) and the steep edges at about 52 degrees (`dy/dx` close to 1.28). The vertical edges of the box body and the arrow shaft are the only other direction. Keeping to this small set of angles is what makes the mark look constructed rather than drawn.

The motif is centred on the vertical axis `x = 256` and occupies roughly `x` 105 to 407 and `y` 92 to 420, which leaves a comfortable margin inside the rounded square.

### Colour and depth

- Background: rounded square with a diagonal gradient from `#3AA0F0` to `#005A9E`, radius 112 in the 512-unit canvas.
- Backplate: inset rounded rectangle with a white gradient fading from 10% opacity to transparent, adding subtle depth without a solid panel.
- Highlight: a soft top-left sheen over the blue surface.
- Shadows: a low-opacity, blurred cast shadow beneath the box line work only. There is intentionally no shadow behind the arrow: the shadow fell into the gap between the arrow head and the flaps and read as a smudge.
- Strokes: white, 20 units wide, round caps and joins, with a thin translucent highlight offset slightly up and left to lift the lines off the background. The arrow shaft uses a 28-unit stroke.
- Arrow: a flat white shape with no shadow, no outline and no highlight. Keeping it free of extra layers is what stops it looking like it is hovering over the box.

### Small-size legibility

At 16 and 24 pixels the flaps cannot survive: the strokes would be thinner than a pixel and the flap interiors would close up. Those two ICO frames therefore use simplified designs:

- **16 px** - a bold arrow above a thick U-shaped container.
- **24 px** - the arrow, the two front flaps and the box body, drawn with heavier strokes and without the back flaps.

From 32 pixels upward the full geometry of `AppIcon.svg` is used.

## Geometry reference

All coordinates are in the 512-unit SVG canvas. Every left-hand shape has a mirrored twin on the right; mirror `x` about 256.

- Back-left flap (open): `(194.6,141.6)` to `(115.6,177.8)` to `(145,220.3)` to `(217,184.1)`. Both ends are free round caps.
- Front-left flap (closed): `(145,220.3)` to `(114.5,261.2)` to `(216.8,309.6)` to `(248.2,269.5)` and back to the start.
- Box left wall: `(145,311.9)` straight down to `(145,337.3)`, then a quadratic curve with control point `(145,357.2)` to `(170.8,369.5)`, then a straight run to the bottom apex `(256,410.1)`.
- Box centre edge: `(256,312.3)` to `(256,410.1)`.
- Arrow head: triangle with apex `(256,85.7)` and base corners `(210.9,156.7)` and `(301.1,156.7)`; corner radius 7.8 at the tip and 8.4 at the base.
- Arrow shaft: `(256,135.7)` to `(256,226.9)`, 28 units wide with a round cap.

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
5. Keep the two edge angles and the stroke weights when adjusting the mark. Changing them makes the flaps look skewed and the arrow lose its emphasis.
6. Keep the arrow out of the shadow and highlight layers. Adding either one puts a visible halo around the arrow head that is not present in the reference artwork.
