# Changelog

## 3.54.0

- **Rust weapons speed up the craft they hit instead of slowing it:** 20% faster for 1 second for each TPR-10 pulse, twice as fast for 5 seconds for the AIM-50C Chronos. The craft really flies that much faster,
  its sounds, plumes and animations with it, then settles back to the speed it had. In the air, double speed means about four times the drag and strain.
- **Anti-tachyons**, a new resource that runs backwards through time, and the **TC-13 Anti-Tachyon Stasis Cell** that holds them.
- **The Mk 5 Tachyon Void Bomb** annihilates tachyons with anti-tachyons to stop time: one of each per second. It carries 60 of both, in two new tubes on its side.

## 3.53.1

- **Fixed: 3.52.1 was broken on an ordinary KSP 1.12.5.** The download had been built for a newer version of Unity. FFW's windows (the CommNet Signal Map, the Consciousness Readout, the firing console,
  the guide) didn't open, several parts and effects didn't start, planets destroyed in a save weren't restored, and an error about UnityEngine.UICommonModule repeated in the log.
- **The Optical Tracking Camera and the Orbital Reconnaissance Camera** should no longer show a black view.

## 3.53.0

- **Minor Planets Expansion's 15 bodies can be destroyed too**, if you have it installed. Each breaks into two pieces to orbit and land on, in its own colours; Ervo's air and sea, the comets' comas and
  the rings go with it.
  - The smallest are mostly hills, some higher than the body is wide: their pieces, explosions and debris are sized to what's really there.
- Eeloo can be destroyed with Minor Planets Expansion's new surface for it.
- With only one of Outer Planets Mod and Minor Planets Expansion installed, the other's planets aren't reported missing.

## 3.52.1

- The two example craft start with their capacitor banks full.

## 3.52.0

- **Capacitor banks have a slider in the editor for how much charge they start with** (none by default), so a superlaser or a bomb needn't carry power for its first shot.
- **Ash on the KSC of Kerbin's fragment:** its buildings, roads and other mods' bases there are a little darker, to match the ground.
- **Planets:** craft orbiting a planet or moon as it's destroyed keep their speed; a destroyed planet no longer stays destroyed in a scenario, training or mission
  started afterwards; the VAB, the SPH and the main menu have their music back after a visit to a broken Kerbin; clouds don't come back doubled; destroying Kerbin from
  elsewhere leaves Parallax's rocks there alone. A beam leaves no rocky crater on a gas giant.
- **Superlaser:** the bending of space round the beams shows whenever they're on, not only as the view shakes; its sounds stop with the game paused; the firing console goes with the
  interface (F2); a ship that has undocked no longer shuts down another's generators; firing a generator with no conduit no longer blows up the banks of another.
- **Superlaser parts in the editor:** a bent conduit's end stays where it is when a craft is loaded; one attached by its bending end swings the right way; copied capacitor banks and modulators can have
  all their ports.
- **Weapons:** a minefield keeps its mines over a second save and load; kinetic rods steer true from a fast craft; a second K.R.A.K.E.N. hit no longer leaves parts out of place and unbreakable;
  antennas come back after a blackout that ends in a time stop; drones fly on when their pod is gone; ASAT missiles with nothing to hit destroy themselves; the cloak hides the LT-12 tube;
  the tractor beam no longer over-pulls parts with small parts on them; antimatter and tachyons are safe in high time warp.
- Copies of parts in the editor no longer carry the first one's sparks, tendrils and overlays.
- Less work each frame in several places, and old code cleared out.
- The README lists the mods needed, the optional ones and those likely to clash.

## 3.51.1

- **Gas giants boil again before they burst** (Jool, Sarnus, Urlum, Neidon), and a bomb's plume there shows again: 3.50.0 hid them.
- **The hole in a rocky planet's air** follows the far view while the planet's being destroyed.
- **Two example craft**, an Accumulator Bomb and a Tributary Super Laser, in the SPH's stock craft.
- TB-D5 Heavy Gravitational Flux Dampener: no more flicker on its underside and its name plate.

## 3.51.0

- **A guide in the editor:** the Guide button in FFW's toolbar window shows how to build a superlaser and a bomb, in six steps each with a drawing.
- **The editor's figures are right for a bomb:** the reflector that sets it off is no longer called a mistake, nor its own beam counted as a
  tributary, and the firing energy is what its generators put in.

## 3.50.0

(Shaders changed.)

- **Mirrors:** beams are cut off along a mirror's face, and no longer stick out behind it.
- **Zooming in on a planet being destroyed** no longer fades the effect away: it stays till the camera's a few km from the ground, and for two
  minutes after it blows.
- **The KSC's grass** after Kerbin's end is as dark as the ground round it: a little of the tarmac's colour showed through.
- **The toolbar window** is as big as KSP's UI scale says, and in the editor shows the energy of one firing.
- **Shorter text in the parts' windows**, and lines that said nothing new are gone.

## 3.49.0

(Shaders changed.)

- **Craters on planets' pieces**, from beams and from blasts: dug out of the ground as on a whole planet, with a raised rim, burnt ground, molten
  rock that cools, and no trees left. On a broken side they go into the side. Kept in the save; they go when the planet's put back together.

## 3.48.0

(Shaders changed.)

- **Charred ground.** What's left of a destroyed planet is far darker, and close to one colour close up, with soft lighter and darker patches
  kilometres across, as the Mun has. Its small cracks and stones stand out less. Its old sea beds differ less from the rest.
- **The KSC after Kerbin's end:** no birdsong or wind, and its pools are dried up (burnt ground where the water was, and no plants).
- **Out of the VAB's and SPH's doors** you see what's there: the burnt ground under a black sky with stars, not grass and blue sky.

## 3.47.0

- **The superlaser's numbers in the editor.** There, FFW's toolbar button shows the power of each tributary and of all of them, the dampening
  it has and needs, how long it can fire, its heat (with SystemHeat), and the first thing wrong along the beam's path. Point at a tributary
  to light it up on the ship.
- **A quarter of the heat** from beam generators, power modulators and reflectors. Without SystemHeat, a generator fires for 40 s, not 10.
- **Planets take half the power for their mass** (Kerbin 980,000; Jool 78 million). The least, 500,000, is as it was.
- **Beams change where something changes them.** They leave the generator plain and thin, get stronger at each focusing coil, and take a
  crystal's colour, width and flames from that crystal on.
- **Beams shut off from the source**, and end last where they meet, instead of pulling back.
- **Beams hit mirrors.** They run onto the mirror's face and off it, instead of bending in front of it.

## 3.46.0

- **Planets changed by other mods are left alone.** If a planet or moon is missing, or another mod (such as RSS) has given it another size,
  name or surface, it can't be destroyed and its fragments aren't loaded. A warning at the main menu says which and why, once; FFW's
  toolbar window always has it. Outer Planets Mod and Parallax are fine.
  - A save where such a planet was destroyed loads with it whole, and keeps the destruction for when it can be there again.
- **Planets can't be destroyed at all** with Principia (it would stop the game), Luna Multiplayer (the other players' planets would still be
  there) or without Harmony. Nor can Kerbin, if another mod has moved the KSC.
- **Saves load without FFW.** Craft at a planet's fragments are saved in an orbit that's good without the mod too, with where they really are
  beside it. Before, removing FFW, or loading fewer planets, could leave a save with such craft that KSP couldn't load.
- **Errors are contained.** A planet that fails to break is put back whole; an error while saving keeps what was last saved; anything that
  goes on failing every frame is switched off until the next scene, and doesn't hold up other mods.

## 3.45.0

- **Far fewer, far shorter messages** in flight and in the firing console: "Tributaries not aligned", "Dish over limit: max 80%",
  "Raise power to 65%". Gone altogether: a planet breaking apart, blasts going off, beams firing and combining, parts
  shattering, things having cooled down.
- **No impact frames on explosions that don't destroy a planet** (a blast on the ground, an accumulator, unaligned beams meeting).
  The main beam firing still has them.
- **Fixed: beams lagged behind the ship** when it was moved some other way than by flying (VesselMover) or was moving fast. Every
  point of a beam is now drawn from the part it's at, as that is in each frame; so are the sphere and the main beam.
- **Fixed: beams went a little past beam reflectors.** They stop at the mirror's face and turn there.
- **Fixed: a stretch of beam stayed behind** where a craft had blown up while its beams were on.

## 3.44.1

- **Fixed: clouds still cast shadows on the ground inside a hole in the air** (EVE's volumetric clouds). Small holes lose only the
  shadows in them; round a big one all cloud shadows fade out until it closes.

## 3.44.0

- **Outer Planets Mod's planets and moons can be destroyed too**, if you have it installed.
  - Sarnus, Urlum and Neidon go the way Jool does (without the Kraken), their gas blown off in their own colours: pale gold, cyan and
    blue-violet. Each leaves its core in a nebula. Sarnus's and Urlum's rings go with the gas.
  - Slate and Wal break into three pieces; Plock, Karen, Hale, Ovok, Tekto, Polta, Priax, Tal, Thatmo and Nissee into two.
  - Eeloo already could be destroyed: moved round Sarnus, its pieces stay round Sarnus.
- Fixed: with more than one gas giant destroyed, putting one back would have shown the others again too.
- Shaders changed: the shader bundle has to be built again. KSP makes 26 more spare bodies as it starts if OPM is installed.

## 3.43.0

- **Reset one planet at a time.** FFW's toolbar window lists every destroyed or cratered planet and moon, each with a Reset button.
  Craters are filled in at once. A destroyed one is put back whole, without its craters, by loading the scene again: craft landed
  on the KSC's piece stay there, those at its pieces are put in orbit round it. The game as it was is kept as the
  save "FFW before reset".
- **Fixed: up close, a blast's mark for seeing from afar hung in the air** as a burning pattern in the sky. It fades out as the real
  terrain takes over. Lava is no longer drawn over the KSC's own ground either.
- **The hole a blast makes in the air** (when the planet survives) is a third as wide, and works from any side: the ground
  clears just as much as the sky over it, from inside the hole you still see the air all round it, and it closes by drawing in and
  hazing over instead of fading out as a disc.
- **Planets' pieces: old sea beds are dark grey**, not blue.
- **Planets' pieces are sharper from further off**: outcrops, boulders, small old craters and cracked plates, so it no longer goes
  smooth beyond the closest ground.
- Shaders changed: the shader bundle has to be built again.

## 3.42.0

- **Blasts that don't destroy a planet leave real craters.** The terrain itself is dug out: a bowl, a raised rim, and burnt ground
  breaking up into rays, with molten rock in the middle that cools over about an hour. You can fly into them and land in them.
  They're permanent (kept in the save; reverting or loading an earlier save takes them away), and so is the mark seen from orbit.
  The ground stays level under the KSC and other bases, only scorched. At sea the sea floor is dug and the water stays clean.
  The game stops for a moment as the terrain is made again, just after the flash.
- **Fixed: a bomb that destroys the planet also set off the smaller blast**, with its impact frames, damage and lag. Now it's one or
  the other. Craft in the middle of it (up to 2.5 km) burn up at once.
- **Kerbin's fragment: no more green grass round the KSC's buildings** or other mods' bases there: it's the same ground as the
  rest, with ash on the tarmac.
- **The ground of planets' pieces is sharper close up**: stones, cracked earth, pebbles and dust, down to a few centimetres.
- **Broken rock lies on all the pieces, and burnt trees on Kerbin's**: standing in patches of dead forest, or fallen, with embers in
  them for a while. These use the models of your own Parallax Continued install; without it the rocks are plainer and
  there are no trees. They're only to look at: craft go through them.
- Shaders changed: the shader bundle has to be built again.

## 3.41.0

- **Focusing coils: x3 with one**, x3.5 with two, x3.93 with three, x4.29 with four; still no more after four. The green
  crystal's limit is 345,000 to match.
- **A power modulator's own menu now has the last word.** Its slider and the firing console's fader were one setting, so the
  fader wrote over the slider (at 100% it took the limit off). Now the fader only turns the power down from the slider's limit, and
  moving the slider puts the fader back to 100%.
- **Cracked crystals wander between x10 and x20** (was x14).
- **The sphere where burning tributaries meet is bigger and brighter**, on standby too, and their flames are slimmer on the way
  and draw in as they reach it, so it covers where they meet.
- **Fixed: a warning about no alignment lens for accumulators with nothing in them yet.** They warn only if what they hold went in
  unaligned; a generator filling one with an unaligned beam says so itself.
- No shader changed.

## 3.40.0

- **Focusing coils: the first now multiplies the power x4** (was x1.5), then x4.5 with two, x4.93 with three and x5.29 with four.
  **Any more than four add nothing** (they went on adding, to x3.27 with seven).
- **The green Amplification Crystal's limit is 425,000 power** (was 250,000), so four coils don't overload it.
- With more power, the same ship draws more charge, makes more heat and needs more flux dampening: the firing console's warnings
  say what's short. The red crystal (600,000) is overloaded by four coils without a power modulator.
- No shader changed.

## 3.39.0

- **The cracked and red crystals' flames stay inside the rings.** In the ship, the beam and its flames now fit the rings' opening,
  round bends too. Out of the ship it widens to its full size over the first 15 m.
- **Capacitor banks charge at up to 500 Beam Charge a second** (was 20), from 50,000 EC/s, or whatever the ship can give. They
  leave 10 seconds' worth of ElectricCharge for containing accumulators.
- **With the Infinite Electricity cheat on, firing doesn't drain capacitor banks.** (An empty one still has to charge first.)
- No shader changed.

## 3.38.0

- **The firing console is far less cluttered with accumulators on the ship: one switch turns them all on or off.** The list of
  them, and their own beam columns, are gone. Beside the beams' switches is one column with what they hold together, their total
  output, how long they last and the charge it takes. Those that are empty or have no output set stay off.
- Each accumulator's output is set in its own menu (right-click it).
- The same warning for several accumulators is given once.
- No shader changed.

## 3.37.2

- **A destroyed planet's or moon's orbit line is gone from the map for good.** KSP turned it on again each time the map was opened.
- **Its pieces' orbit lines and icons are the same colour as its own were**, Kerbin's pieces' too.
- No shader changed.

## 3.37.1

- **Fixed: a ship put in orbit round the Mun was round Kerbin a few seconds later.** Making the Mun's pieces as KSP started took the
  Mun itself off KSP's list of Kerbin's moons, so nothing could stay in its gravity.
- No shader changed.

## 3.37.0

- **Every stock planet and moon now breaks into pieces.** Small ones (Moho, Eeloo, Dres, the Mun, Minmus, Ike, Gilly, Bop, Pol)
  into two, with 50% and 30% of its mass; medium ones (Duna, Laythe, Vall, Tylo) into three, with 40%, 20% and 10%; Eve into four,
  with 30%, 20%, 20% and 15%. Kerbin and Jool break as before.
- **They're real bodies**, called Mun-01, Mun-02 and so on, to orbit and land on, each with its own gravity. A planet's go round
  the Sun; **a moon's stay round its planet**: they burst out fast, then slow to a drift on separate orbits.
- **Each keeps its planet's look, burnt:** its colours, dark areas and landmarks (taken from the planet itself, texture mods
  included), craters and big molten cracks; broken sides in its own rock, with ice in Minmus's, Vall's and Eeloo's layers.
