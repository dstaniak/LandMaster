# LandMaster

A sandbox simulation built with MonoGame. The demo generates terrain sectors
as the view moves, through an orthographic camera with 45-degree elevation
and an initial 45-degree azimuth in a resizable 1280 by 720 window. Sand is
yellow-orange, clay is brown and soil is dark neutral gray (base RGB 0.15).
Higher ground rises geometrically and becomes brighter. Moisture adds blue
Bayer-dithered pixels within each voxel.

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
terrain seed. Moving, rotating, zooming and resizing load the sectors needed
for the current view. Returning to a location restores the same terrain.

## Camera controls

| Device | Pan | Rotate | Zoom |
| --- | --- | --- | --- |
| Keyboard | WASD, relative to the view | Q / E | Z in / X out |
| Mouse | Drag with the right button | Drag horizontally with the middle button | Z / X |
| macOS trackpad | Scroll with two fingers | Shift + two fingers horizontally | Pinch / spread fingers |

The terrain follows a drag or two-finger scroll. Ordinary mouse-wheel scrolling
also pans; Shift plus horizontal scrolling rotates. Left clicks and left-button
drags are reserved for game actions. Keyboard movement has the same screen
speed diagonally and along one axis.

Rotation and zoom keep the camera target at the screen center. Elevation stays
at 45 degrees; zoom ranges from 0.25 to 4 times the initial scale. Panning
continues beyond the original demo area in every direction, including negative
world coordinates, and keeps the initial target height. Losing focus resets
drag continuity and pending gestures. The debug overlay can capture keyboard
or pointer input without moving the camera.

Native trackpad gestures currently target macOS. Other systems retain the
keyboard and mouse path; their touchpad gestures have not been implemented.

## Terrain

The world is divided into 64 by 64 voxel sectors generated on demand. The
loaded area covers the viewport at every possible terrain height, with one
extra sector around it. Its size depends on the view, rotation and zoom,
rather than a fixed map boundary. Each sector stores normalized float heights
for 65 by 65 vertices, including its shared right and bottom edges, and uses
a 64 by 64 data texture with one pixel per voxel. RGBA stores the quantized
height and raw moisture, subsoil and flora enum values, respectively.

The initial camera scale is 10 pixels per world unit. At its initial 45-degree
elevation and azimuth, a flat voxel projects to a diamond about 14.14 by 10
pixels. The view starts at world X/Z = (96, 96), the center of the original
3 by 3 sector sample, at its sampled terrain height. Resizing changes the
visible area while preserving the selected zoom. The camera depth range grows
with the view height and zoom to keep visible terrain inside the clipping planes.

Six seeded sine waves use both world coordinates to form hills and valleys.
The initial wavelength is 128 voxels (two sectors), with a random variation of
15% on each axis. Wavelength and amplitude halve with each successive octave.
Shared wave parameters and normalization keep the terrain continuous across
sector boundaries, including negative coordinates. Each sector mesh and data
texture are uploaded when that sector enters the loaded area. Existing sectors
are reused; distant CPU data and GPU resources are released. A batch of four
or more missing sectors computes its heights in parallel; the game thread
waits for the batch, updates the cache and uploads GPU resources. Smaller
batches are generated directly on the game thread. The retained seed
and generator reproduce identical tile data when a sector is loaded again. The
mesh is a continuous surface with one cell per voxel, using 32 world units for
the full normalized height range.

For this preview, three equal-width subsoil zones repeat every 192 voxels,
with their order shuffled by the world seed. Each 192 by 192 region has two
random puddles per subsoil, chosen at lower and higher elevations. Moisture
decreases from Full at the center to Dry at the rim. Puddles regenerate from
the seed and region coordinates, independently of sector loading order.

A vertex shader projects this surface through the camera. A pixel shader
selects the subsoil color and scales its brightness with height. A complete
8 by 8 Bayer pattern repeats inside every voxel, using its local UV coordinates.
Moisture levels 0 to 7 select progressively more of the 64 pattern samples,
from zero for Dry to all 64 for Full. Each selected sample mixes blue equally
with the local subsoil color (50% opacity), then height scales its brightness.
The pattern stays attached to each voxel as the camera moves. Flora is ignored.
Output is opaque (alpha 1)
and rounded to exact RGB8 levels. Point sampling, no mipmaps and disabled
multisampling keep the moisture pattern sharp. A flat voxel initially projects
to about 14 by 10 pixels. Zooming out makes some pattern details too small
to distinguish.
A depth buffer hides terrain behind nearer slopes. Each sector uses one draw
call and all sectors share the same index buffer. Camera revisions and viewport
changes update the projection uniform and the required sector rectangle. Only
a change to that rectangle updates residency, so moving within the loaded area
does not rebuild its terrain. Memory use follows the current view rather than
the distance traveled.

## Structure

- `LandMaster.Desktop`: executable entry point and desktop window setup.
- `LandMaster.Game`: game initialization, terrain data, generator, camera,
  input controller, macOS gesture bridge, sector meshes, renderer and shader.
- `LandMaster.Tests`: GPU-free terrain regression checks.
- `MonoGameLibrary`: shared engine submodule, pinned to the same revision used
  by DUI. Provides the game loop, graphics device, scene lifecycle and input.

The desktop/game/scene split follows DUI. The demo streams procedural terrain;
flora/fauna simulation and persistent changes to the world are later work.

See the [class map](Docs/ClassMap.html) for the startup and drawing flow.

## Validation

```sh
dotnet build LandMaster.slnx
dotnet build LandMaster.slnx -c Release
dotnet run --project LandMaster.Tests
```

The 26 regression cases check seed reproducibility, height range and variation,
global sector coordinates, negative coordinates, sector reuse and deterministic
regeneration after eviction, including parallel batch preparation. They also
check subsoil proportions, moisture levels, puddle elevations and RGBA packing.
View tests
cover the 45-degree camera, fixed pixel scale, visible-sector coverage and depth
after rotation, zoom and resizing,
matching sector edges, local texture coordinates and valid triangle indices.
Control tests cover unrestricted camera-relative panning, orbiting, zoom bounds,
keyboard and button mappings, gesture deltas, UI capture and focus resets.

For a visual smoke check, confirm the oblique terrain surface, lighter hills,
three subsoil colors, crisp blue moisture patterns within individual voxels
and continuous sector boundaries.
Check that puddle centers are wetter than their rims. Travel beyond the
original area in all directions, then return and confirm the same hills. Zoom
out and rotate to reveal more sectors, checking for gaps at screen edges.
Resize the window and confirm that voxel size stays fixed at the selected zoom.
Exercise WASD, QE, ZX, both camera drag buttons and the three trackpad gestures.
Check that left-button dragging does not move the view, and that returning from
another app or the debug UI does not replay a drag or gesture. Real macOS
trackpad gestures require a manual device check; the GPU-free tests use input
snapshots. Press Escape to exit. Rendering requires a desktop graphics device.
