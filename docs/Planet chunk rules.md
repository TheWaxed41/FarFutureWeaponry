# Rules for planet chunks

For every chunk of every planet or moon the superlaser breaks. They come from the changes asked for on Kerbin's fragment
(3.18 to 3.22). Kerbin's three pieces follow them, and since 3.37 every other stock planet's and moon's (`src/Core/ChunkPlan.cs`).

## Names and numbers
1. A chunk is called **(Planet)-0(Number)**, on the map, in the save and in every file made for it: `Kerbin-01`, `Duna-02`.
2. 01 is the piece the planet's own KSP body becomes, if one does; the others count up from there, biggest first.
   Only Kerbin's is. All the others' pieces are bodies of ours, 01 the biggest, and the planet's own goes.
   Their orbit lines are the colour of the planet's own, which goes (unless its body stays as 01).
3. A chunk is a real celestial body, made as KSP loads and hidden until its planet breaks. With the setting off, it isn't made.

## How many
- **Large** (Eve): four, 30%, 20%, 20% and 15%. **Medium** (300 km and up: Tylo, Laythe, Duna, Vall): three, 40%, 20% and 10%
  (Kerbin: 10% with the KSC, 40% and 20%). **Small**: two, 50% and 30%. The rest is the debris.
- Any other gas giant: as Jool, without the Kraken.

## Shape
4. It must look like a piece of a sphere, never a sphere or a potato: one face of the planet's old surface, with broken
   sides tapering in to a blunt end where the core was.
5. Its volume is the same share of the planet as its mass.
6. The outline is an uneven polygon with a hard, jagged rim. No two chunks have the same outline.
7. The chunks of one planet fit together: none overlaps another, and what's missing is the debris.
8. The outer face keeps the planet's own ground, at its real heights, smoothed as the planet's is.

## Outer face
9. **It keeps its planet's pattern:** its colours, light and dark areas, and landmarks can be recognised, burnt and darkened.
   Duna's is faintly red, with paler ice at the poles; the Mun's grey, with its dark seas; Minmus's pale green, with its flats;
   Eve's purple; Moho's brown. Kerbin's is grey and black, its sea beds a little darker and bluer.
10. Craters like the Mun's: a few big ones with raised rims and flat floors, more middling, small ones scattered. Not on
    top of each other when big.
11. Only LARGE cracks: long, jagged, forking, joining up into a network, spread evenly. No small or thin ones, no tangles.
12. Cracks are trenches, molten orange in their depths, glowing for ever and by night.
13. Crack edges are sharp at any distance. The look is worked out per pixel, never from the terrain's mesh.
14. No water, air, clouds, plants or scatter.

## Broken sides
15. Split rock in big flat faces with smaller ones on them: angular, not rounded, not cobbled.
16. Layers run through it, round the planet's old centre, so they line up from one chunk to the next.
17. Bare rock in a darker shade of the planet's own.
18. Towards the old core it's still molten, between darker, cooler plates.
19. Icy bodies (Minmus, Vall, Eeloo) show ice in the layers, over rock.

## Look at every distance
20. The same shape and look up close, from space and on the map, with no jump between them and no grid showing.
21. Loose rocks drift round it, by its broken sides only.
22. Everything's drawn by FFW's chunk shader, in place of Parallax's or KSP's.

## Physics and motion
23. Gravity, orbits and spin are about the chunk's own middle, not the planet's old centre.
24. Its pull is what its mass gives at its face.
25. It starts where it broke off, turned as the planet was, and **moves from the first moment**, fast, then slows and drifts
    out onto its new orbit. A planet's chunks fly off **evenly spaced round the explosion**, all at the same speed, in step
    with the debris.
26. Craft on a surviving face survive and go with it, if the chunk is the planet's own body; everything else on the planet dies.
27. The debris cloud stays on the old orbit. Moons go round the parent.
    **A moon's chunks stay round its planet**: out fast, then a gentle drift onto separate orbits (never into the planet or out of its reach).
28. It's kept in the save, and reverting puts the planet back whole.

## Exceptions
29. **Kerbin:** no craters or cracks within about 20 km of the KSC. The KSC works as before; every other site is gone.
30. **Jool** has no ground: no chunks. Its gas is blown off (green and orange, then a green nebula for a year) and its molten
    core is left on its orbit: 5% of its mass, a tenth of its radius. Nothing rocky is flung out.
31. **Gilly, Bop and Pol** are lumps already: rule 4's "piece of a sphere" gives way to a piece of the lump.
32. Cost: the chunks' maps and meshes are made in the background and kept in files, so nothing stutters as a planet breaks.