- The surface splits open along the pieces' edges just before, and the strike's glow (or a bomb's crater) carries on on them.
- Craft on a planet or moon that breaks are destroyed with it (Kerbin's KSC is still the exception). Its debris is no hotter than
  Kerbin's now, so its pieces can be flown to.
- The setting is now called *Planets and moons break into pieces*. Turned off, only the KSC's piece of Kerbin is left of anything.
- ChunkTerrain and PlanetStrike shaders changed: rebuild the shader bundle.

## 3.36.0

- **Bombs: a beam accumulator can destroy a planet.** If one goes off within 1 km of a body's ground (or under 10 km on Jool)
  holding enough to keep up, for 5 seconds, a beam that could destroy it, the planet goes. Kerbin takes about 10 million power x
  seconds, Jool about 785 million. The firing console says when an accumulator holds enough for the body it's at. An easy way to
  set one off: a beam reflector square in front of its output.
- **It looks different from the beam.** On rock: a blinding flash, a front of fire racing over the ground, and a huge glowing
  crater, with no big cracks; the crater stays on the pieces. On Jool: a flash, and a great mass of its air thrown out into
  space, with no hole bored in it; then it heats up, swells and bursts as before.
- New shader (GasPlume), PlanetStrike and GasStrike changed: rebuild the shader bundle.

## 3.35.0

New Starkiller parts:

- **Blue, Red and Cracked Amplification Crystals.** Blue: x2, up to 2 million power, 5000 HP, a clean beam with no colour
  fringes. Red: x6, up to 600,000, 1000 HP, a wider, more violent beam. Cracked: x10 to x14, never still, up to 1 million,
  500 HP, a burning orange beam that shakes the view hard, and it explodes when it breaks.
- **TB-B Beam Accumulator.** Stores a beam as power x seconds, without limit, and gives it back as a beam of up to 50 million
  power. The firing console lists each one, with what it holds, its output and a button. Containing it takes electric charge;
  if that runs out, or it's destroyed, it explodes with everything it holds.
- **TB-L Beam Reflector.** A real mirror that turns a beam at any angle. Over 500,000 power it needs cooling through its thermal
  port; over 10 million it's destroyed. Square on, the beam goes back and destroys what it came from.
- **TB-D5 Heavy Gravitational Flux Dampener.** Handles 5 million power.
- **TB-PY Power Conduit Merger and TB-HY Thermal Conduit Merger.** Two conduits into one.

Changed:

- **Guide coils can't turn a beam of 5 million power or more.** It goes straight on.
- Flux dampening goes by the beams' power against what each dampener handles.
- The power modulator's limit goes up to 2 million.
- New shader (BeamFire): rebuild the shader bundle.

## 3.34.0

- **A low choir hums, very quietly, from Jool's burst until the Kraken goes.** It fills the gaps between the Kraken's calls and
  sinks almost to nothing under its calls, its roar and its jump.
- **The jump's chime now comes exactly as the Kraken disappears.** Its going sets the chime off, so they can't come apart, and the
  chime is clearer.
- The wind-up before it is longer (3.8 s, was 2.6): it starts a little before the Kraken gathers itself and lasts until it's gone.

## 3.33.0

- **The Kraken has a voice.** Between Jool's burst and its second roar it calls three times, long and low like a whale, and
  each stroke it swims is a quiet rush of deep water, louder when it's close to you. (Made from public-domain and CC0
  recordings: see Licences/Kraken-Voice-Sounds.txt.)
- **The Kraken is there from the start.** It no longer fades in after Jool bursts: the flash hides it, and it's already there,
  lit, as the flash clears.
- **Jool's burst starts at the size of the swollen Jool.** The flash fills the whole planet as it was, and the gas bursts out
  from there; it used to start from a smaller ball in the middle.
- Changed shaders: rebuild the shader bundle.

## 3.32.0

- **Fixed: a ship put in orbit round Kerbin-02, Kerbin-03 or Kerbin's fragment with KSP's Set Orbit cheat crashed at once** if the
  piece was still flying out (the first 5 minutes). KSP allows no orbit beyond a body's reach, and the pieces had almost none
  then, so the ship was put in the middle of it. The orbit asked for is kept now, and the ship goes along with the piece.
- **Fixed: the main beam no longer jitters as the camera moves or zooms.** It's shaped just before each camera draws, not before
  the camera has moved.
- **Fixed: the beam thins away evenly as it shuts off,** its far end too.

The Kraken:
- It circles the core about twice, not three times, before it roars and leaves.
- It jumps about half as far from Jool: about 37,000 km from the core, so it's easier to see.
- A hard shake as it jumps, twice as strong as when it passes close, with a tremble building up to it.
- Jool's gas turns green sooner: about four fifths of it is green by the time the Kraken leaves.
- Changed shaders: rebuild the shader bundle.

## 3.31.0

The Kraken leaves (its second half):
- After about three loops round the core it spreads its arms wide and roars again, deeper than before, glowing brighter, then
  swims off straight away from Kerbol with ever stronger strokes.
- About a minute after the burst it jumps, in under 3 seconds: it folds up and lights up, space bends round it with its colours
  drawn apart, it stretches, and it's gone with a green flash. A ripple runs out through everything behind it. The view shakes if
  you're near. It has its own sound.
- **Its trail:** green threads twisting round one another, and sparks, in one straight line out past the edge of the system. It
  fades over ten minutes of game time, and shows from anywhere, and on the map. It's still there if you save and load.
- New shaders: rebuild the shader bundle.

## 3.30.0

Jool and the Kraken, after their first test:
- Jool's nebula looks as it did in 3.27 again: its colours, and its gas all the way in to the core.
- **The start of Jool's burst no longer whites out the screen.** Far fewer rays, thinner, shorter and much fainter, and gone in
  about two minutes; a fainter ring, flash and fireball. Other planets' explosions are unchanged.
- The Kraken starts curled up closer to the core, with no part of it beyond where the edge of Jool's air was, until its first stroke.
- Being near the Kraken is much stronger: it reaches 6,000 km instead of 2,100, pushes up to three times as hard, and turns the
  ship slowly too. The log says how near it came.
- The red glow round its eyes is less than half as strong, and its eyes are a little dimmer.

Struck rocky planets:
- The burn spreading over the ground is dark charcoal again, a little brighter than the sky behind it, without the brown
  cross-hatching.

Also:
- Fixed: an error in the log the first time tributary beams met.
- Changed shaders: rebuild the shader bundle.

## 3.29.0

The Kraken in Jool (its first half: it doesn't leave yet):
- As the gas thins, a dark shape and two red eyes show beside the core. It lights up, opens out, and swims off round the core in
  wide, weaving loops, about three in 40 seconds. It's 6,000 km long: clear green flesh full of glowing threads, a beating heart,
  eight arms, two long clubbed tentacles and 64 trailing tendrils.
- It swims in bursts, like an octopus: its arms spread, snap shut and drive it on, and everything trails after it.
- It swims in the nebula, not over it: gas in front of it veils it. It shows on the map too.
- Its eyes follow your ship. Within about 2,000 km of it, your ship is shaken and pushed. It doesn't break anything.
- For now it goes on circling for a Kerbin day. Its second roar, its jump out of the system and its trail are still to come.
- New shaders: rebuild the shader bundle.

## 3.28.0

Jool, after its first test:
- The hole's edge blends into the clouds round it: they run round it with it, streaked and glowing like its wall, and go over
  its edge in rags.
- Fixed: faint wedges round the lightning.
- Fixed: the glow round Jool's Core ended in a sharp line from a low orbit.
- The core has far more detail from low orbit: rubble, cracks and rafts of crust, lit by the Sun and by the lava.
- The burst is mostly green, with a white flash of under a second instead of a long white and yellow fireball. Its first gas is
  thrown out faster, and it's clear round the core within about 3 seconds.
- Changed shaders: rebuild the shader bundle.

## 3.27.1

Less stutter after a planet's destroyed:
- Volumetric Explosion FX and VFX Reconfigured (before 1.3.7) search the whole scene for clouds every 5 seconds. That was
  switched off at Kerbin's fragment only, but the ship goes round the Sun once Kerbin breaks, so it carried on. It's now off
  at any body that can't have clouds, and after Jool's destruction too.
- The asteroids are made when you open the map (or in the tracking station or space centre), all at once: a short pause there
  instead of about five seconds of stutter during the explosion. They only ever showed on the map.
- For three minutes after a planet breaks, the log gets a line every 30 seconds saying how long frames took and which were
  stutters.

## 3.27.0

**Jool** gets a destruction of its own:
- The beam bores a deep funnel with glowing walls into its clouds, with lightning round the edge. Shockwaves run out through
  the bands, bending and tearing them, and the bands light up orange from beneath. No cracks and no ash. It works on whatever
  draws the clouds (EVE's volumetric or flat ones, Scatterer, KSP).
- Two seconds in, a loud roar from inside, and the view shakes.
- It swells and blazes for two seconds, then bursts into green and orange streamers and rings of gas. No rock and no asteroids.
- What's left: **Jool's Core**, small, dense and molten, with a gravity of its own that you can orbit (600 km in radius, 5% of
  Jool's mass, 4 g), in a green nebula that lasts a Kerbin year. Its moons go into orbit round the Sun.
- A save where Jool was already destroyed gets the core too, on Jool's orbit.
- New shaders: rebuild the shader bundle.

## 3.26.1

- Fixed: black blots, the shape of the clouds, on a planet whose air the beam had pushed away. They were the shadows of EVE's
  clouds, left behind without the clouds over them. The shadows now fade out in the first second of the strike, all over the
  planet, and come back as the hole closes if the planet survives.

## 3.26.0

- The hole in a planet's air has a slight white edge again, on the sunlit side only, and spreads more slowly (about a third
  slower at first).
- **A struck planet no longer looks unlit.** Its ground is brighter in sunlight once the air over it is gone, and the scorched
  crust is sunlit grey ash and rock instead of black. The night side stays dark.
- The gaps between Kerbin's pieces glow: their light spreads over the ground on both sides, and dies away on the pieces.
- **The explosion's flash now comes a frame before the planet is taken away.** The game stops for about a quarter of a second
  while Kerbin breaks, and the full gaps stayed on the screen for that long. Now the flash does. It shows properly on the map too.
- Fixed: seen from space, the hole on the planet's far side could clear the clouds on the near side.
- Changed shaders: rebuild the shader bundle.

## 3.25.0

- **The hole in a doomed planet's air now spreads over the whole planet** until there's no air left, before it explodes. The
  air and clouds are then switched off for good. Gone: the glowing shell of air thrown off by the explosion, and the white
  and glowing edge round the hole.
- **The hole now goes through EVE's volumetric clouds** seen from space. They're drawn later than the rest of the planet, over
  the old hole.
- Fixed: a frame as Kerbin exploded with a piece missing, black gaps and the air still there. Another mod letting go of
  Kerbin put its old mesh back on the KSC's piece, and FFW then hid the piece. Its own mesh is now put back before every
  frame is drawn, on all three pieces, and nothing is hidden.
- The light in the gaps carries on between the pieces as they part, then sinks and dims.
- Kerbin's gaps fill with light in 0.3 seconds (was 2), and it explodes as soon as they're full.
- The explosion has a white flash and a screen shake, weaker further off.
- The glow and scorching on the pieces take a minute to fade (was 15 seconds).
- The pieces' hot broken sides show their rock, instead of flat yellow.
- New and changed shaders: rebuild the shader bundle.

## 3.24.0

- **Kerbin's explosion now carries on from the moment before it.**
  - In the last 2 seconds, Kerbin splits along the real edges of its three pieces, with white light in the gaps.
  - The pieces keep the glowing cracks and scorched ground they had, in the same places. They cool to grey over 15
    seconds as their craters and own cracks show through. Their broken sides start glowing hot and cool with them.
  - The atmosphere is blown off as a glowing shell that swells and fades over 5 seconds. The hole the beam made in it is
    still there. Other planets with air lose theirs the same way.
  - The glow round the explosion starts at Kerbin's size and grows from there, instead of being bigger at once.
  - The pieces take 3 seconds to get up to full speed. The rocks round them come out from behind them.
- **A much shorter freeze as Kerbin breaks:** the pieces' maps, meshes and rocks are made while the beam is still on it, and
  terrain nobody is near enough to see is made later.
- Impact frames for the beam hitting a body it can't destroy only show within 100 km of where it hit.
- Impact frames: far fewer, smaller spikes round the ball of light, where the beam fires and where it hits.
- New and changed shaders: rebuild the shader bundle.

## 3.23.1

- Fixed: the Island Airfield's marker (and other lost launch sites') stayed on the map after Kerbin broke, floating in
  space. The airfield itself was already gone.
- Fixed: for a frame as a planet exploded, the glowing cracks were still drawn over the pieces, and Kerbin's old smooth
  ball showed with the fragment's look on it.
- The hole in the air: the white, heaped-up air round it stays a narrow, faint band, instead of growing with the hole.
- The message as Kerbin breaks says "Kerbin", not "Kerbin-01".
- Changed shader: rebuild the shader bundle.

## 3.23.0

- **Fixed: when Kerbin broke, the solar system swung round, leaving your ship on the wrong side of it.** Two of Kerbin's
  pieces are hidden bodies copied from the Mun. As they came out, KSP turned everything round the ship with them.
- **Fixed: the pieces weren't placed evenly round the explosion** (the same fault). They now fly off a third of the way
  round from each other, all at the same speed, then slow and drift out.
- **The explosion spreads at a realistic speed:** debris flies straight out and never slows, at about 9 times the body's
  escape speed (31 km/s for Kerbin). It used to leap out at hundreds of km/s, then stop.
- Pieces are now called Kerbin-01, Kerbin-02 and Kerbin-03 (they were Kerbinx01...). Saves and kept maps carry over.
- The big cracks spreading from the beam have no dark edges any more: the web of small cracks shows behind them.
- The hole the beam pushes in the air grows 3 times as wide, from almost nothing, slowing as it grows.
- Fixed: new pieces could catch craft and asteroids from far off for a moment, and the Mun's gravity reached over
  everything round the explosion. Loose bodies' gravity no longer overlaps.
- Fixed: errors from Kopernicus's scatters on the two new pieces.

## 3.22.0

- **Kerbin breaks into 3 pieces.** Besides the KSC's (now called Kerbinx01 on the map), there are Kerbinx02 with 40% of
  Kerbin's mass and Kerbinx03 with 20%. They're real bodies with their own ground, gravity and orbits: you can land on them.
  - KSP can't make new planets while it's running, so they're made as it loads and kept hidden until Kerbin breaks.
- **The pieces fly off at once.** There was a pause of a second or more before the fragment left.
- **New: a toolbar button for FFW's settings:**
  - *Kerbin breaks into 3 pieces*. Off: only the KSC's piece is left, and the other two aren't loaded the next time KSP starts.
  - *Spawn asteroids*: class I asteroids round a destroyed body, more for a bigger one (7 for the Mun, 15 for Kerbin, at
    most 50).
  - The least and most beam power it takes to destroy a planet, and how fast it grows with the planet's mass.
- The pieces' old sea beds are a little darker and bluer than the land, so Kerbin's coasts can be made out.
- Fixed: a small memory leak every frame while Kerbin's fragment was in view.
- Deploying no longer deletes the mod's settings and the maps it keeps (`PluginData`).
- Changed shader: rebuild the shader bundle.

## 3.21.0

- Fixed: with Scatterer, the cracks and magma spreading over a planet (and blasts and scorch marks) only showed where the
  beam had pushed the air aside. They show through the air now, all over the planet.
- The ring of heaped-up air round the beam is much fainter.
- **Kerbin's fragment, its centre:** gravity, orbits and its spin are about the middle of the fragment, about 230 km under
  the KSC, instead of Kerbin's old centre. The ground and the KSC stay where they were.
  - Same mass (a tenth of Kerbin's), but the KSC is nearer the centre, so the pull there is 0.7 g.
  - Its corners stand up to about 190 km above the KSC's level: orbit higher than that.
- **Kerbin's fragment, its look:**
  - The thin cracks are gone. The big ones join up in a network, with a few more in the open ground, and their edges
    are sharp at any distance.
  - New broken sides: split rock in flat faces, with layers and fine detail, and a molten core between darker plates.
- **Less stutter near the fragment:**
  - None of Kerbin's own terrain code runs on it any more: its ground is a map, made the first time a superlaser ship is
    flown, and kept.
  - Volumetric Explosion FX and VFX Reconfigured no longer search the whole scene for clouds every 5 s there.
  - Firefly no longer tries to start its effects every frame there.
- The warning about a glow with no state to follow is logged once, not once per part.
- Changed shader: rebuild the shader bundle.
- Saves where Kerbin was already broken by an older version: craft standing away from the KSC's middle may be out of place.

## 3.20.0

- **Planet strikes:**
  - The big cracks spread evenly all round. Each keeps to its own bearing; before, they could wander together.
  - They're shorter, and spread with the glow instead of racing ahead of it.
  - The cracks, glow and darkness are drawn under the atmosphere and clouds, and are sharper (worked out per pixel).
- **New effect: the beam pushes the air aside.** On a planet with an atmosphere it opens a hole in the haze and clouds,
  with the air heaped up in a ring round it, hot at its edge. It spreads while the beam's on, then closes. It works with
  KSP's own atmosphere, Scatterer's and EVE's.
- **Blasts that don't destroy the planet:**
  - The explosion and scorch marks are under the atmosphere too.
  - The explosion has more and finer debris and a finer shock ring, and shows both from orbit.
  - The scorch mark follows the ground and has more detail: a glassy pit, rays of thrown-out rock, molten cracks that
    cool over about an hour.
- **Impact frames scale with power.** At a million or more they're as before. Below that there's less shake, fewer
  inverted frames, and some of the scene's own colours in the black and white frames. The flash and colour fringes are
  weaker too.
- **Kerbin's fragment, its ground:**
  - Smoother: Kerbin's own ground without the added waves.
  - Craters like the Mun's, up to about 65 km across, and jagged, forking cracks.
  - Its look comes from one detailed map at every distance, so near, far and map views match.
- **Kerbin's fragment, its launch:** it leaves at 30 km/s, then slows from 100 s to 300 s after, ending on the orbit a
  3 km/s kick gives.
  - Craft within 600 km of the ground go with it. Craft further out stay behind.
- **Less stutter near the fragment:** its ground takes far less work to make, only the part in view is drawn, the check
  for other mods is far lighter, and thousands of needless log lines are gone.
- Fixed: breaking Kerbin switched off the aurorae on other planets too (Realistic Volumetric Aurorae).
- Three new shaders, and a new version of the fragment's: rebuild the shader bundle.

## 3.19.0

- **New part: the TB-C Superlaser Firing Computer**, a small radial console that opens the firing console, dish or not.
- **The firing console warns you** of anything that would go wrong:
  - no dish, or a dish over its power limit;
  - no Resonance Alignment Lens (the beams would explode);
  - too few flux dampeners;
  - a shaft without enough containment coils;
  - too much power for a beam's crystal;
  - no focusing coil, guide coil, capacitor bank or conduit.
  - For too much power, it gives the safe fader setting.
- **The console's "i" button:** pick a planet or moon to see the power it takes to destroy it against what your ship has.
- **Planet strikes:**
  - The cracks and glow are drawn on top of the terrain. They were at sea level, so on the Mun they showed only in
    craters.
  - 10 s from impact to explosion (was 5).
  - The explosion should no longer jitter on the map as you turn the view: it's placed just before each camera draws.
- **Unaligned and surface blasts:**
  - The damage waits until the impact frames are over, so its lag doesn't spoil them.
  - The fireball's sphere and cloud are gone. An expanding glow that slowly fades takes their place.
- **Kerbin's fragment:**
  - The blast flings it out at 3 km/s. The debris cloud stays on the old orbit.
  - Its outline and edges are jagged and crumbling, and its tip is broken off.
  - Its inner end glows like a molten core, fading outwards.
  - Loose rocks lie round it (they're part of the fragment for now).
  - Fixed: Scatterer's sky and EVE's clouds stayed on with their volumetric versions (Scatterer 0.9, EVE 3). Scatterer
    could also put Kerbin's own shape back, and left its own layer over the fragment.
  - Realistic Volumetric Aurorae's Kerbin aurora is switched off too, and so is anything else drawn on Kerbin by other
    mods (named in the log).

## 3.18.0

- **Kerbin can be broken.** With the power (about 1.96 million), the superlaser breaks Kerbin like any other planet,
  but leaves a fragment, about a tenth of it, round the KSC.
  - Its KSC face: Kerbin's own ground, dry, grey and black, small craters, long jagged cracks glowing for ever. Nothing
    within about 20 km of the KSC changes.
  - Its other sides: fracture faces tapering in to where the core was. The same shape from far off and on the map.
  - No water, no air. Scatterer, EVE, Parallax and Kerbal Konstructs are switched off on it.
  - Every site but the KSC is gone (stock, Making History's and Kerbal Konstructs').
  - Its pull drops to a tenth; the Mun and Minmus are flung round the Sun.
  - Craft on it or flying low die unless they're over the fragment's KSC face; craft in orbit stay round it.
  - Its debris cloud is far cooler than other planets' (25 kW/m²).
  - Kept in the save; reverting to before brings Kerbin back.
- A new shader in the bundle: the fragment's terrain.
- Fixed: a destroyed body's explosion time was always "now" instead of when it was due.

## 3.17.0

- **Small and large focusing dishes.**
  - The TB-K1 Small Focusing Dish (12 m, 30 t) and the TB-K3 Large Focusing Dish (48 m, 480 t) are the TB-K at half and
    double size, using its model.
  - The TB-K is unchanged, so ships with it still work.
- **Dish power limits:** TB-K1 5 million, TB-K 50 million, TB-K3 500 million.
  - Over the limit the dish heats up while the main beam fires, faster the further over: at twice the limit it melts
    within one shot.
  - It breaks at its maximum temperature.
- **Unaligned blasts scale with power:** 10 t of TNT per unit of the beams' power together. It used to be capped at
  50 t.
  - It has its own nuke-scale effect at the full yield: a flash, a fireball sized like a nuclear one, debris streaks, a
    shock ring, a glowing cloud, a light and a deep boom.
  - The impact frames play as an ink burst.
  - BDArmory's damage is capped at a 10 km radius.
- **Hits on bodies it can't destroy.** The main beam now reaches a planet or moon it lacks the power to destroy (or
  Kerbin, or the Sun) and blasts its surface 0.8 s after striking it: 100 t of TNT per unit of power.
  - **Damage:** loaded craft within 10 km of the impact are damaged.
  - **From afar:** the blast glows from orbit and on the map.
  - **The scar:** a dark scar is left on the surface. It fades over 3 days and is kept in the save.
  - **Close by:** within 300 km you see the full blast. Further away, if it's on screen, the impact frames burst there.
- The README's superlaser parts table had a line break inside the dish's row (since 3.15.1). Fixed.

## 3.16.0

- **Planet strikes look like a planet cracking open.** For 5 s (was 4):
  - darkness sweeps over the whole surface from the strike;
  - then an orange glow spreads after it: a mesh of many fine, jagged molten cracks, hottest round the strike, until
    the whole body glows;
  - ahead of the glow, about a dozen big trenches split outwards and fork. They're jagged (straight runs with sharp
    turns), wide, dark at their edges and molten orange in their depths. They replace the old thin cracks, which
    looked like dotted lines.
  - The glare at the strike is a smaller yellow-orange, not a big white blot.
- **Destroying a body takes at least 500,000 power.** The Mun, Minmus, Duna and the smaller bodies now take 500,000.
  (The 3.15.0 docs said Duna took 1.7 million. It took about 167,000.)
- **Less lag from superlaser parts.** Measured on a 478-part test ship with 4 generators, 241 glowing parts, not firing.
  - **Beam generators** used about 0.58 ms each, every physics step. They were tracing their beam through the whole
    ship and searching every part for capacitors, dampeners and arrays. Now:
    - a ship's superlaser parts are found once and kept until the ship changes;
    - an idle generator traces its beam four times a second;
    - its part-window lines update every 2 s unless the window is open or it's firing;
    - it doesn't call SystemHeat every step while idle.
  - **Tributary heads** work out where to aim five times a second (they still turn smoothly every frame) and find
    the dish without searching the ship.
  - **Glowing strips** only set their colour when it changes, and the ship's crystal colour is kept for a second
    instead of searched for several times a frame.
  - **Crystals** no longer make new copies of their materials every frame.
  - **The firing console** no longer searches the ship on every redraw.
- **Fixes, superlaser:**
  - A generator torn apart by its own flux (no fuelled dampeners) fired again on the next physics step, tearing the
    ship apart again every step (a new glitch each time) until the charge ran out. It now stays off.
  - The planet-destruction boom was silent after the first scene change.
  - The beams' space bending and colour fringes aren't drawn over map view or IVA (they were placed from the outside
    view).
  - The scorch marks no longer add a scene-change handler each flight.
- **Fixes, other weapons:**
  - **Force field:** a force field on a part that separated from the craft (undocked, decoupled, shot off) kept
    protecting the craft it left, paid for by the new one.
  - **Cloak:** the craft a cloak left stayed counted as cloaked, and dropped stages and shot-off parts stayed
    invisible.
  - **Cloak:** an idle cloak (switched off) does nothing each frame. It used to measure every part every frame.
  - **Tachyon weapons:** the bullet patches are put in at game start, not at the first tachyon hit (a hitch
    mid-battle).
  - **Time stop:** catching a big ship no longer freezes the game. It used to gather sounds, animations and particles
    from every part's whole subtree of attached parts again.
  - **Living Flesh:** growths are sized and placed on their own part only. It used to count every part attached below
    it.
  - **Missile tube:** moving the size sliders in the editor no longer leaks meshes.
  - **Mirrorball:** it renders its reflections only while a mirror face is on screen within 4 km, one face every third
    frame. It used to render one face every frame from the moment it loaded, even stowed.
  - **Tracker windows:** they do nothing when none is open.
  - **BDArmory missiles:** a missile's "has it fired" is read once a frame (and kept once it has), not by every module
    on it every frame.
  - **Harmony patches:** one whose method isn't found (a changed BDArmory, say) now says so in the log instead of
    failing silently.

## 3.15.1

- **The beams bend space smoothly along their length.** The beads are gone: lenses dotted along a beam each bent the
  light round a point. Now the picture is bent round the whole beam, as round a long heavy cylinder: across a band
  either side of it, what you see is drawn from a little further out, most just outside the beam, fading smoothly to
  nothing at the band's edges and never over the beam itself. The sphere keeps its own round lens.
- **Planet strikes spread more slowly, and crack.** The glow spreads across the surface for 4 s before the body
  explodes (was 1.5 s). Glowing cracks branch out from the strike as it does, white-hot at their tips and cooling to
  orange behind, reaching about 85° round the body.
- **The debris cloud is a smooth haze.** It is nested soft layers, brighter in the middle and a little brighter on the
  Sun's side, dimming as it spreads and fading over the 10 days, with a faint scatter of specks. The large blotchy
  puffs are gone.

## 3.15.0

- **Planet destruction.** The combined superlaser beam destroys a stock planet or moon it has the power for. Kerbin
  and the Sun can't be destroyed yet; aiming at Kerbin says so.
  - **The hit:** the strike glows white-hot and spreads for 1.5 s, then the body explodes.
  - **The explosion**, all drawn in scaled space so it shows from the ship and on the map:
    - a blinding flash, which lights a nearby ship like a second sun;
    - a sphere of white-hot rock vapour and molten streaks cooling through yellow and orange to red;
    - a thin, bright ring racing out in the equatorial plane, from the body's spin;
    - a jet out of the far side;
    - a deep boom;
    - a glowing dust and gas cloud lit by the Sun. It spreads to fill the body's old sphere of influence over 10
      in-game days and fades.
  - **Heat:** inside the cloud a ship heats up, faster the nearer it is to where the body was, until it breaks.
  - **The body is gone:** its terrain, look, orbit line and map icon, and its gravity. Its sphere of influence shrinks
    to nothing, so craft round it go into orbit round its parent. Its moons are put into orbit round its parent from
    their position and velocity at the time. Craft on it, or within half a radius of its surface, are destroyed.
  - **Saved:** it stays destroyed in the save (a new PlanetKillScenario). Reverting to before the shot restores it.
- The main beam no longer stops at a destroyed body.

## 3.14.1

- **The main beam never gets too thin to see:** it is drawn at least 10 pixels wide on screen however far away it is.
  Points along it are packed closest where it passes nearest the camera, each widened as far as its distance needs.
  The faint line drawn in scaled space past the loaded scene (out to a planet) is 10 pixels wide too (was 3).

## 3.14.0

- **The beam keeps its weight after the impact frames.**
  - **Gravitational distortion:** space is a little bent round the main beam, the sphere where the tributaries meet,
    and the tributary beams. It uses VFX Reconfigured's lenses with no black core, placed along each beam near the
    camera (up to 16 along the main beam and 8 along each tributary).
  - **Chromatic aberration:** a soft band round each beam, and a disc round the sphere, where the colours are pulled
    slightly apart. It fades to nothing at the edges.
  - **Strength:** both are at half strength while the sphere waits on standby, grow as it charges, and fade as the
    main beam thins away.
  - **Close to the main beam** (within about 40 beam widths plus 150 m), the view trembles very slightly: up to 0.35°,
    stronger the closer the camera is.

## 3.13.0

- **The charge-up and the beam stay in step.** The build-up now follows its sound as it's heard, and the main beam
  fires as the sound ends. KSP's clock runs slower than real time when the frame rate drops below about 25 fps, so the
  1.05 s build-up could take twice as long as the sound did.
- **The main beam fires for 2 seconds** (was 5).
- **Firing console: a MASTER fader** beside the FIRE button. It sets every beam with power modulators at once, to the
  same share of the power it would have with nothing held back. It shows their average.
- **TB-E Thermal Vent: a new sound**, a steady roaring plasma jet with a low rumble and a faint electric hum. It used
  to play the beam's sizzle slowed down, which has a slime sound in it and sounded like bubbling.

## 3.12.2

- **TB-I Ionization Chamber:** the dark mount under the bulb is gone (its pad, pedestal, saddles, name plates and
  xenon inlets). Only the bulb, its containment coils and its two ports are left. It still surface-attaches, now by the
  undersides of its coils (the attach point is 1.26 m below its axis, was 1.8 m). Everything else is unchanged.

## 3.12.1

- **Power modulators share their heat evenly** between every ionization chamber their thermal conduits reach. Before,
  the first chamber took all the heat it could and the others only got what was left, so one chamber (and its vent)
  glowed brighter. Any share a chamber can't take (full of plasma, or at its intake limit) goes to the others.
- **Firing console:** each beam's dampener count is replaced by **Gravitational Stability**, how full the ship's flux
  dampeners are of Graviolium, as a percentage (red under 25%). It is also shown in the footer, in place of the
  Graviolium and dampener counts.

## 3.12.0

- **The superlaser's firing console.** The dish's "Fire superlaser" button and action groups are replaced by a
  **Firing console** button and action group. The console has one column per tributary beam (generators feeding the
  same merger count as one beam). Each column shows:
  - its crystals and their multipliers, its power, its charge draw, its heat and the dampeners it needs;
  - a red toggle switch;
  - a soundboard-style fader for its power. Moving the fader sets the beam's power modulators; with none, it only
    shows the power.

  Switch beams on and they meet in a small sphere on standby, drawing and heating at 20% with no dampeners needed.
  When every switched-on beam is there, the FIRE button lights. Pressing it builds the sphere up for about a second,
  then the main beam fires for 5 seconds, or until a tributary runs out of charge or overheats. Switches, fader detents
  and the button click. A tributary generator's own "Fire beam" button is hidden; it fires only from the console. A
  single tributary at a dish now fires as the main beam.
- **Shutting down in order:** the main beam thins away and the sphere shrinks first; only then do the tributaries
  pull back.
- **Fixed: a bright flash and a bang on every switch between ships while firing.** One missed report from a tributary
  (a hitch, or switching ships) restarted the meeting, so it charged up and fired again with the impact frames. A beam
  now counts for 0.25 s after its last report, and the main beam only fires from the fire button.
- **Fixed: dampeners burned Graviolium once per firing tributary**, so 8 tributaries used it 8× too fast (10 units
  lasted about 25 s instead of 200 s). Now each dampener burns 0.05/s, once. Running out of Graviolium has its own
  message ("out of Graviolium (N fitted, none fuelled)") rather than "No flux dampeners", and the too-few message says
  how many have run dry.
- **Fixed: capacitor banks recharged while a beam drew from them**, so a beam could fire for far longer than its
  charge. A bank now charges only when nothing is drawing from it.
- **The main beam's sound** is now a deep, loud, rumbling hum (a 41 Hz hum and its low harmonics, slowly beating,
  over a dark rumble) instead of the harsh roar.

## 3.11.0

- **The screen shake works.** It was drawn by turning the flight cameras' view matrices, which showed nothing in game
  (something else sets them). Now the overlay copies the finished picture and draws it again shifted, turned and a
  little enlarged, so it shakes whatever else is changing the cameras. KSP's UI stays still. This covers the impact
  frames' shake and the too-few-dampeners shake.
- **A real bang** as the main beam fires: a broadband explosive crack with a punch and a kick, clipped hard and loud, into
  a rumble. It replaces the deep thump.
- **The main beam roars** while it's on: a deep roaring rush with the beam's hum, a throb and crackling. It fades out as
  the beam collapses.
- **Superlaser volume** setting: Settings → Difficulty Options → Far Future Weaponry → Superlaser volume, 0-400%
  (default 200%). It covers the beams meeting, the bang, the roar and the impact frames' sounds. It is on top of
  Master and not under the Ship slider. Over 100%, each sound is played by up to four sources started on the same
  audio sample, so they add up. The generator's own hum and sounds, the crystal and the vent stay under Ship.

## 3.10.1

- **Stronger shake** through the impact frames: 8° (was 3°), with a jolt to about 13° for two frames at each change
  (the hit, the swap, the swap back, the flash). It eases out over the chromatic aberration.
- **Sounds in step with the picture.** The impact frames now play their own sounds on the frames they go with, so they
  line up at any frame rate:
  - the boom as the inverted frames start;
  - a sharp snap at the black-on-white frames, the swap and the swap back;
  - a deep whoomp and rushing air with the white flash.

  Without impact frames (watching another ship), the boom plays as the beam fires.
- **Remade sounds.**
  - The charge-up now builds from quiet to loud over the 1.05 s and cuts off just as the beam fires. It was compressed so
    hard it was nearly full volume from the start, and its own boom was buried.
  - The boom hits at its very first moment (a crack, then the impact and the sub-bass drop) and then decays. It was a
    flat wall of sound with its peak a fraction of a second late.

## 3.10.0

- **Impact frames, redone.** The view shakes hard (about 3°) all through. The sequence is:
  - 3 frames of the scene with its colours inverted;
  - 4 frames of the ship and beams black on white, with sharp black spikes in from the screen's edges and shards
    along the beam;
  - 2 frames the other way round, then 2 back;
  - the white flash, fading in 0.3 s;
  - a heavy chromatic aberration (the screen's red and blue pulled apart towards the edges) fading over 20 frames, with
    the shake easing out alongside it.

  The hatching and ink strokes are gone.

## 3.9.1

- **Cloud rings are 3D:** each is a lumpy torus of cloud puffs, lit from the sun's side and drawn back to front, so it
  has depth from any angle (they were flat images).
- **Impact frames, the ship:** its ink strokes now land on it. They are kept to its shape with the stencil; the depth
  test used in 3.9.0 left them off it. The ship is now mostly black: a dark wash under dense heavy strokes, with a few
  light ones picking out its shape.
- **Pen strokes:** every stroke (ship and background hatching) is now straight with a very slight even curve. It is
  thickest just after it starts and tapers to a fine point at each end, instead of the squiggly strokes before.

## 3.9.0

- **Air effects only on the combined beam.** Tributary beams leave the air and clouds alone.
- **Cloud rings** replace the travelling rings. As the combined beam fires, a few wispy rings of cloud form round it at
  points along its way through the air (about 25, 75, 225, 675 and 2025 m out). They stay where they are, slowly spread
  outwards and fade over about 7 s. They appear once per firing.
- **Impact frames** are twice as long (ten frames: four, two inverted, four) and drawn like a manga panel. The ground is
  hatched grey with focus lines in towards where the beam fires. The ship is drawn in hand-drawn ink strokes pointing
  away from the beam. The beam is white, with a glare where it leaves and dark shards streaming along its edges.
- **A white flash** follows the impact frames, fading out in 0.3 s.

## 3.8.0

- **TB-I Ionization Chamber glow** much brighter. Its plasma is drawn after the glass, at full brightness (through the
  75% glass only a quarter of it showed). With VFX Reconfigured a glowing volume of plasma fills the bulb. A little
  plasma-making now shows well.
- **Charge-up halved:** the main beam fires about 1 s (1.05 s) after the beams meet. The charge-up sound is remade to
  rise over exactly that time and end in the boom.
- **Louder boom** as the main beam fires: longer and heavier, harder compressed, and played twice over.
- **Impact frames** now have manga art: focus lines from the screen's edges in towards where the beam fires, two
  jagged shockwave rings round it (bigger each frame), and streaks along the beam. They are in the same ink as the
  ship and beams, and jitter from frame to frame.
- **In air:** rings of disturbed air are pushed out along the beam, growing and fading as they go, more of them and
  brighter in thicker air and with more power. They are held in the planet's frame. With BDNukes, the clouds part
  along the beam's path (BDNukes' own cloud clearing). BDNukes' radiation fronts don't run in air, and its radiation
  there is fallout, so the beam leaves none.
- **Beam speeds:** 25 m/s through the ship (was 10). Out of a tributary array, the beam now grows towards the meeting
  point at 60 m/s (it was there at once), and the beams meet only once they get there.
- **Shutting off:** the beams pull back into the generator the way they came (out of the arrays at 60 m/s, through
  the ship at 25 m/s). A combined beam pulls back into the meeting point, and the sphere there shrinks away.

## 3.7.0

- **Louder:** the beams-meeting sound is re-mixed much louder and carries much further. A new deep boom plays wherever the
  camera is as the main beam fires.
- **Impact frames** as the combined beam fires: for five frames the ship and beams turn black and everything else white,
  with the middle frame the other way round.
- **Screen shake** with too few flux dampeners while a beam fires: harder the more are missing (up to about 1.6°). Only the
  view moves, not the ship or the camera.
- **The combined beam reaches 500 km** (it reached 30 km). With the power to destroy the planet or moon it's aimed at, it
  reaches that body however far away it is, worked out against the bodies themselves and drawn in the planets' view too.
  It takes 1 power per 2.7 × 10¹⁶ kg: Kerbin about 1.96 million (just under 8 green crystals at their limit), the Mun
  about 36,000, Minmus about 1,000. Only the combined beam can; tributary beams can't. Destroying the body comes later.
- Guide coils: the beam leans up to **15°** (up from 5°) to go through the next coil.
- **TB-I Ionization Chamber** rebuilt again: a tall glass bulb lying on its side in containment coils, mounted radially
  by a cradle under its middle, with the thermal input on its base and the plasma output (for the vent) at its neck.
  Its glass is see-through (75% opaque, set by `glassOpacity`), and inside a spiral of plasma turns. It glows with how fast
  it's making plasma as well as how much it holds, so it no longer goes dark while the vent keeps up.

## 3.6.1

- **Fixed: KSP froze shortly after a superlaser ship loaded.** Tracing the beam, its lean towards the next guide coil
  could go on for ever when rounding left it a hair off the coil's middle (as positions in flight often do). It now
  leans towards each coil once, and a trace can't take more steps than there are parts.
- Over open air the beam needs a part every **8 m** (up from 5 m).
- **TB-I Ionization Chamber** rebuilt: a glass chamber in containment rings, its plasma glowing through the glass,
  brighter the more plasma is inside (dark when empty). One thermal port on one side for a thermal conduit and one
  plasma port on the other for the TB-E Thermal Vent, which now goes there (it vents only from a plasma port).

## 3.6.0

- **Superlaser, the meeting:**
  - Tributary arrays' heads turn to aim at the meeting point (in the editor at once, in flight at 40°/s), and back to
    rest when they can't.
  - An array whose beam to the dish's focus would cross the dish (its face, rim or back) can't aim at it. The dish's
    window counts the arrays that can aim at it, those too far off and those blocked.
  - With no dish, the tributaries meet a set distance (10-500 m, default 30; in each array's window, the same for every
    array) straight out from between the arrays, instead of where their axes cross.
  - Where they meet, the beams build up in a glowing sphere, with a new charge-up sound, for 2.1 s before the main
    beam (or the scattered beams) fires.
  - Unaligned tributaries now explode at once in one much bigger blast (10 kg TNT per 1000 power together, 200 kg to
    50 t), and every tributary shuts down.
- **Superlaser, the beam's path:**
  - The beam leans up to 5° to go through the middle of the next guide coil ahead, so a tilted coil can sit a little
    off the line.
  - Over open air the beam needs a part every 5 m: more than 5 m from one part to the next and it sprays out there in a
    wide, destructive cone, as with no focusing coil. Guide coils bridge the gaps. Each beam that sprays out has its
    own cone.
- **Superlaser, new parts:**
  - **TB-V Power Modulator:** an in-line part after the focusing coils that caps the power out of the next
    amplification crystal (set in its window), to spare the crystal. What it holds back turns to heat, 1 MW per 1000
    power, which leaves through up to 4 radial thermal ports. Full of heat (2000 MJ), the beam stops until it cools to
    half; it glows but never breaks.
  - **TB-H Thermal Conduit:** carries the modulator's heat to ionization chambers, like the power conduit (the two
    don't link to each other's parts).
  - **TB-I Ionization Chamber:** takes up to 50 MW of heat and, with xenon (2/s at full intake), makes plasma (10/s;
    Blueshift's Electro Plasma, defined by FFW when Blueshift isn't installed). Full (1000), it explodes (5 t TNT).
  - **TB-E Thermal Vent:** on top of a chamber, lets the plasma out (25/s) as a jet; it heats up while venting,
    brightest in its middle, and never breaks. Open or close it from its window or action groups.

