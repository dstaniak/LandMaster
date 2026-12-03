# LandMaster

A sandbox simulation built with MonoGame. The demo displays one screen of
voxel terrain from above in a resizable 1280 by 720 window. Low ground is dark
green; higher ground becomes lighter, reaching pale colors on the peaks.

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
terrain. Resizing scales the same complete terrain image with nearest-neighbor
sampling; it does not regenerate the map.

## Terrain

The map contains 1280 by 720 visible voxels, with one texture pixel per voxel.
Heights are stored as normalized floats in compact 64 by 64 sectors. The final
sector row extends beyond the visible map; only the requested area is drawn.

Several seeded sine waves use both world coordinates to form hills and valleys.
Shared wave parameters and normalization keep the terrain continuous across
sector boundaries. The height texture is uploaded once when the scene loads.
A pixel shader maps height to color, with every RGB component increasing as
the height increases. Rendering uses one textured rectangle per frame.

## Structure

- `LandMaster.Desktop`: executable entry point and desktop window setup.
- `LandMaster.Game`: game initialization, terrain data, generator, renderer
  and height-color shader.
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
global sector coordinates, partial edge sectors and invalid coordinates.

For a visual smoke check, launch the game and confirm that hills are lighter
than valleys with no sector seams. Resize the window and confirm the same map
remains visible, then press Escape to exit. Rendering requires a desktop
session with a graphics device.
