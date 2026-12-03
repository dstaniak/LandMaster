# LandMaster

A sandbox simulation built with MonoGame. The demo displays one screen of
voxel terrain through an orthographic camera with 45-degree elevation and
45-degree azimuth, in a resizable 1280 by 720 window. Low ground is dark green;
higher ground rises geometrically and becomes lighter in color.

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
terrain. Resizing refits the same terrain without stretching its proportions
or regenerating its data. Areas beyond the map remain dark gray (`#303030`).

## Terrain

The map contains 1280 by 720 voxels, with one height-texture pixel per voxel.
Heights are stored as normalized floats in compact 64 by 64 sectors. The final
sector row extends beyond the map; geometry stops at the requested boundary.

Several seeded sine waves use both world coordinates to form hills and valleys.
Shared wave parameters and normalization keep the terrain continuous across
sector boundaries. The height texture and sector meshes are uploaded once
when the scene loads. The mesh is a continuous surface with one cell per
voxel, using 160 world units for the full normalized height range.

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
tests cover the 45-degree camera, proportional framing, matching sector edges,
finite mesh boundaries and valid triangle indices.

For a visual smoke check, confirm the oblique terrain surface, lighter hills,
sharp colors, gray margins and continuous sector boundaries. Resize the window
and confirm that the same map retains its proportions, then press Escape to
exit. Rendering requires a desktop session with a graphics device.