## 3.5.1

- **Superlaser:**
  - The focusing dish is twice the size: 24 m across, its focus 16 m out.
  - Tributary arrays turn their beams up to 60° towards the meeting point (up from 45°), so arrays standing upright
    round the dish reach its focus. In the editor, an array that can't reach it shows a faint red line to where it
    should aim (and its generator's window says so).
  - The dish has a "Fire superlaser" button and action groups (toggle, start, stop) that fire every tributary at once.
  - The Starkiller parts' descriptions are plain descriptions and stats, without quotes.

## 3.5.0

- **Superlaser, the tributaries meet:**
  - Tributary targeting arrays turn their beams (up to 45°) to where the ship's tributaries meet: the focus of the new
    **TB-K Focusing Dish**, or with no dish where the arrays' axes cross.
  - New part: the **TB-R Resonance Alignment Lens**, which aligns a tributary after its crystal.
  - Where they meet: if any beam isn't aligned, they explode, every half second, scaled to their power (0.5 kg TNT
    per 1000); all aligned with no dish, they scatter into 12-20 thinner beams in random directions that burn what
    they hit out to 2 km; all aligned at a dish's focus, they combine into one beam with all their power along the
    dish's axis. A lone tributary carries on straight.
  - In the editor the tributaries' paths are drawn to the meeting point (and on along the dish's axis), and each
    generator's window says where its tributary meets and whether it is aligned.

