# LandMaster

A sandbox simulation built with MonoGame. The initial application displays an
empty, dark-gray (`#303030`) game screen in a resizable 1280 by 720 window.

## Run

Install the .NET 10 SDK, then run from the repository root:

```sh
git submodule update --init --recursive
dotnet run --project LandMaster.Desktop
```

Press Escape or close the window to exit. Resizing fills the entire game area
with the same background color.

## Structure

- `LandMaster.Desktop`: executable entry point and desktop window setup.
- `LandMaster.Game`: game initialization and the empty scene.
- `MonoGameLibrary`: shared engine submodule, pinned to the same revision used
  by DUI. Provides the game loop, graphics device, scene lifecycle and input.

The desktop/game/scene split follows DUI. Drawing currently clears the window
backbuffer directly; there are no terrain, game UI, assets or custom shaders.

See the [class map](Docs/ClassMap.html) for the startup and drawing flow.

## Validation

```sh
dotnet build LandMaster.slnx
dotnet build LandMaster.slnx -c Release
```

For a visual smoke check, launch the game, resize the window, confirm the whole
game area stays dark gray, and press Escape to confirm a clean exit. Rendering
requires a desktop session with a graphics device.
