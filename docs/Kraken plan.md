# The Kraken in Jool: can it be done?

Research only (3.27.0): nothing here is built but the roar. **Verdict: yes, all of it.** The hard part is making it look good,
not making KSP do it.

## What's asked for
After Jool bursts, an animated Kraken: rough green skin, detailed texture, red eyes, from real folklore. It circles the core a
few times, then leaves the system at about 2,000 times the speed of light, with lensing, chromatic aberration and a glowing
green trail.

## From the folklore
- Pontoppidan (1750s): its back is mistaken for an island or a string of rocks; "horns" rise from the water as tall as masts. He
  thought it a crab, starfish or, most likely, an octopus. It makes a whirlpool as it sinks.
- Olaus Magnus (1539-55): a related sea monster, with flaming red eyes and long horns like a tree's roots. So red eyes fit.
- "Krake" is also a crooked, stunted tree.
- So: an octopus shape, a craggy island of a back, crooked arms like roots, a few tall horns, burning red eyes, and the
  funnel it leaves by as its whirlpool.

## Piece by piece
| Piece | How | Risk |
|---|---|---|
| Model | Sculpted by script in Blender (here already): about 60-100 thousand triangles, 8-10 arms, horns, beak, eyes | **High**: making it look alive and not like a toy. Expect several rounds of pictures |
| Skin | Baked from the sculpt (colour, normal, height, wetness, glow), 4096 px; our own shader | Medium |
| Arms moving | Worked out per vertex in the shader: each arm a chain of arcs with waves running along it. No bones, no animation files | Low: FFW's flesh growths do a simpler version already |
| Body moving | A few parameters by script: breathing, turning, eyes following the ship, arms trailing as it speeds up | Medium |
| Flying round the core | Drawn in scaled space along a scripted path, like the gas and the core. Not a craft or a body: nothing for KSP to lose | Low |
| Inside the nebula | The nebula is drawn over everything, knowing only round bodies. The Kraken needs its own depth drawn for it | Medium |
| Lensing, aberration | FFW has both already (its black hole, phase lens and beam auras) | Low |
| Leaving at 2,000 c | 6 x 10^11 m/s: from Jool past the edge of the system in a fraction of a second. So the going is staged: it gathers, space bends round it, it stretches, and it's gone, over 2-3 seconds | Low |
| Trail | A glowing ribbon along the way it went, fading over minutes, on the map too | Low: only how far the cameras draw needs care |
| Cost | One mesh this size, drawn once, is small beside the parts of the ship | Low |

Free ready-made models: none found that's good, rigged and clearly free to share. Bought ones can't be shipped in a mod
whose files are open to all. So it's made here.

## Order of work
1. The model, still: pictures from several sides to agree on the look before anything moves.
2. Skin and eyes, close to and far off.
3. Arms and body moving, shown as pictures in a row.
4. Into the game: out of the bursting gas, round the core, behind and in front of it, in the nebula.
5. The leaving: lens, aberration, stretch, trail, a last roar.

## Decided (2026-12-21)
- About 6,000 km long. A sleek squid's body with ragged fins, two red eyes (one a side), 8 thick arms with glowing suckers, 2 long
  clubbed tentacles, dozens of fine tendrils. Clear and smooth like Maris (Elden Ring Nightreign), emerald to mint, with
  filaments, sparks, a glowing heart and vessels that pulse as it swims. (Not the rough skin first asked for.)
- It swims in bursts: arms spread, then close and drive it on, everything trailing after.
- Its outline and red eyes show in the gas, curled round the core; it opens out; 3 weaving loops in about 40 s; roars again; off
  straight away from Kerbol; gathers, space bends, it stretches and snaps away (about 3 s).
- It watches the ship, and shakes and pushes it if close. It never destroys it.
- Its trail is like its body and fades over about 10 minutes, on the map too.
- Pictures approved first, then a clip, then the game. The model: `models/Kraken/build.py`.

## In the game (3.29.0)
- `assets/Kraken/kraken.bin`: the mesh, from `build.py -- <file> --game` (`game.py`). Limb corners are kept as places along a limb.
- `src/Core/KrakenSwim.cs`: `swim.py` again in C#. The tests compare the two: change both together. `KrakenShow`: what it does, when.
- `src/Ksp/Superlaser/Kraken.cs`: swims on another thread, a few steps ahead; draws it into its own picture before scaled space.
- `Kraken.shader` (the flesh, moved on the graphics card), `KrakenGas.shader` (puts it in the nebula at its depth), `GasBody.cginc`
  (the gas itself, shared with `GasCloud.shader`).

## After the first test (3.30.0)

- Starts nearer the core, every limb held within 0.97 radii (Jool's air ended at 1.033) until the first stroke.
- Felt within 1 Kraken (was 0.35), up to 15 m/s² (was 5), with a slow turn; logged as it goes by.
- Dimmer eyes. The burst's rays, ring and flash cut down so it can be seen; the 3.27 nebula is back.

## Leaving (3.31.0)

- `KrakenRoute` (KrakenSwim.cs): which stroke it leaves on (13th to 16th) and how wide it turns, chosen to bend least and stay clear
  of the core. One stroke left out, arms wide: the roar. Four strokes, up to 1.9 times as fast. Then the jump.
- `KrakenShow`: the jump's timing (gather 0 to 1.2 s, drawn out from 1.1, gone at 2.6), its flash and ripple, the trail's fading.
- `KrakenJump.shader`: the lens, flash and ripple, on a sphere 9 Krakens in radius, from a copy of the screen.
  `KrakenTrail.shader`: the ribbon. `krakenJump.ogg`: `tools/kraken_jump_sound.py`, all worked out, nothing recorded.

## After its test (3.32.0)

- Two loops (`KrakenRoute.Loops`), strokes 7 to 9; two or three strokes to the jump, about 6.1 Krakens from the core (`Off`; 12.3 before).
- `ScreenFx.Jolt` as it jumps, `KrakenShow.Tremble` before. `GasBurst.Green`: how far the orange has gone.

## Its voice, and the start of it (3.33.0)

- The user picked whale-like calls with quiet underwater rushes. `KrakenShow.Calls` (2.2, 9.4, 16.6 s after the burst; 7 s each,
  over before the earliest roar), a rush at each stroke (`KrakenShow.Rush`: louder within 4 lengths). `tools/kraken_voice_sound.py`.
- It's drawn whole from the burst on (no Light/There/Eyes): the flash (`Shroud` in GasBody.cginc) hides it and thins in under a second.
- `GasBurst.Swollen` (1.113 of Jool's radius): the burst's ball starts there; `Least`, `Fresh` keep it from ever drawing in.

## The choir and the jump's sound (3.34.0)

- `krakenDrone.ogg` (24 s loop, stereo) at `GasGiant.HumGain`, down to `Under` of that while a call, the roar or the jump is loud.
- The jump is two sounds: `krakenWindUp.ogg` from `KrakenShow.WindUp` (1.2 s) before it gathers itself, cut as it goes;
  `krakenJump.ogg`, set off by its going. All three made by `tools/kraken_jump_sound.py`.