## 3.4.0

- **Superlaser:**
  - New part: the **TB-Z Beam Merger**, a splitter turned round. Beams into its two arms leave its top as one, their
    power added and their colours blended: the halves of a split beam, or beams from two different generators.
  - Crystals wear out instead of shattering at once: 1000 HP, losing 1 HP a second for every 250 power they put out
    over their limit. They keep amplifying until they shatter at 0; the damage stays with the crystal.
  - Flux dampeners: the violet sphere is gone; while a beam fires and the gimbal spins up, a small blue black hole
    forms in its middle (with a light-bending lens with VFX Reconfigured).

## 3.3.0

- **Superlaser:**
  - New part: the **TB-Y Beam Splitter** forks the beam into two beams of half its power, 45° either side. Each
    beam goes on by itself (its own guide coils, shafts, crystal and targeting array), and a splitter on a split beam
    splits it again. In the editor every beam's path is drawn.
  - Guide coils turn the beam up to 45° (anything under 46°), up from 15°.
  - With SystemHeat, ten times the heat: 5 MW at the base 20,000 power, 50 MW at 200,000.
  - Capacitor banks hold 1000 Beam Charge, at 100 ElectricCharge each (100,000 EC full; 2000 EC/s while charging).

## 3.2.2

- **Superlaser:**
  - Shaking from too few flux dampeners no longer breaks off the weapon manager, command parts, weapons or the
    superlaser's own parts; a message says how many dampeners it has and how many it needs.
  - If the weapon manager is lost while the beam fires, the beam stops: the targeting array no longer counts
    BDArmory's leftover laser as a trigger (it kept the beam firing with no way to stop it), and that laser is put out.

## 3.2.1

- **Superlaser, from the third test:**
  - The targeting array's hollow head has rounded edges: the slot's top follows the barrel's curve and its bottom
    edges are smoothed.
  - The burn on the ground is one unbroken ribbon that follows the beam however fast it sweeps (gaps between frames
    are filled in along the ground), and about half as wide.
  - Blasts where it hits are smaller and far more rapid (every 0.15 s).
  - The shaft's heat glow no longer flickers off in patches, or shows dark seams along its edges.
  - With no dampeners, the warp stays on the ship's own beam parts (it followed the parts torn off as they flew away)
    and the shaking is faster (a new pose every 12-30 ms, moved every frame).

## 3.2.0

