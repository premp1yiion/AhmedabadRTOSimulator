# Ahmedabad RTO 3D Driving Test Simulator (GJ-01)

A realistic 3D four-wheeler (LMV) driving test simulator modeled after the **Ahmedabad RTO (GJ-01)** official 6-step Automated Driving Test Track (ADTT) diagram. Includes both an instant-play **WebSimulator (Three.js PBR)** edition and the **Unity 6 (URP)** project source.

## Official 6-Step Track Layout (Right-Handed 3D Coordinates)

1. **1. Entry** — Start heading North (`-Z`) under the steel lattice overhead gantry with `30 km/h` limit sign and rumble strip, then turn **LEFT (`[Z]`)** onto the top North ramp.
2. **2. Gradient / Slope Test** — Drive West up the concrete incline with steel railings, stop inside the yellow box for `1.5s` (`<30 cm` max rollback), and descend cleanly into the NW left turn (`[Z]`).
3. **3. Parallel Parking** — Head South along the West edge; the roomy **`8.4 m × 3.35 m`** bay sits on your **LEFT (inner East side)** with IR bollards, wheel stoppers, ultrasonic beep cadence, and rock-steady car-up `TOP` view assist.
4. **4. Tilted Figure-8 Maneuver** — Turn LEFT (`[Z]`) onto the South road and enter the diagonal Figure-8 via the proper **two-lane `IN ↑ | OUT ↓` throat** (single shared orange gate), complete both loops, and exit the same gate.
5. **5. Dead End #1 → Reverse-S → Dead End #2** — Drive East to Dead End #1, shift into Reverse (`[R]`), and reverse North up the S-curve alley to Dead End #2 (forward gear fails Reverse-S!).
6. **6. Exit / Finish** — Shift to Drive (`[D]`), head East, turn **RIGHT (`[X]`)** down the Exit lane, and stop inside the Finish box for your automated **PASS / FAIL + Grade (`A+ / A / B / C`)** scorecard.

## Key Features (WebSimulator)

- **Toyota Fortuner SUV (India Spec)** — Default *Platinum White Pearl* with trapezoid chrome front grille, Toyota oval emblems, Bi-Beam LED headlamps + DRLs, side running boards, raised roof rails + sunroof, `18"` 6-spoke radial machined alloy wheels, `FORTUNER` embossed chrome tailgate garnish, L-shaped ruby LED tail-lamps, right-side chrome exhaust, and 6 official Fortuner paint swatches in Settings.
- **High-Visibility Turn Signals** — Vivid daylight amber LED blinkers with flash halos on rear corners, ORVM wing mirrors, and front corners (`[Z]` Left / `[X]` Right / `[H]` Hazard).
- **Crisp No-Fog PBR Graphics** — Weathered bitumen asphalt with true world-meter UV tiling, Sobel tangent-space normal maps on track/curbs/grass/iron/concrete, `4096×4096` afternoon shadows, HDR-style sky reflections, lattice truss gantries with dual-side floodlights, upright double-sided road signs, organic displaced tree canopies, warm Ahmedabad skyline, and distant hazy hills.
- **30 km/h Max Speed Limit** across all stages, **3 Transmission Modes** (`Automatic`, `Manual Auto-Clutch`, `Manual With Clutch`), and **4 Camera Views (`V`)** (`TPP`, `FPP` RHD cockpit with live mirrors, `Hood`, and rock-steady car-up `TOP`).
- **AI Coach (`[T]`)** — Built-in interactive chatbot trained on the official 6-step GJ-01 track rules, signal timing, parking technique, and `30 km/h` limit (plus optional Gemini API key support in Unity).

## Controls

| Key | Action |
|---|---|
| `W / S` or `↑ / ↓` | Accelerate / Brake |
| `A / D` or `← / →` | Steer Left / Right |
| `Space` | Toggle Handbrake |
| `B` | Toggle Seatbelt |
| `Z / X / H` | Left Indicator / Right Indicator / Hazard Lights |
| `Q / E / R` | Shift Down / Shift Up / Toggle Reverse |
| `C` or `Left Shift` | Clutch Pedal (`Manual With Clutch` mode) |
| `F` | Horn |
| `L` | Toggle Headlights |
| `M` | Mute / Unmute Audio |
| `I` | Ignition Start / Stop |
| `V` | Cycle Camera (`TPP → FPP → Hood → TOP`) |
| `T` | Toggle AI Coach Chatbot |
| `Right/Left Mouse Drag` | Orbit in TPP / Glance in FPP |
| `Mouse Wheel` | Zoom Camera Distance (TPP) |
| `Esc` or `P` | Pause Menu |

## Quick Start — WebSimulator (No Install Required)

Double-click **`WebSimulator/start_simulator.bat`** (or serve `WebSimulator/` with any static HTTP server and open `http://127.0.0.1:8765/`).

## Quick Start — Unity 6 (URP)

1. Open `AhmedabadRTOSimulator` in **Unity 6 (`6000.3.31f1`)** (or newer signed Unity 6 LTS).
2. In the menu bar, click **`RTO Simulator → Build Complete Ahmedabad RTO Scene`**.
3. Click **`RTO Simulator → Validate Scene Integrity`** and press **Play ▶**.

## Tech Stack

- **WebSimulator:** HTML5, CSS3, JavaScript (ES6+), Three.js r128 (WebGL PBR + procedural `CanvasTexture` & normal maps), Web Audio API
- **Unity Project:** Unity 6 (URP), C#, ScriptableObject test configuration (`Assets/Config/AhmedabadGJ01TestConfig.asset`)
