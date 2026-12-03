# LandMaster

A sandbox simulation built with MonoGame. The demo displays a 3 by 3 sector
terrain through an orthographic camera with 45-degree elevation and azimuth,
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

Press Escape or close the window to exit. Each launch creates a new random
terrain. Resizing shows more or less of the same terrain at a fixed scale,
without regenerating its data. Areas beyond the map remain dark gray (`#303030`).

## Terrain

The map contains 192 by 192 voxels: 36,864 cells in nine complete 64 by 64
sectors. Its size is independent of the window resolution. Heights are stored
as normalized floats, with one height-texture pixel per voxel.

The camera keeps a fixed scale of 10 pixels per world unit. At 45-degree
elevation and azimuth, a flat voxel projects to a diamond about 14.14 by 10
pixels. The view looks at the map center at its sampled terrain height; it does
not shrink the whole map to fit the window. Terrain can extend past the screen
edges, and resizing changes the visible area while preserving cell size.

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
call and all sectors share the same index buffer; data is not rebuilt per frame.

## Structure

- `LandMaster.Desktop`: executable entry point and desktop window setup.
- `LandMaster.Game`: game initialization, terrain data, generator, camera,
  sector meshes, renderer and terrain shader.
- `LandMaster.Tests`: GPU-free terrain regression checks.
- `MonoGameLibrary`: shared engine submodule, pinned to the same revision used
  by DUI. Provides the game loop, graphics device, scene lifecycle and input.

The desktop/game/scene split follows DUI. This demo covers a single terrain
view; scrolling, new-sector streaming and flora/fauna simulation are later work.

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
indices.

For a visual smoke check, confirm the oblique terrain surface, lighter hills,
distinct voxel colors and continuous sector boundaries. The map can extend
beyond the window; any visible area outside its boundary is gray. Resize the
window and confirm that voxel size stays fixed as the visible area changes,
then press Escape to exit. Rendering requires a desktop session with a graphics
device.