- **Superlaser, from the second test:**
  - **Power:** focusing coils count in an unbroken run from the generator's mouth (each within a metre of the last),
    however many there are, and each adds more than before (x1.93 with two, x3.27 with seven, at most x4.33), so
    enough of them break the crystal. (Before, only the coils within one generator length counted, and the most it
    could reach with the crystal was about 213,000, under the crystal's 250,000.)
  - A guide coil turned 15° from the beam bends it (anything under 16°).
  - Unfocused or blocked, the generator still fires with the ship's targeting array (before, only "Fire beam" fired it).
  - **Symmetry:** a conduit put on a capacitor bank's port or a generator's socket in radial symmetry goes on every
    port or socket, and a containment coil on every pad of the shaft (KSP's stack symmetry, as on a multi-coupler).
  - The ports' and sockets' nodes sit on their housing's face, so a conduit sits flush instead of on the copper collar.
  - Changing the number of ports no longer leaves node markers floating where the bank was.
  - Copying a bent conduit (alt-click) or making symmetry copies of one no longer bends its head a second time.
  - **Linked ends:** a conduit's free end sitting against another conduit's end, a port or a socket links there as if
    attached, and in flight is held there like a docked port: several conduits can run between one bank and one
    generator. Its window shows whether both ends are linked.
  - **Colour:** the parts' glowing strips are pale grey until a crystal is in an amplification chamber, then take its
    colour (green for the Amplification Crystal), and so does the beam's path drawn in the editor.
  - The targeting array's head is hollow: the beam goes up through the base, into a slot under the head, turns inside
    it and comes out of a hole in its front.
  - **Sound:** charging up, a hum while it fires, powering down, overheating, a crystal shattering, and a sizzle and
    blasts where it hits (mixed from Kenney's Sci-Fi Sounds, CC0).
  - **Impact:** blasts where the beam hits, every 0.7 s, and on the ground a burn that glows white-hot, cools through
    orange and red, and stays dark for a few minutes, leaving a trail as the beam moves; bigger with more power.
  - **Heat:** it cools in 100 s, not 300, and faster with radiators (every 500 kW of working radiators: that much
    faster again). With SystemHeat, it heats its SystemHeat loop instead (5 MW at 200,000 power, at 1000 K) and fires
    as long as the loop stays under 1300 K, again under 900 K.
  - **No dampeners:** the parts shake at most 5° and 5 cm, fast, instead of swinging about slowly, and in place of the
    red and cyan ghosts the air warps faintly round the beam's own parts (VFX Reconfigured). Too few dampeners warp it
    more faintly.
  - An uncontained beam shaft glows with heat from its bore outwards as it heats up (dull red, then orange and yellow,
    patchy, hottest along the middle), and takes 6 s to melt instead of 4.

## 3.1.0

- **Superlaser fixes and changes** (from the first test):
  - Its parts have their own section in the part list, **Starkiller** (with VAB Organizer).
  - The **Amplification Crystal** is now its own part: place it on the amplification chamber's new centre node. It
    does nothing anywhere else, and shatters (the part is destroyed) when the beam is too strong for it. (The
    Amplification Crystal resource is gone: chambers on craft built with 3.0.0 are empty.)
  - Capacitor banks have up to 8 radial ports for conduits, evenly spaced, set in the editor, each with a node. The
    generator's four power sockets have nodes too, and so do the beam shaft's four containment coil pads (with a
    matching node on the coil's base).
  - Bending a power conduit moves its top node with the bent end, and bends its symmetry counterparts too.
  - Guide coils bend the beam anywhere after its first focusing coil, before the amplification chamber too.
  - The targeting array's base has a hole for the beam, which rises through it to the head and is turned out of its
    mouth.
  - The unfocused beam is drawn as a proper cone (in the editor, a red one), not a broken flat strip.
  - The log records each superlaser part that is destroyed or breaks off, and when and why a generator fires.

## 3.0.0

- **Superlaser, first stage: a tributary beam built from parts.** Eleven new 3.75 m parts with their own models: a
  beam generator, capacitor banks, bendable power conduits, focusing coils, gravitational flux dampeners (Graviolium),
  an amplification chamber with an Amplification Crystal, guide coils that bend the beam, beam shafts with their
  containment coils, and a targeting coil array (a BDArmory turret) at the end; plus the tributary targeting array for
  the beam arrays to come. Each part matters: leave one out, or put it in the wrong place, and the beam sprays out in
  a cone, burns through the ship, melts its shaft, shatters its crystal, shakes the ship apart or blows up the
  capacitors. The editor shows the beam's path and what's wrong with it. See the README.
- New resources: Beam Charge, Amplification Crystal.

## 2.2.2

- The fallout plume raised from the ground under the Mushroom Bomb's column (through BDNukes) is dark grey-brown, not pale
  tan, matching VFX Reconfigured 1.3.4's darker ground dust.

## 2.2.1

- With VFX Reconfigured 1.3.1, the Mushroom Bomb's lingering cloud lies at the height of the weather's cloud deck, not
  high in the sky, and it rumbles with thunder.

## 2.2.0

- **Mushroom Bomb** (with VFX Reconfigured 1.3):
  - Its mushroom cloud is darker, with green fire glowing and pulsing in its stem and cap for a couple of minutes,
    and lightning flickering in it, some of it striking the ground.
  - It leaves a dark cloud high in the sky. The cloud spreads out to about 100 km over the first hour and stays for
    three game days, through time warp, scene changes and reloads. Under it, little light gets through and what does
    is green. Lightning flickers in it too.
  - Both can be switched off in VFX Reconfigured's settings.

## 2.1.2

- With BDNukes: FFW's antimatter weapons and Mushroom Bomb now clear holes in EVE's volumetric cloud decks, as BDNukes'
  own nukes do. BDNukes clears the clouds from inside its own mushroom cloud, which FFW skips in air for these weapons,
  so FFW now asks BDNukes for the hole itself, at BDNukes' own size. BDNukes' "Blasts clear EVE clouds" setting still
  applies.
- For explosions that change shape with the atmosphere (stalling at the tropopause into an anvil, a dome stretched
  upward), use VFX Reconfigured 1.2.3.

## 2.1.1

- The CommNet and Consciousness tracker windows keep their dark background. It disappeared after a scene change, when
  KSP unloads unused assets: the textures were only held by the windows' styles. The self-destruct countdown's
  backing is kept the same way.
- For the new antimatter and Mushroom Bomb explosions, use VFX Reconfigured 1.2.2. They now form a mushroom cloud,
  with a shock dome, a ground dust ring and a bright flash.

## 2.1.0

- **New ammunition.** Four new ammo stores, each with its own model:
  - **TC-12 Tachyon Stasis Cell**: 600 pulses of Tachyons, a new resource. Its field needs 1 EC/s; without power the
    tachyons leak away, and nothing explodes.
  - **GV-5 Graviolium Containment Flask**: 5 Graviolium, Blueshift's resource, shared with it, so Blueshift's tanks feed
    the beams too. FFW defines it only when Blueshift and Flying Saucers are missing.
  - **RG-90S Gauss Slug Magazine**: 40 Gauss slugs, a new resource (6 kg ferro-tungsten slugs).
  - **EX-13S Tungsten Shot Box** (Bobleft): 60 Tungsten Shot Shells.
- **Weapons fire ammunition plus less electricity:**
  - TPR-10 Tachyon Pulse Rifle: 1 Tachyon and 5 EC a pulse (was 15 EC). It holds 40 in stasis, at 0.5 EC/s.
  - RG-90 and RG-90T Gauss guns: 1 slug and 300 EC a shot (was 800 EC). The cannon holds 5 slugs, the turret 10.
  - BW-7 Repulsor Beam: 0.01 Graviolium and 125 EC a second (was 300 EC). It holds 0.5 Graviolium.
  - GT-8 Tractor Beam: 0.01 Graviolium and 80 EC a second (was 200 EC). It holds 0.5 Graviolium.
- "Gravitolium" is now spelled Graviolium, as in Blueshift: the BW-7 and GT-8 are renamed.
- **BW-1 Cloaking Device remodelled**, after BDArmory Extended's but cleaner and more modern:
  - white ribs round a graphite core with cyan light strips;
  - two counter-rotating spinners with hex pods;
  - end plates with a glowing emitter ring instead of the green circuit boards.
- **BDArmory Lite's own cloaking device is hidden** while FFW is installed. Craft that carry it still load.
- **DS-20 Deflector Shield:** as it comes up, the shimmer now spreads out from the generator itself, with a faint
  hexagonal grid behind it that stays on the hull. This needs the new shader bundle.
- **Antimatter weapons and the Mushroom Bomb have their own explosions** with VFX Reconfigured 1.2:
  - a white-hot fireball rising into a mushroom cloud, violet-white for antimatter and green for the Mushroom Bomb;
  - in space, a flash and a glowing plasma shell;
  - VEFX's recoloured blast is no longer used for them.
  
  With BDNukes, BDNukes still draws them in space.

## 2.0.0

The third design round, finished: everything since 0.34.0 in one release. The sections below list each step.

- **Bobleft Weaponry Co.**, a second maker with ten new parts, each with its own model:
  - CE-96 Shieldbreaker, EX-13 Eviscerator and the Plasma Cannon (guns);
  - MD-81 Aerial Minefield and MD-83-L Mirrorball (minefields that hover where you fire them);
  - PA-35 Stone Burner (a column of light 50 km up and down);
  - G-50 and G-60 drone swarms (seeker drones you fire like a missile pod);
  - LT-12 Adjustable Missile Tube (any BDArmory missile, sized and styled in the editor, with a cold launch);
  - PT-5 Photon Torpedo (antimatter warhead, EMP, blind zone and a lingering radiation cloud).
- **Penetration levels** for BDArmory Lite 2.5's armour levels.
- **Tracker views** for the CommNet Signal Map and the Consciousness Readout, in the weapon manager's Modules tab.
- **Works with BDArmory Continued 1.13.1** as well as BDArmory Lite, with **Volumetric Explosions** (through VFX
  Reconfigured 1.1, now an addon to it), and with **BDNukes** (optional: it draws the nukes and adds their radiation).

Changes since 1.10.1:
- G-50 and G-60 drone swarms are fixed pods now, like missile pods: no turret, so the mouse isn't turned into an
  aiming reticle; point the craft at the target and fire.
- A drone swarm launches a drone on every shot even with BDArmory's infinite-ammo cheat on.
- Requirements updated: VFX Reconfigured 1.1.0 or newer (with Volumetric Explosion FX and Volumetric Ground FX).

## 1.10.2

- G-50 and G-60 drone swarms are fixed pods now, like missile pods: no turret, so the mouse isn't turned into an
  aiming reticle; point the craft at the target and fire. (The invisible turret was only there so the AI could fire
  at any angle.)
- A drone swarm launches a drone on every shot even with BDArmory's infinite-ammo cheat on (its tubes never emptied, so
  it launched nothing); a shot with no drone to launch is logged.

## 1.10.1

- PA-35 Stone Burner with BDNukes: its fallout cloud was drawn magenta (BDNukes' materials are only set up by its
  own mushroom cloud, which the Stone Burner doesn't make); FFW now sets them up first (NukeAssets.Init).

## 1.10.0

- Works with BDNukes (CRsquared64, optional; phase 7). BDNukes draws BDArmory's nukes with its own cloud and adds
  fallout, radiation belts and fronts and alerts. FFW's coloured looks are split by where they go off: in space BDNukes
  draws them (FFW tells VFX Reconfigured to stand back); in air VFX Reconfigured draws its antimatter and mushroom looks
  and BDNukes' cloud is skipped for that one blast (its radiation belt, fronts and alerts still run). Antimatter
  leaves no fission products, so those make no fallout plume.
- PA-35 Stone Burner: counts as a 5 Mt burst for BDNukes' radiation (radiationKilotons): the alert, the radiation belt
  and fronts, and in air fallout rising from the ground under its column (BDNukes' own fallout, no mushroom cloud).
- Needs VFX Reconfigured 0.16.0 for the split (older versions draw every nuke alongside BDNukes).

## 1.9.4

- Removed: the MD-82-C Cloaker minefield (too like the MD-81). Craft saved with one will lose that part.
- MD-83-L Mirrorball: a laser stops at the first craft in its way, cut off where it strikes (with sparks), and the
  beams it would have bounced on to stay dark until it is clear again. Only what it strikes takes damage.

## 1.9.3

- PA-35 Stone Burner: the screen glare is gentler (at most about 60% as strong) and falls off quickly with distance
  (about three quarters at 2 km, under half at 5 km, an eighth at 10 km) and is gone beyond 20 km (your note: it
  turned the view almost white kilometres away).

## 1.9.2

- PA-35 Stone Burner: still broke dropped from a cargo bay once its chute slowed it (your note). Two causes, both fixed:
  1.9.1 remembered the wrong craft as its carrier (by the moment of release the bomb is its own craft), so it still
  struck the carrier; and BDArmory "detonates" an armed missile on any collision, which for the Stone Burner only
  removed the part. Set to go off at a height or on its timer, it is now unbreakable once released: no collision,
  g-force, pressure or heat breaks it, and BDArmory's contact fuse is off. (On impact mode it still goes off on impact.)

## 1.9.1

- PA-35 Stone Burner (your notes):
  - The gyroscope is tighter round the (unchanged) glowing orb, and the bay is filled with machinery: capacitor
    banks, copper coolant lines, power cabinets, junction boxes and emitter pylons round a smaller containment ring.
  - Three quarters of its old size. Once released it can't collide with the craft that dropped it (it kept striking
    the bay's walls and breaking), and it takes much harder knocks (crash tolerance 120 m/s, was 20).
  - The column starts fading 10 s sooner (holds 25 s, gone by 45 s); the flash sphere lasts just longer (gone by 48 s);
    the 3 km halo is over twice as bright and lingers to 64 s.
  - A pool of light where the column meets the ground or the sea; with VFX Reconfigured 0.15.1 the column sinks into
    the surface instead of ending in a flat edge.
  - Looking towards the blast brightens your whole view (strongest at the flash, not through terrain or the planet).

## 1.9.0

- New: **PT-5 Photon Torpedo (Optical)** (Bobleft Weaponry Co.), with its own model: a dark casing with a violet
  antimatter core showing through slots, and eight small thrusters (their jets flicker as it steers) instead of fins.
  A 5 kt antimatter warhead with a blinding flash; within 3 km a 10 s EMP (antennas, radars and control, crewed
  craft too) and a 30 s blind zone for optical tracking; a radiation cloud 1.5 km across that lingers for a minute,
  killing crews and heating parts. Penetration level 4.
- PA-35 Stone Burner (your notes):
  - The crystal is replaced by a glowing blue light inside a spinning three-ring gyroscope.
  - Its flash is now a sphere 1.5 km in radius (was 750 m) and much brighter, with a faint 3 km glow that lingers
    for about 20 s after it. The blast's damage radius is unchanged (750 m).
  - With VFX Reconfigured 0.15.0 (and its new shader bundle) the flash, the glow and the column are drawn in 3D
    (glowing volumes), instead of flat shapes turned to the camera. Older VFX Reconfigured: the flat look, resized.
- G-50/G-60 drones: their beeps are much quieter and only heard within about 50 m.

## 1.8.0

- New: **LT-12 Adjustable Missile Tube** (Bobleft Weaponry Co.). A launch tube for any BDArmory missile or torpedo,
  built in code to the size and style set in the editor: bore radius 0.1-5 m, length 0.5-30 m, round or square;
  plain, ribbed, armoured or canister body; hinged lid, sliding shutter, iris or blow-out cap. An attached missile is
  seated in the bore automatically ("Fit tube to missile" sizes the tube). Firing opens the hatch, pushes the missile
  out at an adjustable eject speed with its engine off (a cold launch), and lights it after an adjustable delay.

## 1.7.0

Two drone swarm pods from Bobleft Weaponry Co., with their own models (drones with folding rotor arms in tubes):
- **G-50 Drone Swarm (Optical)**: 25 small seeker drones, up to 150 m/s, 1.5 kg blast within 5 m of the target.
  Penetration level 3.
- **G-60 Heavy Drone Swarm (Optical)**: 10 heavy seeker drones, up to 125 m/s, 7.5 kg blast within 15 m.
  Penetration level 5.
Fired like a gun through the weapon manager (an invisible full-circle turret, so the AI fires them in any direction);
each shot launches one drone with a small flash. It unfolds its rotors, leads its target, beeps faster as it closes,
and explodes near it, on the ground, or after 5 minutes. A drone that loses its target goes for the nearest other craft
it can see (an enemy team first). Gunfire and nearby explosions destroy drones. New resources: G-50 and G-60 drones.

## 1.6.2

- PA-35 Stone Burner: its blast lasts five times as long. The flash holds 7.5 s and fades over 20 s; the column holds
  35 s and fades out by 55 s, destroying whatever enters it until then. Its core glows much brighter, and lights up
  the bay.

## 1.6.1

- MD-83-L Mirrorball: the mines are mirrors while they're still on the core too (in the editor and in flight), not
  only once thrown.

## 1.6.0

New bomb from Bobleft Weaponry Co., with its own model: the **PA-35 Stone Burner**, a 6.8 m armoured grey box.
- On release its top and bottom doors slide apart on a spinning, glowing blue crystal, and a drogue chute (switchable
  in the part's window) comes out of the tail and slows it to about 35 m/s.
- It goes off at its set height above the ground (0-20 km; 0: on impact), or 10 s after a manual Detonate, which
  works even on the carrying craft (a beeping countdown; the core spins faster at the end).
- The blast: a 750 m electric-blue flash with a shock ring, then a column of blue light 250 m in radius reaching 50 km
  up and 50 km down, tapering and fading towards both ends. Everything inside it is destroyed, buildings included;
  every Kerbal within 2 km dies. Penetration level 5 with BDArmory Lite.

## 1.5.1

Minefield changes after testing:
- The mines spread out to 100 m (was 200), evenly by distance anywhere from 20 to 100 m, so they no longer end up in
  a near-perfect sphere.
- The minefields mount by their engine nozzle; the side lug is gone. The jet lights the moment one is fired and
  pushes it off its mount, then it turns upright and climbs.
- MD-83-L Mirrorball: the mirrors work. FFW now renders the reflections itself (a cubemap from the core, seeing craft,
  the ground, the water and the other mines) with its own mirror shader, instead of relying on reflection probes,
  which didn't show. The lasers come on only once the core has completely stopped spinning.
- MD-82-C Cloaker: it now cloaks like the BW-1 Cloaking Device instead of vanishing at once. A ripple of light
  crosses the core, then sweeps out through the minefield, and each mine shimmers and fades to a faint outline as it
  passes.

## 1.5.0

Three aerial minefields from Bobleft Weaponry Co., sharing a new model: a 1.25 m, 100-faced ball whose faces are its
mines, on a small engine. Fire one like a bomb. It climbs straight up to its set hover height (100-3000 m above the
launch point), spins up and throws out 100 mines that stop 40-200 m out and hold their place. Gunfire and nearby
explosions destroy mines; if the core is destroyed, they fall. The mines hit every craft, yours included.
- **MD-81 Aerial Minefield**: a mine goes off when a craft comes within 5 m. Penetration level 4.
- **MD-82-C Cloaker**: once armed, the core and its mines turn invisible, leaving faint outlines. Penetration level 3.
- **MD-83-L Mirrorball**: mirrored mines facing the core; thin blue lasers bounce between them, doing 40 hp/s to what
  they cross. True mirrors with TexturesUnlimited installed (optional), polished steel without. Penetration level 3.

## 1.4.1

- CE-96 Shieldbreaker fires faster: 600 rounds a minute (was 400). It still overheats after about 10 s of fire.
- PLAS-45 Plasma Cannon fires faster: every 3 s (20 a minute; was 8).

## 1.4.0

Three new weapons from a new maker, **Bobleft Weaponry Co.**, with their own models:
- **CE-96 Shieldbreaker**: blue laser bolts at 400 rounds a minute that barely scratch a hull. A bolt that hits a
  craft behind a force field knocks the field out for 15 s and sets off a blast there (penetration level 4), however
  heavily the hull is armoured. Overheats after about 10 s of fire; its heat sinks glow as it heats up.
- **EX-13 Eviscerator**: a long-range magnetic shotgun: 50 tungsten pellets per shot in a tight cone, once a second,
  with sparks crackling over its coils. New ammo: Tungsten Shot Shell (40 in the gun), plus 150 EC a shot.
- **PLAS-45 Plasma Cannon**: a turret that fires slow, glowing blue/white/violet plasma balls bursting in a smokeless
  plasma blast with a shock ring.
- Penetration levels with BDArmory Lite: Shieldbreaker 3 (its blast 4), Eviscerator 4, Plasma Cannon 3.

## 1.3.2

- The CommNet Signal Map and Consciousness Readout scale with the UI scale, like the weapon manager (BDArmory's UI
  scale, which follows KSP's unless you set your own in BDArmory's settings).

## 1.3.1

- Fixed: the CommNet Signal Map's heatmap and markers and the Consciousness Readout's trace didn't show, and a Kerbal
  bailing out didn't take the consciousness lock. The views' setup failed before it made them.

## 1.3.0

- **Tracker views.** CommNet and consciousness tracking no longer use your KSP target. Instead, each sensor has its own
  view in BDArmory's weapon manager, Modules tab. In guard mode the AI still picks the target itself.
  - **CommNet Signal Map**: a signal heatmap seen from above, with your heading up. The range runs from 1 to 500 km.
    Every craft on the CommNet glows red and has a marker showing its height above or below you; click the marker to
    lock it. A lock follows its target at any distance, as before.
  - **Consciousness Readout**: one restless EEG-like trace across the sensor's 120° view, pointing straight up out of
    the jar. The trace gets much busier at the bearing of a crewed craft; click there to lock it.
- **Kerbals on EVA** read as a huge spike on the Consciousness Readout. If a Kerbal bails out of a craft that has a
  consciousness lock on it, the lock and any missiles already in flight switch to the Kerbal.
- New `FarFutureWeaponry.BDArmory.dll`: a small bridge that puts the views in the weapon manager. KSP loads it only
  when BDArmory is installed.

## 1.2.0

- **Penetration levels** for BDArmory Lite 2.5.0's armour levels. Every Far Future weapon has one (shown in its part
  info) and can't damage a part armoured above it. Level 5 (gets through everything): Tachyon Pulse Rifle, both Gauss
  guns, Repulsor Beam, High-Energy Laser, every bomb, the Seismic Charge, Pluto, K.R.A.K.E.N., both Thor rods and the
  ASAT. Level 4: Antimatter-ial Rifle, Ghost, Kessler Swarm Pod, Anti-Personnel. Level 3: Neutral Particle Beam,
  Telemetry Leech, Bio-Organic. Level 2: Point-Defense Laser, Chronos.
  - Kessler darts stop on a part they can't get through.
  - The Anti-Personnel Missile spares Kerbals in parts armoured above level 4.
  - The Bio-Organic Missile does nothing at all if the part it hits is armoured above level 3.
  - The Chronos Missile's slowing and rust don't take on a part armoured above level 2.
  With BDArmory Continued there are no armour levels, and nothing changes.

## 1.1.1

- **RG-90 Gauss Cannon and RG-90T Gauss Turret fire at once** when you pull the trigger, then need 10 s before the
  next shot. The 2 s charge-up, its sparks and its sound are gone.
- **XBM-1 Bio-Organic Missile:** only breaks parts that are small in size as well as light (no more than 2 m across).
  Big procedural parts that report a tiny mass were being broken whatever their size.
- Building against a KSP install whose game assemblies need netstandard.dll (KSP Retooled) works.

## 1.1.0

- **Works alongside Ishiaki's Volumetric Explosions.** The gravity well's closing pulse and the trigger charges of the
  Blue Rinse, gravity and tachyon bombs no longer get a fireball drawn over FFW's own effect: their explosion models
  are now `FX/Hits/gravityPulseEMP` and `FX/Hits/triggerEMP`, which Volumetric Explosions leaves to BDArmory (as it
  does EMPs), and with VFX Reconfigured installed BDArmory's own picture of them is hidden too (damage and sound are
  unchanged). Without Volumetric Explosions nothing looks different.
- With VFX Reconfigured 0.13.0 and Volumetric Explosions, the Mushroom Bomb's fire is green and its smoke dark green
  again, and the antimatter looks are violet (VFX Reconfigured recolours Volumetric Explosions' blast). Its explosions
  can't be slowed by the tachyon field: Volumetric Explosions has no way to ask for that yet.

## 1.0.0

The first public release (0.34.0 with the changes below).

- **Works with BDArmory Continued 1.13.1 as well as BDArmory Lite.** The Mushroom Bomb, "Mirror Image" bomb and
  AGM-187 Pluto now give BDArmory a fixed 100 m blast radius for its bookkeeping (their real blast is unchanged).
  BDArmory worked one out from the yield (22 km, 350 km and 16 km), so with BDArmory Continued the warhead didn't arm
  until the launching craft was 1.25 times that far away (a dud if it landed first). In both, guard mode wouldn't drop
  them below that altitude and the bomb aimer stayed hidden below it.
- README: requirements spelled out (KSP 1.12.x; BDArmory Lite 2.4.0+ or BDArmory Continued 1.13.1).

## 0.34.0

- **New part names**, in the style of BDArmory's (a designation and a name). Saved craft keep working: only the names
  you see changed.
  - Guns: NPB-30 Neutral Particle Beam Gun (Neutron Gun), TPR-10 Tachyon Pulse Rifle (Tachyon Gun), RG-90 Twin-Rail
    Gauss Cannon, RG-90T Gyro-Mount Gauss Turret, BW-82 Antimatter-ial Rifle, BW-82M Antimatter Containment Trap,
    BW-7 Gravitolium Repulsor Beam, GT-8 Gravitolium Tractor Beam, THEL-5 High-Energy Laser (Heavy Laser Cannon),
    BW-50 Point-Defense Laser Array.
  - Bombs: Mk 0 Gravitic Bomb (Gravity Bomb), BW-1000 Warp Bomb, Mk 5 Tachyon Void Bomb (Tachyon Bomb), "Mirror
    Image" Pair-Annihilation Bomb (Antimatter Bomb), SB-3 Blue Rinse Solinium Bomb, BW-12 Seismic Charge; the
    Mushroom Bomb keeps its name.
  - Missiles: AGM-187 Pluto Nuclear Ramjet Missile (Long Range Nuclear Cruise Missile), AIM-9Q Ghost Phase-Shift
    Missile, BW-500 Kessler Swarm Pod, BW-88 Telemetry Leech Missile, AIM-50C Chronos Missile (Chronos Rust-Dart),
    KBW-1 Thor Kinetic Bombardment Rod and KBW-1B Thor Boosted Kinetic Rod (Orbital Kinetic Rods), ASM-135K ASAT
    Missile (Satellite Intercept Missile), BW-13 K.R.A.K.E.N. Missile, BW-16 Anti-Personnel Missile, XBM-1
    Bio-Organic Missile (Living Flesh Missile).
  - Countermeasures and sensors: BW-1 Cloaking Device, DS-20 Deflector Shield Projector (Force Field Generator),
    ALE-60 Holographic Decoy Projector (Hologram Generator), BW-99 Signal Scrambler, BW-15 CommNet Manager, BW-14
    Alcubierre Micro-Hop Drive, BW-41 Optical Tracking Camera, BW-77 CommNet Signal Tracker, PSY-2 Psionic Target
    Sensor (Consciousness Field Sensor), KH-11K Orbital Reconnaissance Camera (Orbital Camera). Tachyon-B-Gone and the
    B.U.T.T.O.N. keep their names.
  - The weapon manager's short names, the descriptions that mention other parts and the missiles' "no lock" message
    use the new names.
- **GT-8 Gravitolium Tractor Beam**: a more detailed model with the same layout. An armoured, hazard-striped base and a
  vented turntable drum; a safety-yellow I-beam yoke with yaw and pitch drive motors, a cable run and a TRACTOR plate;
  a faceted dish with a yellow back in panels between ribs, a finned rear housing, a bolted rim and a ribbed bowl of
  pale emitter panels round a glowing core; three faceted prongs with field-coil collars holding the pale-blue lens.
  The pitch motor makes it about 15 cm wider on one side.

## 0.33.1

- **No more flickering (z-fighting)** where two surfaces met in one plane:
  - **Gauss Cannon / Turret**: the breech's sides and the front collar (the collar now stands proud); the tops of the
    front bus-bar blocks (a terminal nut hidden inside each); the turret's ring clamp where it meets the rails'
    windows; the Hidden variant's junction box plate and spine plate (their chamfers folded their ends over).
  - **Alcubierre Micro-Hop Drive**: the vent panels on the body's sides.
  - **Antimatter-ial Rifle**: the scope mounts' ends and the rail ribs; the blocks under the barrel.
  - **Orbital Kinetic Rod** (both): the thruster ports.
  - **Neutron Gun**: the flange bolts' corners, the spine under the front pedestal, the waveguide's base collar, the
    mount bolts.
  - **Tachyon Gun**: the muzzle's back plate (now a little larger than the frame), the dial's boss plate and the brass
    side rail, the mount bolts.
  - **Gravitolium Repulsor Beam**: the field coils' inner faces and the cage struts; the mount bolts.
  - **Point-Defense Laser Array**: the trunnion stubs.
- **B.U.T.T.O.N.**: the glass cover's front and back rim bars no longer stick out past the sides.
- **Alcubierre Micro-Hop Drive**: the crown's blades now run from the hub out into the rim (they floated between them).

## 0.33.0

- **More detailed models:**
  - **Gauss Cannon**: a capacitor bank with copper bus bars on the breech, copper rails in windowed covers (the
    charging glow shows through from every side), clamp bands, a squared muzzle block; a faceted fairing for the
    Hidden variant.
  - **Gauss Cannon Turret**: the new cannon in faceted gyro rings on an armoured base with a vented drum.
  - **Gravitolium Repulsor Beam**: a faceted containment cage with field coils round the black hole, a receiver with
    capacitor cans and power conduits, and segmented horns with coil collars. It is about 0.4 m longer at the back.
- **Gauss charge sparks** now start just outside the rails and fly outwards. They spawned inside the gun, so the gun
  itself hid them from many angles (the turret showed them only when aimed some ways).
- **Alcubierre Micro-Hop Drive**: electric blue instead of violet; no more flickering where the clamp tips' end caps
  met the clamps.
- **Tachyon-B-Gone**: the coil's ends run smoothly into the end caps (they were cut off).
- **B.U.T.T.O.N.**: no more flickering along the glass cover's rim.
- **Consciousness Field Sensor**: its cables curve down into the hull.
- **Cloaking Device**: its panels glow and its rings turn all the time again, as on BDArmory Extended's part, brighter
  and faster while it's on.
- **Living Flesh**: the giant tendrils have a ball at each joint and a rounded tip: no gaps on the outside of a bend,
  and no open ends to see into while they grow.
- **Part icons**: glass is left out of the icons (the brain, the button and so on show through). The see-through
  shader of 0.32.0 flickered between solid and black, because the editor resets the icons' colours.

## 0.32.0

- **New and reworked models:**
  - **Tachyon Gun**: a chronometer rifle: a long octagonal gunmetal shroud with brass bands and rails, green emitter
    slots, a green crystal in a squared muzzle, and a chronometer dial on the receiver (the hands race while it fires).
  - **Neutron Gun**: a linac gun: an electron-gun housing, a klystron and waveguide, and ten accelerating cavities
    whose windows and beam port glow blue.
  - **Antimatter-ial Rifle** and **Antimatter Containment Trap**: after Far Future Technologies' antimatter tanks: a
    dark tank in a braced cage with foil patches, a magenta window band and status lights. The rifle carries the cell
    behind a chunky breech, with four accelerator collars, a muzzle brake and a scope; the trap is the cell on a cradle.
  - **Alcubierre Micro-Hop Drive**: a twelve-sided gravimetric generator after Blueshift's gravitic generators (coil
    bays, a toothed coil crown), with a slim warp ring in three clamps.
  - **Force Field Generator**: rebuilt after the radial repulsorlift: a ribbed housing round a bowl of glowing field
    liquid, with a turning crystal in the middle.
  - **B.U.T.T.O.N.**: its own model at last: a big red button on a hazard-striped box under a flipped-open glass cover.
    It glows through the countdown and flashes with each beep. Its attach point moved to the bottom of the box.
  - **Cloaking Device**: now BDArmory Extended's cloaking device model (BDArmory Lite 2.3.0 drops that part; this
    replaces it). Its panels glow and its rings spin while it's on. **It's now an inline 1.25 m part** (it also fits on
    a surface): re-attach it on existing craft.
  - **Tachyon-B-Gone**: greys all over except the coil, which now sits on a solid core and meets the ends.
  - **Consciousness Field Sensor**: half as tall a glass dome, the brain lower on a short stem.
  - **Living Flesh Missile**: ten tendrils spaced evenly round it, plus fleshy bulges and eyes on its skin.
  - **Orbital Kinetic Rod (Antimatter Boosted)**: the boosters are caged, foil-wrapped tanks after FFT's, with status
    lights.
  - **CommNet Manager**: a grey box instead of blue.
- **Point-Defense Laser Array**: its 20 beams are continuous instead of pulsing (the same damage, power and heat over
  time: 25 damage per beam per second, 160 EC/s).
- **Heavy Laser Cannon**: a bigger beam: a white-hot core in a wide, flickering glow, thicker strands round it, and a
  blaze at the muzzle and where it hits.
- **K.R.A.K.E.N.**: the craft it hits no longer gets a red wave: it wears the missile's red and cyan glitch ghosts,
  strongest near the hit, from the hit until it settles.
- **Living Flesh**: eyes grow a little more often, and the part in the middle of the craft grows a few giant tendrils,
  half again as long as the craft is wide. They reach out segment by segment, writhe, search about, coil their tips,
  lash now and then, swallow (a glowing bulge creeps along them) and stream in the wind.
- **Gauss Cannon Turret** (and Gauss Cannon): the charge effects and charge sound now run for the whole charge and stop
  when the shot fires. The log notes how long the charge lasted, to help track down the turret's missing effects.
- **Part icons**: glass parts (domes, jars, covers) are see-through in the part list instead of solid.

## 0.31.0

- **The guns and turrets have their own models** (they were retinted BDArmory, BDArmory Extended and North Kerbin
  Dynamics parts). Their glows come up while they fire:
  - **Antimatter-ial Rifle**: a Penning-trap cannon. Its chamber's magenta windows show a speck of antimatter, lit
    while it holds any (flickering if containment loses power); three field coils flash with each shot. It has no
    fire or reload animations any more (the reload still takes 4 s).
  - **Antimatter Containment Trap**: the same magnetic bottle, on a radial plate. Now built at full size (it was a
    scaled-up ammo box).
  - **Neutron Gun**: a clinical white emitter block and a barrel through three blue "gravity lens" discs.
  - **Gauss Cannon**: twin rails whose gap glows up blue over the 2 s charge and flashes on the shot. The Hidden
    variant is a smooth fairing over it.
  - **Gauss Cannon Turret**: the same cannon in a pair of gyro rings (the outer one turns, the inner one tilts).
  - **Point-Defense Laser Array**: 20 magenta emitters (5 x 4) in a box on a swivel and hinge. Every pulse is 20
    parallel beams, each doing a twentieth of the old damage. No deploy animation.
  - **Tractor Beam**: a yellow emitter dish on a yoke, with three prongs holding a pale blue lens.
  - **Heavy Laser Cannon**: after the Exodus laser on Star Citizen's Idris-K, on side trunnions. Its capacitor slots,
    vents and emitter glow orange while it fires.
  - **Tachyon Gun**: a brass barrel with a green lens and an alarm-clock drum at the back. The hands tick round
    slowly, and race while it fires.
  - **Gravitolium Repulsor Beam**: a caged tiny black hole (the Gravity Bomb's lensing core) behind two curved horns.
- All the fixed guns are radial, attached by their base. Their sizes changed a little (the Neutron Gun and Tachyon Gun
  are no longer scaled down), so check the guns on existing craft.

## 0.30.1

- **Satellite Intercept Missile**:
  - No longer blows itself up a few seconds after launch. BDArmory counted it as a "miss" once it climbed past a
    ceiling a few km over its launch height, and self-destructed it 1.5 s later; it now skips that check, as the
    Nuclear Cruise Missile does.
  - 20% smaller: 1 m across and about 7.6 m tall (it was 1.25 m). Mass scaled to match; the same 6 km/s boost.
- **Living Flesh**:
  - Possessed Kerbals look it: raw red skin, glowing red pupils, bloodshot eyes, throbbing lumps of flesh on their
    head and body, and a third eye on their forehead. It shows in their portrait, in IVA and on EVA.
  - You can't see through a possessed Kerbal's eyes: IVA moves on to a healthy crewmate, or stays outside if there's
    none.
  - If a possessed Kerbal is flying the craft and a probe core aboard can control it, the probe core takes over (or
    else a command part with healthy crew), and the flesh doesn't get the controls.

## 0.30.0

- **Countermeasures have their own models** (they were retinted BDArmory parts). All are radial, with a stack node on
  the back as well, and show what they're doing:
  - **Cloaking Device**: a hex base with eight crystal prisms round a lens emitter. The prisms glow blue and the
    emitter pulses while it's on.
  - **Force Field Generator**: a faceted blue crystal held in three prongs over a drum. It turns slowly, glows while
    the field is up and flares with each blocked hit.
  - **Hologram Generator**: a box with a glass dome over a turning head of five projector lenses, which glow (and turn
    faster) while the holograms are out.
  - **Signal Scrambler**: an olive box with a phased-array face and three stubby antennas. Its amber lamps blink and
    the array glows while it jams.
  - **Alcubierre Micro-Hop Drive**: a dark pod on a pylon with a violet warp ring. The ring spins faster and glows
    brighter as the drive recharges, and flares when it hops.
  - **Tachyon-B-Gone**: a cream-and-lime canister with a green coil glowing in its window while it's on, and a big
    orange sticker.
  - **CommNet Manager**: a little switch box with an antenna. Its lever flips up and its lamp turns green when CommNet
    is on; down and red when it's off.

## 0.29.1

- **Satellite Intercept Missile**: its booster always burns now (it only did once it had planned an intercept: if
  the plan failed, it sat on the pad on BDArmory's token thrust), straight up the launch line when there's no plan.
  More thrust: 6 km/s over 40 s (15 g). Planning errors are caught and logged.
- **Orbital Kinetic Rod (Antimatter Boosted)**: dropped boosters are pushed out sideways, away from the rod, and
  tumble as they fall behind.
- **Orbital Camera**: a stack node on its back (the base plate), so it can go on a node as well as on a surface.
- **Sensors and cameras** are in BDArmory's Radars tab with the targeting pods (they were in a "Targeting" tab that
  BDArmory doesn't have).

## 0.29.0

- **Orbital Camera** (new): a long-range targeting camera for looking down from orbit. A big white telescope with a
  slanted sunshade, laser rangefinder and finder camera, on a yoke over a turntable with star trackers, a radar dish
  and radiator fins. Its full-colour camera view (the weapon manager's modules, like BDArmory's targeting pod) sees
  and locks GPS points on the ground up to 500 km away (beyond where the terrain has colliders: it reads the
  terrain's heights), zooms to 0.02°, and renders at twice your BDArmory camera resolution (up to 2048) with
  antialiasing. Not a tracking sensor for FFW missiles.
- **Satellite Intercept Missile** (new): a 1.25 m, 9.5 m direct-ascent anti-satellite missile, CommNet-tracked.
  Stands on its tail; fire it from the ground or a ship at a satellite up to about 300 km up. It plans where to meet
  the satellite, its booster (6 km/s over 40 s since 0.29.1) puts it on a coast that crosses the satellite's orbit as the
  satellite gets there, the booster drops and the fairing splits off, and the gold-foil kill vehicle's thrusters
  (four divert jets and four attitude jets, 600 m/s) null the last of the miss. Hit-to-kill at several km/s; a miss
  within 5 m sets off a small fragmentation charge. It keeps itself and its target loaded out to 450 km while it flies.
- **CommNet tracking** now follows craft beyond physics range (it rides their radio link, not their physics).

## 0.28.3

- **Orbital Kinetic Rods**: fixed a rod hitting land vanishing without a blast (or, slow, without leaving its dud).
  It found the ground by raycasting against terrain colliders, which KSP only builds near the active craft, and
  too late for something this fast; missing them, the rod went under the surface and KSP deleted it. It now checks
  its path against the terrain's own heights each step, as it already did for the sea.
- **Orbital Kinetic Rod** (plain): now immune to heat too.
- **Quantum Phase-Shift Missile**: its fallback (blowing the part up if it survives its detonation) can no longer go
  off in the same frame as the detonation, which could have made a second explosion.

## 0.28.2

- **Orbital Kinetic Rod (Antimatter Boosted)**: now immune to heat, so it survives a 15 km/s re-entry. Its temperatures
  are held down every step and it takes no convective heating.
- **Orbital Kinetic Rod (Antimatter Boosted)**: the dropped boosters now slow down (20 m/s², like drag) and fall
  behind the rod instead of riding along beside it until they're removed.
- **Missile exhaust in orbit**: fixed a second trail that rode along with the firing craft (and, once you switched to
  the missile, beside the missile). It was the exhaust smoke: BDArmory never hands a missile's exhaust particles to
  KSP's floating-origin shifting, so in orbit, where KSP moves the world past the active craft every step, the smoke
  stayed with whichever craft was active. FFW missiles now register their exhaust when fired.

## 0.28.1

- **Quantum Phase-Shift Missile**: fixed it falling out of the sky after phasing out instead of reappearing inside
  its target. BDArmory let go of the hidden missile every physics step (and then counted it as a miss), so it
  dropped. While it's out of phase, BDArmory's flight step for it is now skipped, and the missile is carried along
  with its target until it reappears inside the hull. It then detonates at once, whatever its arming state, and if
  the part somehow survives that, it's blown up the next step. Each step (phasing out, back in phase) is logged to
  KSP.log.

## 0.28.0

- **Optical Tracking Camera**: now has a camera view in the weapon manager's modules list, like BDArmory's targeting
  ball and pod, but in full colour. While you have a target the camera slews onto it and follows it, and the target is
  marked in red in the camera view (only there, not in the main view). With no target it works as BDArmory's
  targeting pod does: slew, lock and send GPS coordinates. Target selection for FFW missiles is unchanged. (The red
  mark needs the shader bundle: build on Windows with `py tools\make.py --deploy`.)
- **K.R.A.K.E.N. Missile**: much more glitching: the sections jerk three times as far and twist more than twice as
  much, several at once, many times a second once fired (and a few times a second on the rail and in the editor); the
  red and cyan ghosts stray further and jump more than twice as often. Its colours are now black and blood red
  (bands, glowing core and seeker, lettering, glass, glow and trail) instead of Jool green.
- **Consciousness Field Sensor**: a larger, redder brain, glowing red, with six fleshy tendrils trailing from its
  underside and snaking over the floor of the jar; bubbles rise through the fluid beside it.
- Note: the camera's ball moved in its model (it now hangs where BDArmory's camera expects it); craft keep the part,
  but its ball starts out looking straight away from the hull.

## 0.27.0

New looks for the Living Flesh Missile and the boosted rod's nozzles, more glitching on the K.R.A.K.E.N., and models
for the three tracking sensors.

- **Living Flesh Missile**: now North Kerbin Dynamics' MM-40 Exocet model (by Harpwner, CC BY-SA 4.0) in living
  flesh, with five long fleshy tendrils (1.5-2.5 m) trailing off its tail and from under its wing roots. On the rail
  and in the editor they hang and sway slowly (blown back by the airflow in flight); once it's fired they stream
  back and writhe, the tips lagging like whips, their veins beating with the missile's dark red heartbeat. Its
  flight is unchanged.
- **K.R.A.K.E.N. Missile**: its sections now jerk about a little on the rail and in the editor too (small and every
  second or two), and much harder once fired. Red and cyan ghost copies of it jump about a few cm to either side in
  glitchy steps, torn into slices (chromatic aberration): faint on the rail, strong once fired. (The ghosts need the
  shader bundle: build on Windows with `py tools\make.py --deploy`.)
- **Orbital Kinetic Rod (Antimatter Boosted)**: new nozzles after Sterling Systems' Immolator: a light grey collar
  with bronze coil blocks, six dark grey angular vanes in an open cage, two thick rings round them with ribbed bronze
  rims, and a violet bell inside that glows while it burns. No more overlapping faces (the orange triangles) in the
  nozzles. The boosters sit 8 mm further out, so the rail point moved up a little.
- **Optical Tracking Camera**: a model after Raytheon's MTS-B (the MQ-9 Reaper's sensor ball): a grey ball on a short
  yoke under a round mount, its flat window with one big lens, two medium lenses and a laser rangefinder. The yoke
  turns and the ball tilts to follow the target.
- **CommNet Signal Tracker**: a model after an AN/PRC-style field radio: an olive-grey ruggedised box with rubber
  corner guards, two knobs and a glowing green screen, a folding whip antenna and a small Yagi on top that turns to
  point at the target.
- **Consciousness Field Sensor**: a brain in a jar: a tall glass cylinder with a rounded top, full of faintly green
  fluid, on a dark metal base with thick cables. The brain glows and pulses slowly, brighter and faster while it
  tracks, and swells a little with each pulse.
- Note: the sensors now attach by their bases, standing out from the hull; the Living Flesh Missile's and the boosted
  rod's rail points moved with their models. Craft saved with the old ones may need these parts re-attached.

## 0.26.0

Models for the last three missiles.

- **Orbital Kinetic Rod**: a dark grey tungsten rod, 5 m long and 0.25 m across, with a long sharp cone (faint
  temper colours at the tip from re-entry heat), four small swept fins in an X, faint Bobrigh markings, and two rings
  of small attitude-thruster blocks that puff white as it steers onto its target.
- **Orbital Kinetic Rod (Antimatter Boosted)**: the same rod with four antimatter boosters between the fins, in Far
  Future Technologies' antimatter-tank look (light grey panels, crinkled gold foil), each with a long magnetic nozzle
  of copper coils round a throat that glows violet while it burns. They fall away when the burn ends. It now hangs
  from its top booster on the rail.
- **K.R.A.K.E.N. Missile**: a "glitched" Maverick, black with Jool-green bands. Its four sections are knocked out of
  line round a glowing green core, with a green-eyed glass seeker and torn, colour-shifted paint. Once fired the
  sections jerk about and the core glows brighter.
- Note: the rods' attachment points moved with the new models; craft saved with the old placeholders may need the
  rods re-attached.

## 0.25.0

- **Living Flesh Missile**: a thin layer of slime now creeps over the hull from the hit, just ahead of the growths:
  a nearly clear wet film laced with fine dark-red veins, the veins reaching a little ahead of it and its advancing
  edge a little brighter. Behind the front a faint film stays for good, pulsing slowly. (Needs the shader bundle:
  build on Windows with `py tools\make.py --deploy`.)
- **Living Flesh Missile**: no real blast any more. It breaks only small parts (under 50 kg, fuel included) within
  3 m of the hit, such as antennas, solar panels and small control surfaces, never the root part or crewed parts.
- **Living Flesh possession chance**: the slider in the difficulty settings now moves in steps of 5% (it could
  only be set to 0% or 100%).
- **B.U.T.T.O.N.**: the warning box is twice as large, and the beeps speed up as the count runs down (a second apart
  at first, a tenth of a second at the end) instead of once a second.
- **Tractor Beam**: no more hit sparks, smoke or hit sounds where the beam touches a craft (BDArmory makes its
  bullet-hit effect for every laser, heat rays included; it's now skipped for tractor beams, needs Harmony), and
  no more smoke at the muzzle (the placeholder model's own smoke emitters are removed).

## 0.24.0

Kinetic Rod fixes.

- **Boosted rod, no target**: it now flies perfectly straight along the way it was pointing when released. (It was
  steering at a stray point BDArmory leaves in its target field when there is no GPS target.) Gravity is cancelled
  and any sideways speed over the ground is removed. With a GPS target it still aims the burn at the target.
- **Boosted rod, delta-v**: the full 15 km/s (3000 m/s² for 5 s) is now applied by the mod itself, step by step,
  instead of relying on BDArmory's thrust and fuel-mass handling. The speed reached is written to KSP.log when
  the burn ends.
- **Duds**: a rod hitting the ground or sea under 200 m/s now disappears quietly (no part-breaking effect from VFX
  Reconfigured) and a copy of it stays buried in the ground for five minutes. KSP's own crash damage can no longer
  break it first, and the impact check looks further ahead, based on the rod's length.

## 0.23.0

Fixes and changes from the first in-game test of the second round.

- **Living Flesh Missile**: now a plain missile, BDArmory Lite's AMRAAM (model, mass and motor), skinned in flesh,
  so it can launch from the ground. Much less damage: a small blast (1.5 kg), less drag from the growths (at most
  about 3 kN a part at 25 kPa), and fewer choked engines (30%), seized control surfaces (30%) and leaks (25%).
  The growths are more varied (lumps in many shapes, clusters, cords along the hull, longer and shorter
  tentacles), each lump and tentacle pulses to its own heartbeat, a few blinking eyes appear that follow the
  camera, and the tentacles stream out behind in the airflow and against the craft's acceleration (hanging down
  at rest).
- **K.R.A.K.E.N.**: the 3 s glitch is now visible (each part's model jerks and spins on its own; the old forces
  were held still by autostruts and rigid attachment). The new shape is made by moving the parts there and then
  building fresh joints where they are, so nothing strains back and they stay locked together; autostruts are
  rebuilt and joint-reinforcement mods are told the craft changed.
- **B.U.T.T.O.N.**: the warning is a small translucent black box at the bottom right, next to the Kerbal
  portraits; the count flares brighter on each beep instead of blinking out. Parts go twice as fast (0.075 s per
  link), each with a firecracker bang: a bright flash, sparks, a crack and a little smoke.
- **Tractor Beam**: no more muzzle flash, bullet-hit sparks or hit sounds.
- Missile and bomb trails fade about twice as fast.

## 0.22.0

- **Living Flesh Missile** (new, consciousness-tracked): the Telemetry Leech's body grown over in wet red flesh,
  its veins pulsing dark red once fired. A medium blast and a red wave over the craft it hits; then lumps of flesh
  and swaying tentacles grow out of its parts, spreading from the hit over 20 seconds, throbbing, and staying for
  good (they're kept in the save). Each grown part drags in air; some engines are choked to 0–25% thrust, some
  control surfaces seize, and some tanks leak 1% a second (never ElectricCharge).
- Each Kerbal aboard has a chance of being taken over (25%; a new setting under Settings → Difficulty Options →
  Far Future Weaponry). Possessed Kerbals who aren't flying do nothing, but if one sits in the part the craft is
  controlled from, the flesh takes the controls (over the player and BDArmory's AI pilot) and flies it at full
  throttle into the nearest water: the closest sea on worlds with one, the nearest pole on icy Duna, Vall, Eeloo
  and Minmus, and straight into the ground elsewhere. In air it cruises about 1500 m up until it's close, then dives.

## 0.21.0

- **K.R.A.K.E.N. Missile** (new, consciousness-tracked; placeholder model): no real blast. A wave of red light
  passes over the craft it hits, then the whole craft glitches out of control for 3 seconds, every part jerking
  and twisting on its own, nothing breaking or taking damage meanwhile. Then it comes apart: a random fifth of its
  parts tear off and fly away, and every other part is left bent at a new angle (up to 180° about each axis) and
  shifted (up to 0.5 m along each), worst near the hit. The new shape holds, and is kept if the craft is saved.

## 0.20.0

The Orbital Kinetic Rods (placeholder models for now).

- **Orbital Kinetic Rod**: a GPS-guided rod to drop from orbit or a high, fast trajectory. No drag, and it shrugs off
  re-entry heat (10,000 K). It keeps pointed along its flight while small attitude thrusters nudge it onto the GPS
  target (250 m/s of corrections). It hits like 1000 tonnes: the blast is the kinetic energy of that mass at its
  speed relative to what it hits, about 12 kilotons at 10 km/s, a quarter of that at 5 km/s. Under 200 m/s there's
  no blast at all: it buries itself in the ground as a harmless dud for a few minutes. It looks ahead each physics
  step, so it can't pass through a target or the ground between steps at these speeds. It can't be armed or set off
  from its window or an action group.
- **Orbital Kinetic Rod (Antimatter Boosted)**: as the plain rod, plus antimatter boosters that burn the moment it's
  released: 3000 m/s² for 5 seconds (15 km/s), aimed so it ends up flying at the target, with a violet glow left
  behind while they burn. Their plumes wreck anything within 50 m behind it (except the craft that fired it).
  Destroyed before the boosters are spent (even on the rail), it goes up in a small antimatter blast.
- Missile and bomb trails can now be limited to part of the flight (`seconds` on ModuleFFWTrail).

## 0.19.0

Two new turrets from the second design round (placeholder models for now).

- **Tractor Beam**: a turret that pulls everything in its thin cone (out to 250 m) in and holds it 5 m in front of
  the muzzle, steady however you fly. No damage. 200 ElectricCharge a second while it fires. It aims and fires like
  any BDArmory weapon (by hand, or the weapon manager in guard mode). Drawn as a faint blue cone that fades with
  distance, its bands drifting inwards, with space bent slightly inside it, and a low hum.
- **Heavy Laser Cannon**: a slow, heavy turret firing a huge continuous orange beam out to 5 km, aimed by the weapon
  manager or by hand. Extremely high damage, next to no splash, and the craft it burns slowly heats up all over
  (unless its force field is up). Twisting strands of plasma round the beam, a hot glow and sparks where it hits.
  Heavy ElectricCharge draw.

## 0.18.0

The first parts of the second design round, and changes from the updated design document.

- **CommNet Manager** (new, Countermeasures): shows the craft's CommNet link (where it goes, how many hops) and its
  strength, and switches CommNet on and off from the PAW or an action group (remembered in the save). Switched off,
  the craft drops off CommNet: CommNet tracking (Telemetry Leech, CommNet Signal Tracker) can't follow it, it can't
  transmit science, and a craft with no Kerbals aboard can't be flown (including by BDArmory's AI pilot).
  Placeholder model.
- **B.U.T.T.O.N.** (new, Control): a self-destruct button. Press it from the PAW, an action group, or as a Kerbal on
  EVA beside it: a 5-second countdown beeps and flashes on screen (it can be cancelled), then explosions spread from
  the button through every part of the ship, about 0.15 s per joint. The parts are destroyed as normal, so whatever
  they do when destroyed, they do. Shooting the button starts the countdown (it can still be cancelled); shooting it
  to pieces means nothing can stop it. Placeholder model.
- **CommNet blackouts are real now** (needs Harmony): the Telemetry Leech's and the Signal Scrambler's blackouts used
  to hide a craft only from FFW's CommNet tracking; KSP's own CommNet link stayed up. Now the craft's antennas give
  CommNet nothing while blacked out, so it really loses its link (and, if CommNet requires a signal for control, its
  probe control).
- The **Kraken Missile** is now the **Anti-Personnel Missile** (only its name: craft that carry it keep it).
- **Tachyon-be-gone** is now spelled **Tachyon-B-Gone**, and has its quote from Bobrigh Inc.
- **Kessler Swarm Pod**: its quote says 500 lawn darts, as many as it fires.
- **Point-Defense Laser Array**: its quote is a little cleaner.
- Fixed: a stray line at the end of the three sensors' configs (Optical Tracking Camera, CommNet Signal Tracker,
  Consciousness Field Sensor). The validator now catches stray text in configs.

## 0.17.2

- **Chronos Rust-Dart**: the hourglass glass is much darker and more opaque (smoked glass), so its shape stands out
  from a distance; the glowing sand still shows through.

## 0.17.1

- **Chronos Rust-Dart**:
  - The hourglass glass is darker, smoky and more opaque, with an inner wall so it reads as thick glass.
  - The sand now fills each bulb out to the glass at any level, and moves from the top bulb to the bottom by volume.
    Before, it was shrunk as a whole, which left the bottom pile small and oddly shaped.
  - The sand texture is 4 times sharper: fine grains of mixed greens, a few of them sparkling.
  - A fine, clearly visible stream of sand falls through the neck onto the pile, its grains moving. It shows on the
    rail and in the editor too.
  - No more markings.
- **Kessler Swarm Pod**: its three lines of text are spaced further apart.
- **Quantum Phase-Shift Missile**: no more markings.
- **Telemetry Leech**: the mouth is a machine now rather than flesh:
  - a ribbed metal collar for a lip;
  - a machined gunmetal disc with grooves, panel seams and glowing cyan circuit rings;
  - steel electrode teeth with glowing tips;
  - electric-blue sparks jumping between the teeth: a few on the rail and in the editor, many once fired (new
    ModuleFFWSparkGap).

## 0.17.0

**Rebuild the shader bundle on Windows** (`tools/make.py`): the Phase-Shift Missile's blur is a new shader. Without it
the missile is drawn plain. **Re-attach these four missiles on existing craft**: their models changed, so their attach
points moved.

The last four borrowed missile models are replaced by the mod's own:
- **Chronos Rust-Dart**: a Starstreak-style dart in gunmetal and brass with a tungsten needle. Its middle is an
  hourglass of brass plates, turned posts and glass, holding glowing green sand. The sand sits still on the rail and
  runs out over the dart's flight once fired (new ModuleFFWHourglass).
- **Kessler Swarm Pod**: an olive-drab cluster canister after the M26 rocket and CBU-97. It has four riveted panels
  with red cutting cords, two steel straps, hazard stripes, a yellow live band, a small radar radome and stencils.
- **Telemetry Leech**: a faceted JASSM-style body whose nose is a lamprey's mouth: a thick lip, a cupped disc of
  steel teeth in four rings, and a dish antenna in the throat. Seven glowing gill pores on each side and a Wi-Fi mark
  glow faintly on the rail and brightly once fired.
- **Quantum Phase-Shift Missile**: an AIM-120 shape in pale grey with glowing cyan bands ("PROBABLY HERE"). The new
  PhaseBlur shader makes it shimmer and trail faint ghost copies of its outline, which hop about it. It's faint on the
  rail, stronger in flight, and strongest as it closes on its target, just before it phases out (new
  ModuleFFWPhaseBlur).

## 0.16.1

- **Tachyon Bomb: the reformed dud is no longer solid magenta.** Its copy of the bomb shared the bomb's glow
  materials, which are deleted with the bomb; it now has its own.
- **The Tachyon Bomb stops everything else's time too**, not just craft and BDArmory explosions:
  - other FFW bombs' fields (the gravity well and its pull, the Blue Rinse sphere, the warp bomb, the seismic ring),
    along with their sounds, flashes, lenses, waves and arcs, slow and hang inside the field, then carry on;
  - Kessler darts, missile and projectile trails, and impact flashes;
  - BDArmory bullets and rockets in flight stop where they are, then fly on (Harmony needed, as for the force field);
  - a craft held in stopped time takes no damage from anything: lasers, the seismic ring, darts, tachyon hits,
    and the Blue Rinse, Kraken and Telemetry Leech effects. What was coming for it waits, frozen, and arrives once
    time runs again. A force field on it doesn't pay for blocked hits.

## 0.16.0

**Rebuild the shader bundle on Windows** (`tools/make.py`): the Gravity Bomb's new black hole is a new shader. Without
it the core is a plain glowing violet sphere, as before. **Re-attach the Seismic Charge on existing craft** (it's
smaller, so its attach point moved).

- **Gravity Bomb**:
  - The paint is now faded grey instead of olive drab.
  - The window bars sit inside the opening: they no longer stick out of the shell. There are now two bars each way,
    leaving the middle clear.
  - The core is a tiny black hole, after Helldivers 2's Meridian: a black horizon, a thin, bright violet photon ring,
    and a violet and blue accretion swirling in. The cavity behind it is a faint glowing nebula, which the hole bends
    round itself (real screen-space gravitational lensing). Dim on the rail, bright once armed.
- **Tachyon Bomb**: the clock is a proper brass alarm clock:
  - a brass case with a domed back and a raised bezel round the dial;
  - the bells sit on posts on the case, with the hammer between them and a carrying handle behind;
  - feet at the bottom;
  - a saddle block mounts it on the bomb, held by two closed metal bands.

  The wire panel now follows the bomb's curve with a closed frame, and the wires end in it.
- **Seismic Charge**: half the size (0.7 m long, 0.38 m across); its arcs are shorter and thinner to match.

## 0.15.0

Every bomb now has its own model. **Craft already carrying one of these four need it re-attached** (sizes and attach
points changed).

- **Gravity Bomb**: the "basement relic", an old, stubby WWII-style bomb in faded olive drab, rusted and dented, with
  a worn yellow nose band, a faded stencil and a box tail. In a riveted, caged window on each side, a violet gravity
  core glows faintly, and brightly once armed.
- **Tachyon Bomb**: black and green, with a big twin-bell alarm clock strapped to its side and red, blue and yellow
  wires running from it into an open panel. The clock's hands move: they keep time on the rail, then run faster and
  faster once the bomb is dropped.
- **Blue Rinse**: after HBM's Nuclear Tech "The Blue Rinse": a grey solinium bomb with raised collar bands, straps, a
  big "SOL" stencil and long thin fins; its teal ring and teal lines glow softly, and pulse brighter once armed.
- **Seismic Charge**: after Star Wars' Void-7 seismic charge: a ribbed, barrel-shaped canister with rings of glowing
  amber slots at both ends; once armed the slots brighten and a node underneath crackles with blue electric arcs.

## 0.14.5

- **Long Range Nuclear Cruise Missile**, closer to the real SLAM (Mach 3 at treetop height, range effectively
  unlimited):
  - Cruises at 850 m/s (about Mach 2.5) instead of 300, with the ramjet's thrust raised to match (140 kN).
  - Range about 1,000 km (20 minutes of cruise); the weapon manager will fire it at targets up to 1,000 km away.
  - Keeps its tall fin up in cruise instead of sometimes flying upside down after a big turn.
  - **Craft built before this keep a cruise speed of 300 m/s** (BDArmory saves it with the craft): set "Cruise speed"
    to 850 in the missile's part window in the editor, or attach it again.
  - With Deadly Reentry, low-level Mach 2.5 runs hot: if it overheats, lower its cruise speed or raise its cruise
    altitude in the editor.

## 0.14.4

- **Long Range Nuclear Cruise Missile**:
  - The boosters give their full thrust in any air (only the ramjet's cruise thrust depends on the air now).
  - Ground launch: BDArmory's cruise guidance started by levelling the missile off the moment it left the rail, which
    flew it into the ground. Its guidance now waits out the 3.5 s boost; fired near the ground, the boosters pitch it
    up to 30 degrees and hold it there until they burn out.
  - No more self-destruct shortly after launch: BDArmory blows up a missile 1.5 s after deciding it has "missed" (its
    target behind it, lost, or too far above it). A cruise missile flies on to its GPS point instead, and if the point
    is out of range it flies until the ramjet's 380 s run out, then glides down and goes off where it lands.

## 0.14.3

- **Long Range Nuclear Cruise Missile** actually flies: it was far too weak for its weight. Its boost, cruise thrust,
  lift and steering are now in line with BDArmory's own AGM-86 cruise missile for a missile its size (130 kN boost for
  3.5 s, 22 kN cruise, twice the lift area, stronger steering), so it climbs off the ground and holds altitude once
  the boosters drop. It used to fall back to the ground and go off on impact. The boosters only pitch it up for the
  first 300 m now; BDArmory's guidance does the rest.
- **Missile trails** (every FFW missile) come from the engine at the tail, not the middle of the missile, so they no
  longer look wrong when it turns.

## 0.14.2

- **Long Range Nuclear Cruise Missile** can be launched from the ground: during the boost, below 1.5 km above the
  ground, the boosters pitch it up into a 35 degree climb (BDArmory steers it with its fins, which needs airspeed it
  doesn't have on the launcher, so it used to plough along the ground). It also drops off the rail for only 0.3 s
  before the boosters light, not a full second.

## 0.14.1

- **Long Range Nuclear Cruise Missile** model reshaped after the real SLAM: the ramjet is the rear of the fuselage,
  with its glowing nozzle on the centreline, and the forebody tapers in one long line to the needle nose. The intake is
  a divertless chin scoop that curves up into the belly (no more separate duct, and no more clipping).

## 0.14.0

- **Long Range Nuclear Cruise Missile**: its own model, replacing the borrowed placeholder. After Project Pluto's
  SLAM, 8 m long: a silver fuselage with a long black nose, canards and a tall fin, the ramjet duct underneath with a
  spiked intake, and Bobrigh Weaponry markings. Three solid boosters (top left, top right, bottom) fire for the launch,
  then fall away; once the ramjet takes over, its nozzle glows red-hot. A little heavier and more powerful to match.
  **Craft already carrying one need it re-attached** (its size and attach point changed).

## 0.13.1

- **Mushroom Bomb**: a darker blue-grey (it was too purple), with muted slate-purple fins; the fins now sit flush on the
  tail all the way along instead of floating clear of it in the middle.

## 0.13.0

- **Mushroom Bomb**: its own model, replacing the borrowed placeholder: the cartoon periwinkle bomb (after Fat Man) at
  two-thirds Fat Man scale, 2.2 m long and 1 m across. A fat egg with a rounded nose split off by a dark seam, a small
  knob at the tip, and four tall purple fins, with a light touch of KSP detail: bolt rings at the seam, faint panel
  lines, a hatch on each side. **Craft already carrying a Mushroom Bomb need it re-attached** (its size and attach
  point changed).

## 0.12.2

- **Antimatter Bomb**: the foil is a brighter gold and much shinier, with crinkles that catch the light; the gaps in
  the sides of the purple grooves are closed.
- **Kraken Missile**: some fin edges, plate boxes and wires were inside-out (invisible from one side), the wire and
  electrode ends were open, and there was a thin gap round the edge of the dome's base plate. All fixed.

## 0.12.1

Fixes from a code review. **Needs the rebuilt shader bundle.**

- Saving (F5, autosave, leaving to the Space Center) while a craft was frozen by a tachyon field, slowed by tachyon
  weapons, or had its antennas blacked out (Telemetry Leech, Signal Scrambler) saved its parts' modules switched off,
  permanently. They're now saved as they really are.
- A craft hit by tachyon weapons while already frozen by a Tachyon Bomb (or caught by two overlapping fields) could
  stay frozen for good. A craft is now held by one effect at a time.
- Tachyon slowing (Tachyon Gun, Chronos Rust-Dart) no longer locks a craft onto a straight line: it still falls,
  steers and burns, just slower.
- Craft frozen while moving fast (or in orbit) no longer drift away from the tachyon field.
- Cloaking Device: parts vanish one by one with the ripple again (on most craft, the part everything was attached to
  took the whole craft with it). A quick on-off, or flickering power, no longer leaves BDArmory's heat and radar stealth
  on for free.
- Freezes and slows no longer slowly break Waterfall plumes' animation (it compounded with every part).
- Alcubierre Micro-Hop Drive: BDArmory missiles chasing you now really lose their target (that part never worked).
- The Kraken and Blue Rinse wave and the force field's hit flashes now follow a moving craft instead of staying behind.
- Quantum Phase-Shift Missile: its lens no longer risks showing a stale image with Deferred or Scatterer.
- Faster: force-field, cloak and rust overlays are shared and built incrementally (losing a part no longer rebuilds
  them all; rusting a big craft no longer hitches); holograms draw a few merged meshes instead of every part mesh;
  sensors, seekers and projectile trails do far less work per frame.
- Smaller in memory: the near-black glow maps of the Warp and Antimatter Bombs and the Kraken's body textures are
  smaller; an unused sound is gone.

## 0.12.0

- **Antimatter Bomb**: its own model, replacing the borrowed placeholder. An enlarged FAB-250 (2.4 m, 0.6 m across) in
  black, with a tail ring and fins, and in the middle a protruding containment section in the style of Far Future
  Technologies' antimatter tanks: charcoal panel bands, crinkled bronze foil and four rails with instrument boxes.
  Purple circuit traces run fore and aft from a ring at each end of it, recessed in grooves. They glow faintly on the
  rail and pulse brighter once the bomb is dropped and armed. **Craft already carrying an Antimatter Bomb need it
  re-attached** (its size and attach point changed).

## 0.11.2

- **Kessler Swarm Pod**: splits 50 m from its target (was 500 m), so the dart cone is only a few metres wide when it
  arrives instead of 35 m, and fires 500 darts (was 100). If it's going to pass wider than 50 m, it splits at its
  closest approach instead of flying on. Only every fifth dart draws a trail, and stray darts vanish after 3 s, so
  the extra darts cost next to nothing.

## 0.11.1

- **Kraken Missile**: the glass dome is a darker red and less see-through, so it stands out; the flesh's glow is
  much stronger (brighter, wider veins with a soft halo, and a faint glow over the whole lump), easy to see from a
  distance, and stronger still once launched.

## 0.11.0

- **Kraken Missile**: its own model, replacing the borrowed placeholder. An enlarged Hellfire (2.2 m, 0.25 m across)
  in matte black with red bands, red fin tips and a red ring under a clear, faintly red glass nose dome. Inside the
  dome, a lump of red flesh on a bundle of wires ending in electrodes. It throbs with a slow heartbeat and its veins
  glow, faster and brighter once launched. **Craft already carrying a Kraken Missile need it re-attached** (its size
  and attach point changed).
- Every part's maker is now Bobrigh Weaponry Inc., and every quote in the descriptions is signed by Cave Kerman,
  director of science.

## 0.10.6

- **Cloaking Device**: fixed the darkened scene, white-outs and smearing (seen with Deferred and EVE). In flight, KSP
  hangs the flight camera under the craft's root part, and Deferred and EVE hang helpers on the camera; the cloak hid
  everything under the parts, those helpers included. It now leaves anything on a camera alone. The Phase-Shift
  Missile's vanishing act and the tachyon time-stop had the same blind spot and are fixed too.
- The cloak's log now lists only what it hides beyond the parts' own meshes (effects, interiors).

## 0.10.5

- Cloaking Device: logs every renderer it hides (in KSP.log, `[FFW] cloak hides ...`), to track down the rendering
  glitch some installs show while cloaked.

## 0.10.4

- **Cloaking Device**: fixed the darkened scene, white-outs and vanishing ground seen from most angles. The cloak hid
  the hull but left the cockpits' interiors (IVAs, which stock KSP and FreeIva draw in the flight view) and their
  invisible depth masks in place. With the hull gone, those masks blanked out the scene behind them and, with
  Deferred, upset the lighting. Interiors now vanish with their parts (unless you're looking from inside, in IVA).
- Cloaking Device: stopped an error repeating every frame after switching it (KSP's cached list of part renderers
  still held the cloak's removed overlays). Overlays now let KSP re-gather that list when they're removed.

## 0.10.3

- **Cloaking Device**, force field, rust, Kraken wave and holograms: the overlay shaders could produce invalid pixel
  values (NaN) on meshes without proper normals. With HDR post-processing (TUFX bloom, auto-exposure, anti-aliasing)
  one such pixel darkened, blew out or smeared the whole screen. The shaders now guard against it, and overlays skip
  meshes that have no normals. **Needs the rebuilt shader bundle.**
- Cloaking Device: a "Cloak outline" switch in its part window. Off, the parts still vanish as the ripple passes but
  no outline is drawn.

## 0.10.2

- **Cloaking Device**:
  - No more darkened ground, blinding flash or vanishing scenery when it switches on (seen with Deferred,
    Scatterer and other rendering mods). The cloak no longer copies the screen to bend the view behind the craft;
    what's left is the faint blue outline and the ripple. BDArmory's own cloak is also kept from turning the part
    materials see-through, since the craft is hidden anyway. **Needs the rebuilt shader bundle.**
  - Engine plumes (Waterfall and stock) and other effects vanish the moment it starts cloaking and come back only once
    it has fully uncloaked. They get no outline, so the outline no longer reaches far past where the plumes end.
- Force field, rust, Kraken wave and holograms: plumes and other effects no longer get the overlay or a hologram copy.

## 0.10.1

- **Warp Bomb** model, simpler and more in keeping with KSP:
  - Plain panels only: the busy patchwork panels are gone.
  - The small blocks and towers are gone. Instead, some of the larger panels stand slightly proud of the hull,
    exactly where the texture draws them.
  - The glowing ring is one clean, unbroken strip (no thin dark lines across it).

## 0.10.0

The first of the mod's own models.

- **Warp Bomb**: a new 1.25 m model replaces the borrowed placeholder: a sphere of grey plating in latitude bands,
  covered in blocks and towers, with a dark trench round its equator and a lug on top for the rail. The trench
  glows a pulsing blue once the bomb is dropped and armed. **Craft already carrying a Warp Bomb need it re-attached**
  (its attach point moved).

## 0.9.1

- **Hologram Generator**:
  - No longer switches itself on when the craft loads: only its button (or action group) projects the holograms.
  - No more flares and chaff: the part's dispensers are gone.
  - The holograms now look like the craft: its own colours, tinted a little blue, semi-transparent, with a blue rim,
    faint scanlines and the occasional glitch (needs the rebuilt shader bundle; without it, a plainer see-through copy).
  - They stay fully visible while the craft is cloaked.
- **Blue Rinse**: a solid electric-blue sphere instead of the gridded one, less see-through. It keeps spreading past
  the 1 km kill radius and fades out over about a second.
- **Quantum Phase-Shift Missile**: vanishes 100 m from the target (was 400 m) and reappears 0.5 s later (was 1.5 s).
- **Infinite electricity cheat**: the hologram generator, signal scrambler and micro-hop drive no longer refuse to
  work for lack of charge with it on. (Everything else already respected it.)

## 0.9.0

New parts from the updated design, and one extra.

- **Blue Rinse** (bomb): an electric-blue sphere spreads to 1 km and kills every Kerbal it reaches. No other damage.
- **Seismic Charge** (bomb): a flat electric-blue ring races out to 1 km, level with the ground, with a deep ringing
  "bwaaang". Everything it passes through takes heavy damage; anything above or below it is untouched.
- **Tracking sensors**: the Optical Tracking Camera, CommNet Signal Tracker and Consciousness Field Sensor. FFW
  missiles now need the matching sensor on the craft that fires them to lock on. The sensors show what they see in
  their part window, and the camera turns to follow the target.
- **Cloaking Device**: each part vanishes (or reappears) as the ripple passes over it, instead of the whole craft
  staying visible until the ripple ends. Needs the rebuilt shader bundle (Windows build) for the full effect.
- **Signal Scrambler**: your own interface glitches too: the altimeter, navball, staging list and toolbar jolt,
  stretch and flicker for a moment.
- **Long Range Nuclear Cruise Missile**: leaves a faint glowing trail.
- New descriptions for the Phase-Shift, Telemetry Leech, Micro-Hop Drive and Point-Defense Laser.

## 0.8.1

- Quantum Phase-Shift Missile: its trail vanishes with it, instead of staying behind and moving about while it's gone.

## 0.8.0

The countermeasures: every part from the design is now in. Needs Harmony (HarmonyKSP) for the force field and the
cloak's radar hiding.

- **Cloaking Device**:
  - Light ripples over the craft and it all but vanishes, plumes too, leaving a faint blue outline and a shimmer.
  - Fools FFW optical tracking, BDArmory's heat and visual detection (through BDArmory's own cloak), and
    anti-radiation missiles (no radar pings).
- **Force Field Generator**:
  - Blocks every kind of BDArmory damage, paid for in ElectricCharge in proportion to it.
  - A shimmer as it comes up, then an electric-blue outline over the hull, and blue flashes where hits land.
  - Tachyon weapons and the Quantum Phase-Shift Missile get through.
- **Hologram Generator**:
  - Six translucent, glitching copies of the craft fly in formation round it.
  - FFW optical seekers will likely chase one of them.
  - Flares and chaff come from the holograms for BDArmory's seekers.
- **Signal Scrambler**: radar and CommNet off for craft nearby, remote craft can't be controlled, and you're hidden
  from CommNet tracking. The screen glitches.
- **Alcubierre Micro-Hop Drive**: a 500 m jump along your way, with space imploding at both ends. It breaks every
  lock: FFW trackers, BDArmory radars and missiles.

## 0.7.1

- Kessler Swarm Pod: 100 darts instead of 20, in a tighter cone, aimed where the target will be when they arrive. Each
  dart goes through up to three parts (a third less damage each time) instead of stopping at the first.

## 0.7.0

- **Chronos Rust-Dart**:
  - Time on the craft it hits now runs at half speed for 10 s, like the Tachyon Bomb but slowed instead of stopped:
    its motion, sounds, plumes and animations. Then it speeds back up.
  - Rust creeps over the whole craft meanwhile, more of it than before.
  - A little less damage.
- **Tachyon Gun**:
  - Each hit slows time on the target by 10% for 2 s instead of taking 1 m/s. Hits while it's slowed extend that,
    and it eases back afterwards.
  - Each hit rusts the whole craft a little. Damage still goes only to the part hit.
- **Rust**: more opaque, with crisper patch edges.
- **Quantum Phase-Shift Missile**: stays gone for 1.5 s between vanishing and reappearing inside its target.
- **Kraken Missile**: even less blast (0.1 kg).
- **Kessler Swarm Pod**: splits 500 m from its target instead of 1.5 km.
- While a craft is slowed, it keeps the course it had when hit (like a craft frozen by the Tachyon Bomb).

## 0.6.0

Needs VFX Reconfigured 0.11.0 or newer. The mod now has its own shaders, built with Unity on Windows like VFX
Reconfigured's.

- **Tachyon Gun**:
  - Rust now shows, as patches that spread as it builds up (new rust shader). Each hit adds more than before.
  - Green sparkles where it hits.
  - Parts it destroys break apart instead of exploding, unless they hold a warhead or an exotic fuel like antimatter.
- **Quantum Phase-Shift Missile**: 400 m from its target it vanishes and reappears inside the hull, then goes off.
  Both ends show a flash of bent space with the colours torn apart (new phase lens shader).
- **Kraken Missile**: much less blast. Its red wave is now a thin layer of light crawling over the hit craft's own
  parts from where it struck (new contour wave shader).
- **Kessler Swarm Pod**: radar-guided instead of anti-radiation. Lock the target with your radar before firing.

## 0.5.0

Every weapon from the design is now in. Placeholder models as before.

- **Tracking systems**:
  - Optical: 20 km; ignores flares and chaff; fooled by cloaks.
  - CommNet: follows craft that have a CommNet link.
  - Consciousness: finds crewed craft within 5 km.
  - Missiles using them go for your KSP target, or the weapon manager's target in guard mode.
- **Missiles**: Long Range Nuclear Cruise Missile, Quantum Phase-Shift Missile, Kessler Swarm Pod, Telemetry Leech,
  Chronos Rust-Dart, Kraken Missile. Each has its own trail:
  - a flickering cyan trail (Phase-Shift);
  - orange dart streaks (Kessler);
  - a crackling cyan ion trail (Leech);
  - a razor-thin green trail (Chronos);
  - a long red trail (Kraken).
- **Tachyon Gun**: each hit slows the target by 1 m/s, damages it and rusts the part. Rust is saved with the craft.
- **Gravitolium Repulsor Beam**: pushes or pulls (switch in the part's window), with space bent along the beam.
- Tachyon-be-gone also protects against the Tachyon Gun and the Chronos Rust-Dart.

## 0.4.1

- Tachyon Bomb: the rising sweep plays while the bomb's pieces fly back together, ending as they snap into one,
  instead of as soon as time starts to return.
- Fire, smoke and flying wreckage inside the tachyon dome now stop with the rest (VFX Reconfigured 0.10.1).

## 0.4.0

Needs VFX Reconfigured 0.10.0 or newer (its shaders changed: rebuild it with Unity).

- **Tachyon Bomb**:
  - Time slows smoothly to a stop over about a second and speeds back up over two, instead of stopping and starting
    at once.
  - Everything on a caught craft slows and stops with it: sounds, engine plumes (stock particles and Waterfall),
    landing gear and other animations, kerbals.
  - Its part modules are switched off while time is stopped, so engines and converters use no fuel or power, and
    weapons and guidance wait.
  - BDArmory explosions inside the dome stop while time is stopped, damage included, and carry on afterwards. VFX
    Reconfigured's explosion visuals slow and stop with the field.
  - The bomb's own flash slows to a standstill in the middle, round its frozen pieces. Both play backwards as time
    returns.
  - The dome tints everything inside it green and has a crisp edge and a faint lattice, visible from inside (VFX
    Reconfigured's new tint sphere).
  - Freeze time can be set in the part's window, from 5 to 60 seconds.
- **Gravity and Warp Bombs**: the inward-sweeping rings keep a steady width.
- **Gauss Cannon and Turret**: the charge sound is loud from the first moment, rises in pitch more slowly and
  steadily, and crackles all the way through.

## 0.3.0

Needs VFX Reconfigured 0.9.0 or newer.

- **Tachyon Bomb**:
  - Goes off when it hits the ground, even dropped from a craft on the ground. It arms after 0.2 s instead of 1 s
    and 10 m. Before, it broke unarmed with no effect.
  - Does no damage: no stock explosion, and next to no charge.
  - Frozen craft and debris really stay still. They're held in place instead of having their speed reset each step,
    which let them drift down.
  - Kerbals on EVA can't move while frozen, and every kerbal's animations stop (EVA and in cockpits).
  - Green glints shimmer all through the dome, and more finely round the camera when it's inside.
- **Gravity Bomb**: no black hole, only a speck of a core, and gentler lensing. The closing blast is now a pulse: a
  ring of bent air and a pale shell racing outward, with a white flash, instead of a fireball.
- **Gravity and Warp Bombs**: air rushes in towards the centre, as wisps and rings of bent air sweeping inward (a
  shockwave played backwards).
- **Antimatter Bomb**: a pink flash and a much thinner cloud (VFX Reconfigured 0.9.0).
- **Smoother detonations**:
  - Field sounds are made when a bomb loads, not as it goes off.
  - The big flash lights are gone when VFX Reconfigured draws the flashes. A light hundreds of metres wide made
    everything around it draw again, which caused a hitch of up to a second as the bombs went off.

## 0.2.0

Five bombs and a countermeasure, on placeholder models. Needs VFX Reconfigured 0.8.0 or newer (its effects API draws
the lenses, flashes and weapon looks).

- **Gravity Bomb**: pulls everything within 300 m at 6 g for 3 s inside a shrinking lens, then a white flash and a
  250 kg TNT blast.
- **Warp Bomb**: a black hole for 10 s (VFX Reconfigured's gravitational lens, 1 km): 20 g pull within 1 km,
  everything within 250 m destroyed, with flashes and ripples as it forms and collapses.
- **Tachyon Bomb**: every craft within 500 m is frozen for 10 s inside a green sphere, then released at its own
  speed. The bomb shatters, hangs in its own field, reassembles and drops as a dud.
- **Antimatter Bomb** (500 Mt) and **Mushroom Bomb** (2 Mt, green flames and smoke).
- **Tachyon-be-gone**: immunity to tachyon weapons.
- Sounds made in code for the fields: a deep rumble for the gravity and warp fields, falling and rising sweeps for the
  tachyon field.
- The main-menu check also warns when VFX Reconfigured is older than 0.8.0.

## 0.1.1

- Gauss Cannon and Turret: the blue beam now starts at the muzzle. Before, it started tens of metres out, where the
  slug was by the first frame.
- Gauss Cannon and Turret: a new charge-up sound lasts the whole 2 s charge: a rising whine, a hum and crackles that
  build up to the shot. The old clip was only half a second long.

## 0.1.0

First version: the five simplest weapons, on placeholder models.

- **Antimatter-ial Rifle**: antimatter rounds (about 3 kg TNT each) with a pink impact flash. Fed from its own
  containment trap and from any antimatter on the craft.
- **Neutron Gun**: thin blue pulse beam; each pulse explodes with a bright flash.
- **Gauss Cannon** and **Gauss Cannon Turret**: 2 s charge with sparks, a penetrating slug, and a fading blue beam.
- **Point-Defense Laser Array**: missile and bomb defence with magenta heat pulses, out to 2.5 km.
- **Antimatter Containment Trap**: 0.2 units of antimatter. Containment needs power, or the antimatter annihilates.
- Works with BDArmory Lite and BDArmory. Warns at the main menu if BDArmory, VFX Reconfigured, Physics Range
  Extender or ModuleManager is missing.
