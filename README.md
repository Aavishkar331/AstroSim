# AstroSim

A 3D astronaut simulator in Unity 6 (HDRP). Walk to the rocket, fly it to orbit by hand, dock with a space station, do a spacewalk, land back in the sea, then land on the Moon.

![Title screen](docs/title.jpg)

## Download

[Windows](https://github.com/Aavishkar331/AstroSim/releases/latest/download/AstroSim-Windows.zip) or [Linux](https://github.com/Aavishkar331/AstroSim/releases/latest/download/AstroSim-Linux.zip), about 500 MB each. Unzip and run, no install. Needs a graphics card that can handle a modern 3D game.

## Chapters

| # | Chapter | What you do |
|---|---|---|
| 1 | Boarding | Walk or drive a buggy to the tower lift and strap in |
| 2 | Launch | Flip six switches, steer the ascent, stage, cut the engine at the right orbit |
| 3 | Zero-G | Unbuckle and float around the cabin |
| 4 | Docking | Line up the capsule and touch the port at under 0.45 m/s |
| 5 | Space station | Live and work inside the station |
| 6 | Spacewalk | Repair the solar wing with a jetpack |
| 7 | Return to Earth | Deorbit burn, heat shield, parachutes, splashdown |
| 8 | Jetpack race | Race around the station |
| 9 | Moon landing | Land the lander, plant the flag, drive the rover |

Easy, Normal and Hard, with three stars per chapter.

## How it works

- **Ascent and re-entry are integrated in small fixed steps**, with gravity that falls with height, thrust, burning fuel and dynamic pressure. Re-entry adds drag and lift.
- **The ship stays at the origin and the world moves**, so there is no float jitter 200 km up.
- **The scene is built by code.** One menu item generates the rocket, station, launch pad, Moon, materials and textures.
- **Flight report:** after a launch, your path is drawn against the planned one, with what went wrong.

![Flight report](docs/flight-report.jpg)
![Splashdown](docs/splashdown.jpg)

## Open the project in Unity

1. Clone the repo and open it in Unity **6000.6.7f1**.
2. Click **AstroSim > Build Launch Scene** and wait. This makes the scene and about 670 MB of generated assets, which are not in git.
3. Open `Assets/AstroSim/Launch.unity` and press Play.

Keys: `W A S D` move or steer, `E` use, `V` first or third person, `R` retry, `M` menu, `C` flight report.

## Credits

Built with AI help (Claude through Unity MCP). Earth images and spacesuit models from NASA. Walking motion from the CMU motion capture database.
