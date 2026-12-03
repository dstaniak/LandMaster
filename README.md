# LandMaster

A sandbox simulation built with MonoGame. The demo displays a 3 by 3 sector
terrain through an orthographic camera with 45-degree elevation and an initial
45-degree azimuth,
in a resizable 1280 by 720 window. Low ground is dark green; higher ground rises
geometrically and becomes lighter in color.

## Run

Install the .NET 10 SDK, then run from the repository root:

```sh
git submodule update --init --recursive
dotnet run --project LandMaster.Desktop
```

The shader is compiled with MonoGame's content pipeline. On macOS/Linux this
requires Wine configured for MGFXC and the `MGFXC_WINE_PATH` environment
variable, as in DUI. The local tool manifest pins the content builder version;
the build restores it automatically.

On macOS, Xcode Command Line Tools are also required. The game project builds
an AppKit gesture bridge with `xcrun clang` and copies its universal arm64/x64
library beside the game. It reads events only for the game window.

Press Escape or close the window to exit. Each launch creates a new random
terrain. Resizing shows more or less of the same terrain at a fixed scale,
without regenerating its data. Areas beyond the map remain dark gray (`#303030`).

## Camera controls

| Device | Pan | Rotate | Zoom |
| --- | --- | --- | --- |
| Keyboard | WASD, relative to the view | Q / E | Z out / X in |
| Mouse | Drag with the right button | Drag horizontally with the middle button | Z / X |
| macOS trackpad | Scroll with two fingers | Shift + two fingers horizontally | Pinch / spread fingers |

The terrain follows a drag or two-finger scroll. Ordinary mouse-wheel scrolling
also pans; Shift plus horizontal scrolling rotates. Left clicks and left-button
drags are reserved for game actions. Keyboard movement has the same screen
speed diagonally and along one axis.

Rotation and zoom keep the camera target at the screen center. Elevation stays
at 45 degrees; zoom ranges from 0.25 to 4 times the initial scale. Panning stops
at the finite map's boundaries and keeps the initial target height. Losing
focus resets drag continuity and pending gestures. The debug overlay can
capture keyboard or pointer input without moving the camera.

Native trackpad gestures currently target macOS. Other systems retain the
keyboard and mouse path; their touchpad gestures have not been implemented.

## Terrain

The map contains 192 by 192 voxels: 36,864 cells in nine complete 64 by 64
sectors. Its size is independent of the window resolution. Heights are stored
as normalized floats, with one height-texture pixel per voxel.

The initial camera scale is 10 pixels per world unit. At its initial 45-degree
elevation and azimuth, a flat voxel projects to a diamond about 14.14 by 10
pixels. The view starts at the map center at its sampled terrain height.
Terrain can extend past the screen edges. Resizing changes the visible area
while preserving the selected zoom; it never fits the whole map automatically.

Six seeded sine waves use both world coordinates to form hills and valleys.
The initial wavelength is 128 voxels (two sectors), with a random variation of
15% on each axis. Wavelength and amplitude halve with each successive octave.
Shared wave parameters and normalization keep the terrain continuous across
sector boundaries. The height texture and sector meshes are uploaded once
when the scene loads. The mesh is a continuous surface with one cell per
voxel, using 32 world units for the full normalized height range.

A vertex shader projects this surface through the camera. A pixel shader maps
height to color, with every RGB component increasing as the height increases.
Colors are rounded to exact RGB8 levels to avoid spatial dithering, while point
sampling and disabled multisampling preserve sharp voxel colors and edges.
A depth buffer hides terrain behind nearer slopes. Each sector uses one draw
call and all sectors share the same index buffer. Camera revisions and viewport
changes update the projection uniform without rebuilding terrain data.

## Structure

- `LandMaster.Desktop`: executable entry point and desktop window setup.
- `LandMaster.Game`: game initialization, terrain data, generator, camera,
  input controller, macOS gesture bridge, sector meshes, renderer and shader.
- `LandMaster.Tests`: GPU-free terrain regression checks.
- `MonoGameLibrary`: shared engine submodule, pinned to the same revision used
  by DUI. Provides the game loop, graphics device, scene lifecycle and input.

The desktop/game/scene split follows DUI. This demo explores one finite terrain
map; new-sector streaming and flora/fauna simulation are later work.

See the [class map](Docs/ClassMap.html) for the startup and drawing flow.

## Validation

```sh
dotnet build LandMaster.slnx
dotnet build LandMaster.slnx -c Release
dotnet run --project LandMaster.Tests
```

The regression suite checks seed reproducibility, height range and variation,
global sector coordinates, partial edge sectors and invalid coordinates. View
tests cover the 45-degree camera, fixed pixel scale across window and map sizes,
depth bounds, matching sector edges, finite mesh boundaries and valid triangle
indices. Control tests cover camera-relative panning, orbiting, zoom bounds,
keyboard and button mappings, gesture deltas, UI capture and focus resets.

For a visual smoke check, confirm the oblique terrain surface, lighter hills,
distinct voxel colors and continuous sector boundaries. The map can extend
beyond the window; any visible area outside its boundary is gray. Resize the
window and confirm that voxel size stays fixed at the selected zoom. Exercise
WASD, QE, ZX, both camera drag buttons and the three trackpad gestures. Check
that left-button dragging does not move the view, and that returning from
another app or the debug UI does not replay a drag or gesture. Real macOS
trackpad gestures require a manual device check; the GPU-free tests use input
snapshots. Press Escape to exit. Rendering requires a desktop graphics device.
