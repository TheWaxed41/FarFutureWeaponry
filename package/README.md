# Far Future Weaponry

Experimental weapons for Kerbal Space Program 1.12, built on BDArmory. Works with **BDArmory Lite** and **BDArmory**.

85 parts: guns and turrets, a modular superlaser, bombs, minefields, drone swarms, an adjustable missile tube, missiles, countermeasures and tracking sensors. Almost every part has its own model;
the XBM-1 Bio-Organic Missile is North Kerbin Dynamics' Exocet in living flesh.

## Mods

### Required

- Kerbal Space Program 1.12.x, best on Windows with DirectX 11 (FFW's shaders are built for it; elsewhere its effects are plainer)
- [BDArmory Lite](https://github.com/TheWaxed41/BDArmoryLite) 2.4.0 or newer, **or** [BDArmory Plus](https://github.com/BrettRyland/BDArmory) 1.13.1: one of them, not both. (BDArmory Extended and North Kerbin
  Dynamics aren't needed: what FFW borrows from them is included. With BDArmory Lite, its parts that overlap with FFW's are hidden.)
- [VFX Reconfigured](https://github.com/TheWaxed41/VFX-Reconfigured) 1.1.0 or newer, with Volumetric Explosion FX and Volumetric Ground FX (which it requires)
- [Physics Range Extender](https://github.com/jrodrigv/PhysicsRangeExtender)
- [Harmony](https://github.com/KSPModdingLibs/HarmonyKSP) (HarmonyKSP): without it planets can't be destroyed, and the force field, the cloak's radar hiding and CommNet blackouts don't work
- ModuleManager

### Optional (FFW uses them, or fits itself to them, if they're there)

- **BDNukes**: draws the nuclear explosions, with fallout and radiation (below)
- **Far Future Technologies**: its antimatter tanks feed the Antimatter-ial Rifle
- **Blueshift**: its Graviolium tanks feed the Graviolium beams and the flux dampeners
- **SystemHeat**: the superlaser's generators heat its loops
- **Outer Planets Mod** and **Minor Planets Expansion** (with Kopernicus): their planets and moons can be destroyed too
- **Environmental Visual Enhancements** (and the volumetric clouds), **Scatterer**, **Parallax Continued**, **Realistic Volumetric Aurorae**, **Kerbal Konstructs**: their
  clouds, air, ground, aurorae and bases go with a destroyed planet, and come back with it
- **TexturesUnlimited**: mirrors on the Mirrorball minefield
- **VAB Organizer**: FFW's parts sorted into its categories

Played with, with nothing special needed: Deferred, TUFX, Firefly, Waterfall, TweakScale, KJR Next.

### Likely incompatible

Mods that move, resize or replace the stock planets: everything else in FFW should work, but the planets they change **can't be destroyed** (the main menu says so).

- **Real Solar System**, **RP-1** and Realism Overhaul, **KSRSS**, **Sol**, **Real Worlds**: another solar system
- **JNSQ**, **Galileo's Planet Pack**, **Beyond Home**: other planets, or the stock ones changed
- Rescales (**Sigma Dimensions** and packs using it, such as 2.5x)
- **Principia**: moves the planets by its own physics, so none can be destroyed. The weapons are untested with it
- **Luna Multiplayer**: none can be destroyed (the other players' games wouldn't know). The weapons are untested with it
- The original BDArmory and BDArmory Continued before 1.12: too old

[BDNukes](https://github.com/CRsquared64/BDNukes). With it installed, it draws the nuclear explosions, with its own radiation (fallout, radiation belts and fronts, alerts). FFW's coloured blasts (antimatter's violet, the Mushroom Bomb's green) are drawn over Volumetric Explosion FX's blast by VFX Reconfigured in air, and by BDNukes in space. The PA-35 Stone Burner counts as a 5 Mt burst for BDNukes' radiation, with fallout from the ground under its column, without BDNukes' mushroom cloud.

## Parts

All of them are in the Utility category and in BDArmory's own part filter.

| Part | What it does |
|---|---|
| **BW-82 Antimatter-ial Rifle** | 5-round magazine of antimatter rounds. Each one annihilates on impact with about 3 kg of TNT's force and a bright pink flash. Fed from its own small containment trap (about 28 rounds) and from any antimatter on the craft. 25 EC per shot. |
| **NPB-30 Neutral Particle Beam Gun** | Thin electric-blue pulse beam. Every pulse sets off a small explosion with a bright flash where it lands. 200 EC/s while firing. |
| **RG-90 Twin-Rail Gauss Cannon** | Fires at once, then needs 10 s to recover: a 6 kg slug at 4.5 km/s that punches through several parts. No splash. Leaves a blue beam in the air that slowly fades. Each shot uses a Gauss slug (5 carried) and 300 EC. |
| **RG-90T Gyro-Mount Gauss Turret** | The same gun on a fast 360° turret (10 slugs carried). |
| **BW-50 Point-Defense Laser Array** | Shoots down incoming missiles and bombs within 2.5 km with 20 steady magenta heat beams. It also engages craft when nothing is incoming. 160 EC/s while firing. |
| **GT-8 Graviolium Tractor Beam** | Turret. Pulls everything in its thin cone (out to 250 m) in and holds it 5 m in front of the muzzle. No damage, muzzle flash or hit sparks; 0.01 Graviolium and 80 ElectricCharge a second while it fires (0.5 Graviolium carried). |
| **THEL-5 High-Energy Laser** | Slow, heavy turret with a huge continuous orange beam out to 5 km (a white-hot core in a wide, flickering glow, twisting strands round it and a blaze at each end): extremely high damage, next to no splash, and the craft it burns slowly heats up all over. Heavy ElectricCharge draw. |
| **BW-82M Antimatter Containment Trap** | Holds 0.2 units of antimatter (about 570 rifle rounds). |
| **TC-12 Tachyon Stasis Cell** | Holds 600 pulses of tachyons for the TPR-10, in a field that needs 1 EC/s; without power they leak away (nothing explodes). |
| **TC-13 Anti-Tachyon Stasis Cell** | The same in magenta: 600 anti-tachyons, which run backwards through time, for 2 EC/s. |
| **GV-5 Graviolium Containment Flask** | Holds 5 Graviolium for the BW-7 and GT-8 beams (about 500 s of fire). Blueshift's Graviolium tanks feed them too. |
| **RG-90S Gauss Slug Magazine** | Holds 40 slugs for the RG-90 and RG-90T. |
| **EX-13S Tungsten Shot Box** (Bobleft) | Holds 60 Tungsten Shot Shells for the EX-13 Eviscerator. |

| **TPR-10 Tachyon Pulse Rifle** | Rapid thin green pulses. Each hit speeds up time on the target by 20% for 1 second (more hits keep it going), rusts the whole craft a little and damages the part it hits, with a burst of green sparkles. Rust spreads in patches and is saved with the craft. Parts it destroys break apart rather than explode (unless they hold something like antimatter). No effect on craft with an active Tachyon-B-Gone. Each pulse uses a unit of Tachyons (40 carried, kept in stasis at 0.5 EC/s) and 5 EC. |
| **BW-7 Graviolium Repulsor Beam** | A dark violet beam of bent space that pushes (or pulls: switch it in the part's window) whatever it holds, hard. Barely any damage. 0.01 Graviolium and 125 EC a second while it fires (0.5 Graviolium carried). |
| **CE-96 Shieldbreaker** (Bobleft) | Blue laser bolts at 600 rounds a minute, 6 EC each, that barely scratch a hull. A bolt that hits a craft behind a force field knocks the field out for 15 s and sets off a blast there (penetration level 4). Overheats after about 10 s of continuous fire, then needs about 10 s to cool; its heat sinks glow hotter as it heats up. |
| **EX-13 Eviscerator** (Bobleft) | A long-range magnetic shotgun: 50 tungsten pellets in a tight cone, once a second, with electricity crackling over its coils. Each shot uses a Tungsten Shot Shell (40 carried; EX-13S boxes carry more) and 150 EC. |
| **PLAS-45 Plasma Cannon** (Bobleft) | Turret. A slow, glowing ball of blue, white and violet plasma that bursts on impact in a smokeless plasma blast (40 kg), every 3 s. 400 EC per shot. |

The guns' looks (their glows come up while they fire):
- **BW-82 Antimatter-ial Rifle**: a caged antimatter cell (after Far Future Technologies' antimatter tanks: a dark tank in a braced silver cage, foil patches, a magenta window band and status lights, lit while it holds any antimatter and flickering if its power fails) behind a chunky breech, and a long barrel through four accelerator collars that flash with each shot, ending in a muzzle brake; a scope on top. The **Containment Trap** is the same cell, a little bigger, on a cradle.
- **NPB-30 Neutral Particle Beam Gun**: a linac gun in clinical white: an electron-gun housing, a klystron feeding a waveguide, and a stack of ten accelerating cavities whose windows and beam port glow blue.
- **RG-90 Twin-Rail Gauss Cannon**: a breech with a bank of navy capacitor cans and copper bus bars, and two copper rails in windowed covers whose gap flashes blue on each shot; bare, or in a faceted fairing (part variants). The **turret** is the same cannon in a pair of gyro rings on an armoured base.
- **BW-50 Point-Defense Laser Array**: a box of 20 magenta emitters (5 x 4), taped together, on a swivel and hinge, with 20 steady beams.
- **GT-8 Graviolium Tractor Beam**: a faceted emitter dish (a ribbed bowl of pale emitter panels, a yellow paneled back) on a
  safety-yellow I-beam yoke with drive motors, on a vented turntable; three coil-collared prongs hold a pale blue lens.
- **THEL-5 High-Energy Laser**: after the Exodus laser on Star Citizen's Idris-K: a long stepped charcoal housing on side trunnions, with glowing orange capacitor slots, vents and emitter.
- **TPR-10 Tachyon Pulse Rifle**: a chronometer rifle: a long octagonal gunmetal shroud with brass bands and rails, green emitter slots and a green crystal at the muzzle, and a chronometer dial on the receiver whose hands race while it fires.
- **BW-7 Graviolium Repulsor Beam**: a tiny black hole in a faceted containment cage with field coils, a receiver with capacitor cans behind it, and a pair of segmented, collared horns in front.
- **CE-96 Shieldbreaker** (Bobleft): a pulsed-laser stage: a capacitor bank, a block of wrap-around radiator fins that glow orange-red as it heats, a receiver with louvred vents, and a lean barrel through five blue focusing stages to a blue lens.
- **EX-13 Eviscerator** (Bobleft): a coil shotgun: a breech and shell magazine with copper shell bases in its windows, capacitor racks on both sides feeding a copper bus spine, five chunky coil bands with blue-white glowing grooves (sparks jump between them as it fires), and a flared rectangular muzzle horn.
- **PLAS-45 Plasma Cannon** (Bobleft): a futuristic old cannon: a long armoured gun with six ribbed copper coils angled back from its top, a coolant pipe and a ribbed bronze muzzle cone, all glowing violet at the tips, carried on side trunnions between two tall cheek plates on a turntable.

### Missiles

FFW's optical tracking goes for your KSP target (right-click a craft, Set as Target), or the weapon manager's target in guard mode. CommNet and consciousness tracking ignore the KSP target: you pick their target in the sensor's own view, opened from the weapon manager's **Modules** tab (where radars and cameras are); in guard mode the AI picks.
- **CommNet Signal Map**: a top-down signal heatmap, your heading up and your craft in the middle, out to a range you set (1 to 500 km). Every craft on the CommNet glows red, with a small marker and its height above or below you; click the marker to pick it. Once picked, the lock follows it at any distance.
- **Consciousness Readout**: one EEG-like trace across the sensor's 120° field of view (straight up out of the jar), left to right. It always flickers; at the bearing of a crewed craft it gets much busier. Click there to pick that craft. Your own craft doesn't show. A Kerbal on EVA reads as a huge spike, and a Kerbal who bails out of the craft you've locked takes the lock (and the missiles already after it).

 Flares, chaff and jamming don't fool them. **A missile can only lock on if the craft firing it carries the matching tracking sensor** (see Sensors below); otherwise it flies off unguided and says so on screen. The weapon manager lists them as "Unguided" because BDArmory doesn't know these trackers.

| Missile | Tracking | What it does |
|---|---|---|
| **AGM-187 Pluto Nuclear Ramjet Missile** | GPS | Flies low at about Mach 2.5 (850 m/s) to a GPS target up to 1,000 km away on a nuclear ramjet (works only in air), then 1 megaton. Launched by three boosters that fall away; its ramjet nozzle glows red-hot and leaves a faint glowing trail. |
| **AIM-9Q Ghost Phase-Shift Missile** | Optical (20 km; fooled by cloaks) | 100 m out it vanishes in a flash of bent, colour-torn space; 0.5 s later it reappears inside the target's hull and goes off there. |
| **PT-5 Photon Torpedo** (Bobleft) | Optical (20 km; fooled by cloaks) | A space torpedo with small thrusters instead of fins (it steers in a vacuum). A 5 kt antimatter warhead and a blinding violet flash. Within 3 km: a 10 s EMP (antennas, radars and controls out, crewed craft too) and optical tracking blinded for 30 s (into, out of or through the zone). A radiation cloud 1.5 km across lingers for a minute, killing crews and heating parts. Fits the LT-12 tube. Penetration level 4. |
| **BW-500 Kessler Swarm Pod** | Radar (lock the target first) | 50 m out (or at its closest pass) it splits into 500 hypervelocity darts aimed where the target will be; each goes through up to three parts and shreds solar panels, radiators, wings and engines. |
| **BW-88 Telemetry Leech Missile** | CommNet (craft with a CommNet link) | An explosion, then 30 s without antennas and 2000 ElectricCharge drained. |
| **AIM-50C Chronos Missile** | Optical | Little damage; time on the craft it hits runs twice as fast for 5 s, so it flies at double its speed, while rust creeps over the whole craft; then it settles back. |
| **KBW-1 Thor Kinetic Bombardment Rod** | GPS | Drop it from orbit or a high, fast trajectory: no drag, small thrusters steer it onto the target. It hits like 1000 t: about 12 kt at 10 km/s, growing with the square of its speed relative to what it hits. Under 200 m/s no blast: it buries itself as a dud. Can't be armed or set off by hand. |
| **KBW-1B Thor Boosted Kinetic Rod** | GPS | The same, with caged, foil-wrapped antimatter boosters (after Far Future Technologies' antimatter tanks) burning at release (3000 m/s² for 5 s, 15 km/s) aimed at the target (with no GPS target it flies perfectly straight along the way it was pointing). The plumes wreck anything 50 m behind it; destroyed before they're spent, it makes a small antimatter blast. |
| **ASM-135K ASAT Missile** | CommNet | A direct-ascent anti-satellite missile, 1 m across and about 7.6 m tall. Fire it from the ground or a ship at a satellite up to about 300 km up: its big booster puts it on a path that crosses the satellite's orbit just as the satellite gets there, the fairing splits off, and the kill vehicle's thrusters on every side make the last corrections. It hits to kill (closing at several km/s); a near miss within 5 m sets off a small fragmentation charge. It follows the target's orbit even beyond physics range, and keeps itself and the target loaded out to 450 km while it flies. Needs a CommNet Signal Tracker aboard. |
| **BW-13 K.R.A.K.E.N. Missile** | Consciousness | A "glitched" black and red Maverick whose sections jerk about violently and whose red and cyan ghosts jump round it (more once fired). No real blast: the craft it hits wears the missile's red and cyan ghosts, 3 s of every part of the craft jerking and spinning about (nothing breaks meanwhile), then a fifth of its parts fly off and the rest snap to new angles and places, worst near the hit, and are joined fast in their new shape (autostruts and joint-reinforcement mods included). |
| **XBM-1 Bio-Organic Missile** | Consciousness | An Exocet-style missile in living flesh, with fleshy bulges and blinking eyes on its skin and ten long tendrils trailing off it that hang and sway on the rail and stream back and writhe once it's fired. No real blast: it breaks only small parts at the hit (antennas, solar panels, small control surfaces). A red wave, then a thin, nearly clear film of veined slime creeps over the hull from the hit, and lumps, cords, tentacles and a few blinking eyes (they watch the camera) grow over the craft it hits, spreading from the hit over 20 s and staying; the tentacles stream out in the wind and under acceleration. From the middle of the craft a few giant tendrils (half again as long as the craft is wide) reach out, writhe, coil, lash and swallow. Some extra drag, choked engines, seized control surfaces and leaking tanks. Each Kerbal aboard may be taken over (25% by default: Settings → Difficulty Options → Far Future Weaponry); if a possessed Kerbal sits in the part the craft is flown from, the flesh takes the controls and flies it into the nearest water (the sea; the poles of Duna, Vall, Eeloo and Minmus; elsewhere the ground), unless a probe core aboard (or a command part with healthy crew) can take over, which it then does. Possessed Kerbals look it, in their portrait, IVA and on EVA, and you can't look through their eyes in IVA. |
| **BW-16 Anti-Personnel Missile** | Consciousness (crewed craft within 5 km) | Next to no blast; every Kerbal aboard the craft it hits dies, as a thin red wave crawls over its hull. A lump of living flesh throbs in its glass nose. |

### Bombs

Drop them like any BDArmory bomb.

| Bomb | What it does |
|---|---|
| **Mk 0 Gravitic Bomb** | A collapsing bubble of bent space pulls everything within 300 m towards it at 6 g for 3 s, with air rushing in. Then a white flash and a pulse (a 250 kg TNT blast) hit whatever it gathered. |
| **BW-1000 Warp Bomb** | A black hole for 10 s, with air rushing in. Everything within 1 km is pulled in at 20 g, and anything that gets within 250 m is destroyed. Its trench glows blue once it's dropped and armed. |
| **Mk 5 Tachyon Void Bomb** | A green dome (everything inside tinted green) stops time for every craft within 500 m, yours included. They slow to a stop: their engines, plumes, sounds, landing gear and kerbals all freeze, and nothing burns fuel. Explosions, bullets, rockets, darts and other bombs' effects inside stop too, and a frozen craft takes no damage until time runs again. Set how long it lasts in the part's window, from 5 to 60 s. Then time speeds back up, and each craft carries on as it was. It works by annihilating tachyons with anti-tachyons, one of each per second: it carries 60 of both, in the two tubes on its side, and does nothing without both. The bomb's flash and pieces hang frozen in the middle, play backwards at the end, and the bomb drops as a harmless dud. No damage. |
| **"Mirror Image" Pair-Annihilation Bomb** | About 500 megatons, drawn as an antimatter blast. Anything loaded within about 40 km is destroyed. Its purple circuit traces glow faintly, brighter once armed. |
| **SB-3 Blue Rinse Solinium Bomb** | A solid electric-blue sphere spreads out to 1 km. Every Kerbal inside it dies, aboard a craft or on EVA, under a blue wave over the hull; it then carries on spreading and fades away. Nothing else is harmed. |
| **BW-12 Seismic Charge** | A beat of silence, a deep ringing "bwaaang", and a flat electric-blue ring races out to 1 km, level with the ground. Every part it passes through (within 6 m of its plane) takes 4000 damage; buildings in its path come down. Anything above or below it is untouched. |
| **PA-35 Stone Burner** (Bobleft) | A big grey box. On release its top and bottom doors slide open on a glowing blue light inside a spinning gyroscope and, if switched on in the part's window, a drogue chute slows it to about 35 m/s. It goes off at its set height above the ground (0-20 km; 0: on impact), or 10 s after a manual Detonate (part window or action group; works on the carrier too, with a beeping countdown). A blinding sphere of electric-blue light 1.5 km in radius, with a fainter 3 km glow that lingers after it, and a column of light 250 m in radius reaching 50 km up and 50 km down, tapering and fading towards its ends. The column holds for 25 s and fades by 45 s, the flash just outlasts it, and the halo lingers about 15 s more; looking towards the blast brightens your view (less with distance, none beyond 20 km). Set to go off at a height or on its timer, nothing breaks it once released (not the craft that dropped it, the ground, its chute, heat or pressure). everything inside the column (and within 750 m of the blast) is destroyed, buildings included, and every Kerbal within 2 km dies. With VFX Reconfigured 0.15.0 or later the flash, glow and column are drawn in 3D. Penetration level 5. |
| **Mushroom Bomb** | About 2 megatons, with a green flash and a dark green mushroom cloud with green fire pulsing in its stem and cap, and lightning. It leaves a dark cloud at the height of the weather's clouds that spreads out to about 100 km, rumbling with thunder, and stays for three days, letting little light through and tinting what does get through green (with VFX Reconfigured 1.3). Danger radius about 9 km. |

### LT-12 Adjustable Missile Tube (Bobleft)

A launch tube for any BDArmory missile or torpedo, built to the size you set in the editor: bore radius 0.1-5 m,
length 0.5-30 m, round or square, with a plain, ribbed, armoured or canister body and a hinged lid, sliding shutter,
iris or blow-out cap. Attach a missile to the tube (anywhere on it) and it's seated in the bore, nose out; the tube's
menu says whether it fits, and "Fit tube to missile" sizes the tube for it. "Open hatch" previews the hatch in the
editor. Firing the missile (from the weapon manager or the missile's own menu) opens the hatch first, then the tube
pushes the missile out at the eject speed (2-30 m/s) with its engine off, and it lights the ignition delay (0-3 s)
after clearing the mouth. The hatch closes again behind it; a blow-out cap is blown off and stays gone. Mass and cost
follow the tube's size and body.

### Drone swarms (Bobleft)

Pods of seeker drones, fired like a gun through the weapon manager (the AI fires them in any direction: they don't need
the craft pointed at the target). Each shot launches the next drone: it pops out of its tube with a small flash,
unfolds its rotors and chases the target (optical tracking: they can't follow a cloaked craft), leading it, and beeping
faster as it closes. It explodes near the target craft, on hitting the ground, or after 5 minutes. A drone whose target
is lost goes for the nearest other craft it can see (an enemy team first). Drones can be shot down, and nearby
explosions destroy them. Refill a pod's drones like any resource.

| Pod | What it does |
|---|---|
| **G-50 Drone Swarm (Optical)** | 25 small drones, up to 150 m/s, each exploding (1.5 kg) within 5 m of the target. Penetration level 3. |
| **G-60 Heavy Drone Swarm (Optical)** | 10 heavy drones, up to 125 m/s, each exploding (7.5 kg, five times a G-50's) within 15 m of the target. Penetration level 5. |

### Minefields (Bobleft)

They mount by their engine nozzle. Fire one like a bomb, through the weapon manager: its blue jet lights at once,
pushes it off its mount and turns it upright, and it climbs straight up, whatever the launching craft's attitude, to
its hover height (set in the part's window before launch: 100-3000 m above the launch point). There it holds, spins up
and throws out the 100 mines that make up its skin; they brake to a stop anywhere from 20 to 100 m out and hold their
place. Every mine is destroyed by gunfire or by an explosion near it, and if the core is destroyed the mines fall. They
hit every craft, yours included.

| Minefield | What it does |
|---|---|
| **MD-81 Aerial Minefield** | A mine goes off (3 kg) when any craft comes within 5 m of it. Each mine carries a faint shimmer, and the core glows dim blue while it hovers. Penetration level 4. |
| **MD-83-L Mirrorball** | The mines turn their mirrored faces to the core. Once the core has stopped spinning, it fires a thin blue laser from each mine's empty socket. Each beam bounces from its mine to the nearest one and on to a third, stopping at the first part in its way (cut off there with a shower of sparks, and the bounces after it go dark until it's clear) and doing 40 hitpoints a second to it. The mines don't explode. The mines are true mirrors, reflecting craft, the ground and the other mines (FFW renders the reflections itself; TexturesUnlimited isn't needed). Penetration level 3. |

### Countermeasures

| Part | What it does |
|---|---|
| **Tachyon-B-Gone** | A grey canister round a green coil that glows while it's on. While it's on, the craft is immune to tachyon weapons (Mk 5 Tachyon Void Bomb, TPR-10 Tachyon Pulse Rifle, AIM-50C Chronos). |
| **BW-1 Cloaking Device** | An inline 1.25 m part (it also fits on a surface): white ribs round a graphite core with cyan light strips; its strips glow and its inner spinners turn, brighter and faster while it's on. Light ripples over the craft and each part vanishes as the ripple reaches it; engine plumes vanish at once. A faint blue outline is all that's left. Fools optical, infrared and anti-radiation tracking. 10 EC/s. |
| **DS-20 Deflector Shield Projector** | A ribbed grey generator (after the old radial repulsorlift) with a bowl of glowing blue field liquid and a turning crystal. A shimmer spreading out from it over the hull with a faint hexagonal grid behind it, then a steady electric-blue outline. Blocks incoming damage, each hit flashing blue, paid for in ElectricCharge (2 EC per point of damage). Collapses when the charge runs out. Tachyon weapons and phase-shifted missiles get through. |
| **ALE-60 Holographic Decoy Projector** | Press its button: six glitchy, semi-transparent copies of the craft (its own colours, tinted a little blue) fly round it for 30 s. Optical tracking likely follows one of them. They stay visible while you're cloaked. 1500 EC, 60 s recharge. |
| **BW-99 Signal Scrambler** | Craft within 5 km lose radar and CommNet for 20 s, and remotely flown ones can't be controlled. Hides you from CommNet tracking. Your screen and interface glitch. 2000 EC, 60 s recharge. |
| **BW-15 CommNet Manager** | Shows the craft's CommNet link and its strength, and switches CommNet on and off (PAW or action group). Off, the craft drops off CommNet: it can't be CommNet-tracked, transmit science, or be flown without Kerbals aboard. |
| **BW-14 Alcubierre Micro-Hop Drive** | A twelve-sided gravimetric generator (after Blueshift's) with electric-blue coil bays and a warp ring that spins up as it charges. Jumps the craft 500 m along its way, with space imploding where it left and arrived, and breaks every lock on it. 5000 EC, 45 s recharge. |

### Sensors

FFW's missiles need a matching sensor on the craft that fires them. Each sensor follows your target and shows in its part window whether it can see it, and how far away it is. They draw 0.5 EC/s; without power they can't lock. Everything in the mod that uses ElectricCharge works with the infinite electricity cheat on.

| Part | What it does |
|---|---|
| **BW-41 Optical Tracking Camera** | For optically tracked missiles (AIM-9Q Ghost, AIM-50C Chronos). Sees the target out to 20 km unless it's cloaked. A grey sensor ball (after the MTS-B) that turns to follow it, with a full-colour camera view in the weapon manager's modules: it follows your target and marks it in red, and locks GPS coordinates when there's no target, like BDArmory's targeting pod. |
| **BW-77 CommNet Signal Tracker** | For CommNet-tracked missiles (BW-88 Telemetry Leech, ASM-135K ASAT). Follows any target with a CommNet link; pick it on the CommNet Signal Map (weapon manager, Modules tab). A rugged field radio whose little Yagi turns to point at the target. |
| **PSY-2 Psionic Target Sensor** | For consciousness-tracked missiles (BW-16 Anti-Personnel, BW-13 K.R.A.K.E.N., XBM-1 Bio-Organic). Finds crewed craft within 5 km; pick one on the Consciousness Readout (weapon manager, Modules tab), which looks out straight up from the jar. A red brain in a jar of bubbling green fluid, its tendrils over the jar's floor, that pulses slowly, brighter while it tracks. |
| **KH-11K Orbital Reconnaissance Camera** | Not a tracking sensor: a long-range targeting camera for looking down from orbit. A big telescope on a turret yoke, with a full-colour camera view in the weapon manager's modules like BDArmory's targeting pod, but it sees and locks GPS points on the ground up to 500 km away (beyond where the terrain has colliders), zooms to 0.02°, and renders a sharper picture (twice BDArmory's camera resolution, antialiased). |

### Other

| Part | What it does |
|---|---|
| **B.U.T.T.O.N.** | A big red button on a hazard-striped box, under a flipped-open glass cover; it glows through the countdown and flashes with each beep. Self-destruct. Press it (PAW, action group, or a Kerbal on EVA): a 5-second countdown beeps faster and faster and flashes in a box next to the Kerbal portraits (it can be cancelled), then small, sharp firecracker bangs spread from the button through every part of the ship. Shooting it starts the countdown; shooting it to pieces means nothing can stop it. |

## Superlaser (first stage)

A superlaser built from parts, 3.75 m across, stacked along its beam. Its parts have their own section in the part
list, **Starkiller** (with VAB Organizer). This first stage is **one tributary beam**:
a generator, coils and a crystal that build up its power, a shaft that carries it, and a targeting array that aims
it. Arrays of tributaries, combined by a focusing lens into one beam, come next; then a beam big enough to destroy
planets.

Planets another mod has resized, renamed, given another surface or removed can't be destroyed, and a warning at the main menu names them. None
can be with Principia or Luna Multiplayer.

| Part | What it does | Without it |
|---|---|---|
| **TB-1 Tributary Beam Generator** | Makes the beam (20,000 base power) and fires it out of its top end, through whatever is stacked there. Four power sockets on its sides take conduits (each has a node; one in symmetry fills all four). | No beam. |
| **TB-C Beam Capacitor Bank** | Holds 1000 Beam Charge (100 EC each, 100,000 EC full). How much it starts with is a slider in the editor (none, unless you set it). It's charged from ElectricCharge (up to 500 Beam Charge, 50,000 EC, a second; as fast as the ship's ElectricCharge allows, always leaving 10 seconds' worth to contain any accumulators). With KSP's Infinite Electricity cheat on, firing doesn't drain it. The beam draws on it while it fires. Up to 8 radial ports for conduits, evenly spaced (set how many in the editor; each has a node, and a conduit put on one in symmetry goes on all of them). Banks stacked on a linked bank are linked too. | It won't fire. |
| **TB-P Beam Power Conduit** | Links capacitor banks to the generator, end to end (banks attached to a linked bank count too). Bends 0–90° at its knuckle in 5° steps (set in the editor); its top node, and whatever is on it, bends with it, and so do its symmetry counterparts. A free end sitting against another conduit's end, a port or a socket links there too, held on like a docked port: run as many conduits between a bank and a generator as you like. | The banks overload and explode when the generator fires. |
| **TB-PY Power Conduit Merger** | Joins two power conduits into one. | |
| **TB-F Primary Focusing Coil** | Stacked on the generator's mouth, one after another (each within a metre of the last). The first raises the base power x3; three more add a little each: x3.5 with two, x3.93 with three, x4.29 with four. Any more add nothing. | The beam sprays out of the generator in a wide cone that burns everything in front of it. |
| **TB-D Gravitational Flux Dampener** | Surface-mounted. Each handles 50,000 beam power, burning 0.05 Graviolium a second while a beam is on (holds 10; Graviolium tanks feed it). Its rings spin while it works, round a tiny blue black hole (bending the light round it with VFX Reconfigured). | Too few: the ship (and your view) shakes, harder the more are missing, the air warps faintly round the beam's parts (with VFX Reconfigured) and small parts break off. None: the ship shakes hard and is torn apart. |
| **TB-D5 Heavy Gravitational Flux Dampener** | A TB-D for the strongest beams: handles 5,000,000 beam power, burning 1 Graviolium a second (holds 200). Counts together with TB-Ds. | As the TB-D. |
| **TB-A Amplification Chamber** | Holds an amplification crystal on its centre node. The crystal colours the whole superlaser: its glowing strips are pale grey until a crystal is in a chamber. | Unamplified. |
| **Amplification Crystal** | Placed on an amplification chamber's centre node, it multiplies the beam's power x4 and turns it green. Putting out over 345,000 power (four focusing coils give 343,000) wears it down: 1000 HP, losing 1 HP a second per 250 power over; it keeps amplifying until it shatters at 0 (the damage stays; its part window shows its HP). | Unamplified (anywhere but a chamber's centre node it does nothing). |
| **Blue Amplification Crystal** | x2, up to 2,000,000 power, 5000 HP. A clean, steady blue beam with no colour fringes. | As above. |
| **Red Amplification Crystal** | x6, up to 600,000 power, 1000 HP. A slightly wider, more violent red beam. | As above. |
| **Cracked Amplification Crystal** | x10 to x20, changing all the time, up to 1,000,000 power, 500 HP. A very violent, burning orange beam that shakes the view hard. It explodes when it breaks: hold it back with a power modulator before its chamber. | As above. |
| **TB-G Beam Guide Coil** | Turns the beam onto its own axis, up to 45° a coil (anything under 46°), if the beam passes within a third of its opening of its middle, anywhere after the first focusing coil. The beam leans up to 15° to go through the middle of the next guide coil ahead, so a tilted coil can sit a little off the line. It needn't sit on the beam's line of parts: attach it anywhere by its side pad, placed and tilted where the beam passes. Chain them to bend the beam round corners, and to bridge open air: the beam needs a part every 8 m. | The beam goes straight on and burns through whatever is in its way. Over more than 8 m of open air with no part, it sprays out in a wide, destructive cone. |
| **TB-L Beam Reflector** | A mirror that turns a beam at any angle, sharper than a guide coil can, and beams too strong for one (5,000,000 power or more go straight on through a guide coil). Over 500,000 power it heats up, 25 kW per 1000 power over, sent out of the thermal port on its back; it melts at 2000 MJ. A beam over 10,000,000 power destroys it at once. | A beam that meets it square on goes straight back and destroys what it came from, in a blast as big as its power. |
| **TB-B Beam Accumulator** | A beam into its base is stored as power x seconds, with no limit. Set its output (up to 50,000,000 power) and switch it on, in its menu or with the firing console's one switch for all the ship's accumulators (it shows what they hold and their output together, and how long the first to run out lasts): it fires a beam of that power out of its top until it's empty. Containing it takes 100 EC a second per million power-seconds held. | Out of charge for 3 seconds, or destroyed, it explodes with everything it holds. Within 1 km of a body's ground (under 10 km on Jool), holding 5 seconds of a beam that could destroy it, it destroys the planet. |
| **TB-Y Beam Splitter** | Splits the beam into two of half its power each, out of its two arms 45° either side (the beam must come squarely into its base, after the first focusing coil). Each beam then goes on by itself, through its own guide coils, shafts, crystal and targeting array; a guide coil tilted 45° turns one straight again. A splitter on a split beam splits it again (up to four times down one line). All the beams fire together; the dampeners, charge and heat go by their power together. | One beam. |
| **TB-Z Beam Merger** | A splitter turned round: beams that come squarely into its two arms (45° either side of its axis) leave its top as one beam, their power added and their colours blended. The two halves of a split beam, or beams from two different generators; one beam alone goes through at its own power. The generators still each need their own charge and dampeners for their own beam. | — |
| **TB-S Tributary Beam Shaft** | A 4 m channel for the beam. Needs a ring of four containment coils, on its pads (each pad has a node). | — |
| **TB-M Magnetic Containment Coil** | Four round each shaft, on its pad nodes (one in symmetry fills all four). | The shaft overheats, glowing from its bore outwards; with none it melts through in seconds. |
| **TB-T Targeting Coil Array** | The end of the tributary: a BDArmory turret (by hand or the weapon manager, up to 30 km). The beam comes up through the hole in its base into a slot under its hollow head, which turns it out of its mouth wherever it aims. While it fires, the generator feeding it fires. | The beam leaves the ship straight on and can't be aimed. |
| **TB-X Tributary Targeting Array** | The end of a tributary meant to meet others: its head turns its beam (up to 60°) to where the ship's tributaries meet, a focusing dish's focus or, with no dish, a set distance (10-500 m, in its window, the same for every array) straight out from between the arrays. It can't aim through the dish. Where they meet, the beams build up in a glowing sphere for about a second, with a charge-up sound, before the main beam fires. Can't aim: straight on, and in the editor a faint red line to where it should aim. | |
| **TB-R Resonance Alignment Lens** | On a tributary's path after its crystal chamber (lined up like a chamber; a crystal after it undoes it), it aligns the beam so it can meet others. A beam split after it stays aligned; a merged beam is aligned if all the beams into the merger were, or a lens comes after the merger. | Where the tributaries meet, they explode at once in one huge blast (10 kg TNT per 1000 power together, 200 kg to 50 t) that can wreck your own ship, and every tributary shuts down. |
| **TB-K Focusing Dish** | 24 m across. Every tributary array aims at its focus, 16 m in front of it, unless its beam would cross the dish; there aligned tributaries combine into one beam with all their power, fired along the dish's axis (aim the ship), with a boom and impact frames, the view shaking hard all through: 3 frames with the colours inverted; 4 with the ship and beams black on white, sharp black spikes in from the screen's edges and shards along the beam; 2 the other way round; 2 back. A white flash fading in 0.3 s follows, then a heavy chromatic aberration fading over 20 frames. Below a million power all of this is weaker: less shake, fewer inverted frames, some of the scene's own colours in the black and white. A deep rumbling hum plays while the combined beam is on. Round the main beam and the tributary beams, space is a little bent along their length (light bent round each beam as round a heavy cylinder, drawn on screen), and round the sphere too (a VFX Reconfigured lens, no black core), and the colours are pulled slightly apart; both are lighter while the sphere waits on standby. With the camera close to the main beam, the view trembles very slightly. The meeting, bang, roar and impact-frame sounds have their own volume: **Settings → Difficulty Options → Far Future Weaponry → Superlaser volume** (0-400%, default 200%, on top of Master; not under the Ship slider). In air, a few rings of cloud form round it along its way as it fires, and slowly spread outwards as they fade. With BDNukes, the clouds part along its path while it's on. It is never drawn thinner than 10 pixels on screen, however far away. The combined beam reaches 500 km. With the power to destroy the planet or moon it's aimed at (1 power per 5.4 × 10¹⁶ kg of its mass, and at least 500,000: Eve about 2.3 million, Kerbin about 980,000, Tylo about 780,000, Laythe about 540,000, Jool about 78 million; Duna, the Mun, Minmus and the other smaller bodies 500,000), it reaches that body however far away it is, and destroys it (see **Destroying planets** below). Only the combined beam can; a lone tributary beam can't. Its part window shows how many tributary arrays can aim at its focus (and how many are too far off or blocked). Its **Firing console** button (and action group) opens the superlaser's firing console: a column for each tributary beam (generators feeding the same merger are one beam), showing its crystals and their multipliers, its power, the charge it draws, the heat it makes and the ship's Gravitational Stability (how full its flux dampeners are of Graviolium), with a red toggle switch and a fader for its power (moving it sets the beam's power modulators; with none it only shows the power). A MASTER fader beside the FIRE button sets every beam with power modulators at once. Switching a beam on starts it; the tributaries meet in a small sphere on standby (drawing 20% of their charge and making 20% of their heat, with no dampeners needed). Once every beam switched on is there, the FIRE button lights: the sphere builds up with its sound (the beam fires as the sound ends, even if the game is running slow) and the main beam fires for 2 seconds, or until a tributary runs out of charge or overheats. Then the main beam thins away as the sphere shrinks, and only then do the tributaries pull back (their switches drop off). One tributary alone at a dish fires as the main beam too. The switches, fader and button click (UI volume). The deep hum the main beam makes is under the Superlaser volume too. | Aligned tributaries meeting with no dish scatter into 12-20 thinner beams in random directions, each with a share of the power, burning what they hit out to 2 km (your ship too). |
| **TB-K1 Small / TB-K3 Large Focusing Dish** | The TB-K at half size (12 m across, its focus 8 m out, 30 t) and at double size (48 m, focus 32 m, 480 t); otherwise the same. Every dish has a **power limit** for its main beam: TB-K1 5,000,000, TB-K 50,000,000, TB-K3 500,000,000. Over it, the dish heats up as the beam fires, faster the further over (at twice its limit it melts within one 2 s shot; a little over, it takes several shots, cooling between them), and breaks at its maximum temperature. | As the TB-K. |
| **TB-C Superlaser Firing Computer** | A radial console box, about 1 m across. Its "Firing console" button (and action group) opens the firing console, with or without a dish. Its screen glows while the console is open. | The console opens only from a dish. |
| **TB-V Power Modulator** | On the beam's path after the focusing coils, before the chamber (lined up like a chamber). It holds the power out of the next crystal to its limit (set in its window; 0 for none), to spare the crystal. The firing console's fader can only turn it down from there, never over it; moving the slider puts the fader back to 100%. What it holds back turns to heat (250 kW per 1000 power), sent out of up to 4 radial thermal ports. It glows with the heat, but never breaks. | Full of heat (2000 MJ), the beam stops until the modulator cools to half. |
| **TB-H Thermal Conduit** | Carries a modulator's heat to ionization chambers, linked end to end like the power conduit (bends 0-90°; a free end against another thermal conduit or a thermal port links too). Thermal and power conduits don't link to each other's parts. | The modulator's heat has nowhere to go. |
| **TB-HY Thermal Conduit Merger** | Joins two thermal conduits into one. | |
| **TB-I Ionization Chamber** | A glass bulb in containment coils, with nothing under it, mounted radially on its side. Takes up to 50 MW of heat through the thermal input on its base and, with xenon (2 XenonGas/s at full intake; it holds 2000 and draws on the ship's tanks), makes plasma (10/s): Blueshift's Electro Plasma, which FFW defines itself without Blueshift. It holds 1000. Its plasma glows through the glass, brighter the faster it's making plasma and the more it holds. | Full of plasma, it explodes (5 t TNT). |
| **TB-E Thermal Vent** | On a chamber's plasma output, it lets the plasma out (25/s) as a jet. Venting, it heats up, glowing from its throat outwards, brightest in its middle; it never breaks. Open or close it from its window or action groups. | The plasma builds up. |

**Blasts.** Without the power to destroy the body it's aimed at (or at Kerbin's fragment, or the Sun), the main beam still
reaches it, and 0.8 s after it strikes, it blasts the surface: **100 t of TNT per unit of power** (a 600,000-power beam:
60 megatons). Unaligned tributaries meeting blow up with **10 t of TNT per unit of their power together**. Both are drawn
at their full size: a flash; a fireball (about 66 m x kilotons^0.4 across its radius, like a nuclear one: a few km)
cooling from white to red; debris streaks flung out; a shock ring; an expanding glow that slowly fades; its light on your ship; a deep boom. Their damage goes through BDArmory, but only out to 10 km (any
further and it would freeze the game). A surface blast also glows from orbit and on the map (never smaller than a few
pixels), and leaves a crater for good (kept in the save): the terrain itself is dug out, with a raised
rim, burnt ground and rays round it, and molten rock in the middle that cools over about an hour. The ground stays level under
the KSC and other bases (and has no molten rock); at sea only the sea floor is dug. What's left of a destroyed planet
gets craters too (not at the KSC), on its broken sides as well.

**Destroying planets.** The stock planets and moons, and those of [Outer Planets Mod](https://github.com/Poodmund/Outer-Planets-Mod) and [Minor Planets Expansion](https://github.com/ExosLab/Minor-Planets-Expansion), can be destroyed (Kerbin breaks, leaving a fragment: see below; not the Sun). Where the
combined beam strikes a body it has the power for, for 10 seconds: darkness sweeps over the whole surface from the strike
(the crust burnt to dark charcoal and fracturing), then an orange glow spreads after it, a mesh of fine molten cracks, hottest round
the strike, until the whole body glows; at its front, big jagged cracks split outwards evenly all round, molten orange. All of it is seen through the planet's atmosphere and clouds. Where the beam goes through the air it pushes it
aside: a hole in the haze and clouds with a faint white edge, spreading while the beam's on. On a planet it can't destroy, the hole is up to about 110 km from its middle to its edge (less for a small blast), and closes again
afterwards; on one it can, it spreads over the whole planet until there's no air left. Once the 10 seconds are up, Kerbin
splits along the edges of its pieces, white light filling the gaps in 0.3 seconds, and as soon as they're full it
explodes. (Other bodies explode at 10 seconds.) That happens even if the shot has ended. (Close enough that its terrain is drawn in full, these
surface effects are hidden by it.) The look is meant to be closer to what a planet really torn apart would look
like than a film explosion:
- a blinding flash (it lights your ship, like a second sun, if you're near) that whites out the view for a moment, and a
  screen shake dying away over 3 seconds, both weaker further off;
- a sphere of white-hot rock vapour and molten streaks flung out, cooling through yellow and orange to red;
  All of it flies straight out and never slows, each bit at its own speed: about 9 times the speed it takes to escape the
  body (31 km/s for Kerbin, which is one Kerbin radius every 19 s);
- a thin, bright ring racing out ahead in the body's equatorial plane, flung outwards by its spin;
- a jet out of the far side, where the beam's energy blows through;
- then a glowing cloud of dust and gas: a smooth haze, brightest in the middle and on the Sun's side. It spreads to fill where the body's sphere of
  influence was over 10 in-game days, fading out as it does.

It's all drawn in scaled space, so it shows both from your ship and on the map, and it carries on along the body's old
orbit. There's a deep boom too.

Within the cloud during those 10 days your ship heats up, faster the closer it is to where the body was (about
25 kW/m² where its surface was just after, falling off with the square of the distance), until it breaks.

**It breaks into pieces** (gas giants and Kerbin their own way, below), each a real body to orbit and land on, named on the map
Mun-01, Mun-02 and so on, the biggest first:

| | Pieces | Share of its mass |
|---|---|---|
| Eve | 4 | 30%, 20%, 20%, 15% |
| Tylo, Laythe, Duna, Vall; Slate, Wal | 3 | 40%, 20%, 10% |
| Moho, Eeloo, Dres, the Mun, Minmus, Ike, Gilly, Bop, Pol; Plock, Karen, Hale, Ovok, Tekto, Polta, Priax, Tal, Thatmo, Nissee; all of Minor Planets Expansion's | 2 | 50%, 30% |

- Each has one face of the old surface, in the planet's own colours but burnt (from its picture on the map, so texture mods'
  too), with craters and big molten cracks; the rest is broken rock in layers, with ice in Minmus's, Vall's and Eeloo's (and Plock's, Hale's, Ovok's, Tekto's, Polta's and Thatmo's), still
  molten where the core was. There's no water, air or cloud left.
- They're flung out evenly spaced, as fast as the debris, for about five minutes, then drift on on orbits of their own. A planet's go
  round the Sun; a moon's stay round its planet (if that breaks too, they go on round its parent, like its moons).

What was there goes:
- its own body, its orbit line and its map icon are gone;
- its gravity is gone, so craft orbiting it fall into orbit round its parent, and its moons go into orbit round its
  parent from where they were and as fast as they were going;
- craft on it, or within half a radius of its surface (plus its atmosphere), are destroyed with it.

**Asteroids** (a setting, on by default): once a body is destroyed, class I asteroids are left round where it was, drifting
slowly outwards. They're made when you next open the map (a short pause), or in the tracking station or space centre: 3 for a tiny moon, 7 for the Mun, 15 for Kerbin, at most 50. (KSP makes its class I
asteroids no bigger than its class E ones.)

**Jool** has no ground to crack, so it goes its own way. (Outer Planets Mod's Sarnus, Urlum and Neidon go the same way, in pale gold, cyan and blue-violet instead of green, with nothing living in them; rings go with the gas.) (No asteroids: there's no rock in it.) During the 10 seconds:
- the beam bores into the clouds: a deep, turning funnel with glowing walls, growing to about 5,000 km across, lightning round its edge;
- rings run out through the cloud bands one after another, bending them, and leave them torn;
- the bands light up orange from beneath, brightest where they're thin and near the hole;
- two seconds in, something in there roars, and the view shakes;
- for the last two seconds it swells by a tenth and blazes. Then it bursts.

It works on the finished picture of the planet, so it's the same whatever draws the clouds: EVE's volumetric or flat ones,
Scatterer, or KSP alone. What's flung out is gas: green and orange streamers and rings. That settles within the
hour into a green nebula, about 40 times Jool's radius in the end, which lasts a Kerbin year (you can fly through it; ships
heat up a little in it for the first 10 days, up to 25 kW/m²). In the middle is **Jool's Core**: molten, 600 km in radius (Kerbin's size) with 5% of
Jool's mass (4 times Kerbin's), so 4 g at its surface, on Jool's old orbit, and you can orbit it. Anything that touches it
is destroyed. It's too light to hold the moons, which go into orbit round the Sun.

**The Kraken** comes out of it: a dark shape and two red eyes beside the core as the gas thins, then 6,000 km of clear, glowing
green squid that opens out and swims round the core in wide loops. It watches your ship. Within about 6,000 km it shakes the ship
and pushes it, but never breaks it. After about two loops it roars again, swims off straight away from Kerbol, folds itself up,
bends space round it and jumps, faster than light. Its trail, a glowing cord of threads and sparks out past the edge of the
system, fades over ten minutes. It shows on the map too.

**Kerbin** breaks the same way as the rest, but into pieces that are left:

| Piece | Of Kerbin | Pull on its face | Flung out at |
|---|---|---|---|
| Kerbin-01, round the KSC (Kerbin itself, to KSP) | 10% | 0.7 g | 30 km/s |
| Kerbin-02 | 40% | 1.3 g | 30 km/s |
| Kerbin-03 | 20% | 1.1 g | 30 km/s |

The two bigger ones (a setting, on by default) are bodies in their own right, made as KSP loads and hidden until Kerbin
breaks. The three fly off evenly, a third of the way round from each other and as fast, then slow and drift
out at 3 km/s on orbits round the Sun, and craft can't come into their gravity for the
first 5 minutes. If a save has craft at one and KSP is started with the setting off, those craft are put in orbit round
the Sun where it would be. They look like the KSC's piece, without the KSC. About that one (about 600 km across its KSC
face):
- The KSC's face is Kerbin's own ground, charred to a dark, even grey in broad patches, a little darker where there was sea, with craters like the Mun's (up to about 65 km across), split by
  a network of big jagged cracks glowing molten orange (by night too, for ever). None come within about 20 km of the KSC.
  The KSC's pools are dry, its birds quiet, and out of the VAB's and SPH's doors is the burnt ground under the stars.
- Its other sides are where it broke: split rock in flat faces and layers, tapering in to a blunt end where
  the core was, still molten between darker plates. Its outline is jagged, with
  46 loose rocks (1 to 21 km) round it (part of the fragment for now: no gravity, nothing to land on). It's the same shape from far off and on the map.
- Close up, broken rock lies on all planets' pieces, and burnt trees on Kerbin's, using the models of your Parallax Continued
  install (without it: plainer rocks, no trees). They're only to look at. The grass round the KSC's buildings is burnt ground too.
- It starts with the glowing cracks and scorched ground Kerbin had, and cools to grey over a minute.
- The blast flings it out of its old orbit, towards the KSC side, at 30 km/s. Once it's clear of the debris it slows
  (100 to 300 s after), and ends on the orbit a 3 km/s kick gives. The debris cloud carries on along the old orbit.
  Craft within 1,200 km of its centre go with it; those further out stay behind, round the Sun.
- No water and no air. Scatterer's sky and ocean, EVE's clouds and city lights, Realistic Volumetric Aurorae's aurora, Parallax's terrain and scatters (the
  fragment's own terrain is drawn instead) and Kerbal Konstructs' statics are switched off on it.
- Every site but the KSC is gone: the Island Airfield, the old KSC, the monuments, Making History's launch sites,
  Kerbal Konstructs' launch sites.
- It has a tenth of Kerbin's mass. Its gravity, orbits and spin are about its own middle, about 230 km under the KSC
  (the ground hasn't moved), so the pull at the KSC is 0.7 g. Its corners stand up to about 190 km above the KSC's level:
  orbit higher than that. The Mun and Minmus are flung into orbit round the Sun.
- Craft on it or flying low over it die, unless they're over the fragment's KSC face (those landed there are set down on
  its new ground). Craft in low orbit stay round it, on new orbits (many escape: it pulls a tenth as hard).
- Its debris cloud is hot too, but much less: about 25 kW/m² where its surface was, so a quick launch through it can be
  survived.
- (It needs the shader bundle for its look; without it, the fragment is drawn in Kerbin's own terrain shader, greyed,
  without the glow up close.)

This is kept in the save; reverting a flight to before the shot brings the body back (Kerbin whole again).

**Resetting one planet.** FFW's toolbar window lists the destroyed and cratered planets and moons (in flight, at the space centre and in the
tracking station), each with a **Reset** button. Craters are filled in at once. A destroyed body is put back whole, without its
craters, by loading the scene again (it asks first). Craft landed on the KSC's piece of Kerbin stay where they are; those in an orbit that
misses the whole planet keep it; those at its pieces are put in a round orbit of it. The game as it was is kept as the save "FFW before
reset" (load it with Alt+F9).

**In the editor**, FFW's toolbar button shows the superlaser you're building: the power of each tributary and all of them together (point at one
to light it up on the ship), the dampening it has and needs (that of its strongest beam: every dampener works for every beam), how long it can fire,
the energy of one firing (power x seconds), its heat with SystemHeat, and the first thing wrong along the beam's path. Its **Guide** button opens a short guide beside it: how to build a
superlaser, and a bomb.

**Example craft.** An Accumulator Bomb and a Tributary Super Laser, of FFW and stock parts only, are in the SPH with the stock craft (from the zip: put
its `Ships` folder in KSP's own folder; the save must allow stock craft). Their capacitor banks start full, for the first firing (the banks' Beam Charge slider in the editor). They carry batteries but no generators: to charge the banks again, add power, or turn on Infinite Electricity.

**Settings.** Everywhere else, FFW's toolbar button opens them; they're for all saves, kept in
`GameData/FarFutureWeaponry/PluginData/Settings.cfg`:
- *Planets and moons break into pieces*: turning it on needs a restart of KSP if it was off when KSP started. Turned off, nothing
  is left of them (but the KSC's piece of Kerbin, and Jool's core), the debris is far hotter (3000 kW/m²), and the pieces aren't
  loaded the next time KSP starts.
- *Spawn asteroids*.
- *Beam power to destroy a planet*: the least any body takes (500,000), the most (200 million), and how fast it grows with
  mass in between (1×: Kerbin takes 980,000). The window shows what Gilly, the Mun, Kerbin and Jool take.

**Firing.** Through its targeting array (a BDArmory weapon), or the generator's "Fire beam" button and action groups
(with or without an array). A tributary beam (one leaving a tributary targeting array) fires only from the firing console (opened from a dish or a Firing Computer). The console lists **warnings** for whatever would go wrong as the ship is built and set: no dish, or a dish over its limit; no alignment lens; too few flux dampeners; a shaft that isn't fully contained; a crystal over its limit; no focusing coil, guide coil, capacitor or conduit. For too much power it gives the fader setting that's safe. Its **i** button compares the power it takes to destroy a planet or moon you pick with what the ship has. The beam moves through the ship at 25 m/s, lighting each part it reaches, then reaches
its target at once (out of a tributary array it grows towards the meeting point at 60 m/s), where it blasts and burns the ground (more, the stronger it is), with sound. It leaves the generator plain, as strong as the generator makes it, and each focusing coil and crystal it goes through changes it from there on. Shut off, it ends at the generator first and last where it gets to; where tributaries meet, the sphere stays till the last of them is in. A capacitor bank doesn't recharge while a beam is drawing from it. It can stay on for 40 seconds; then it overheats and needs 300 seconds to cool, less with radiators: every 500 kW of working radiators on the ship cools it that much faster again. **With SystemHeat** it heats its SystemHeat loop instead (1.25 MW at the base 20,000 power, 12.5 MW at 200,000) and fires as long as the loop stays under 1300 K. If its beam doesn't reach a targeting array (unfocused or blocked), the ship's targeting array still fires it.

**Lining it up.** In the editor the generator draws the beam's path (in its crystal's colour where it gets out of the ship, red where
it hits a part; a red cone where it would spray out unfocused), and its part window shows its power, where the beam ends, the dampeners it
needs and how many it has, its charge and its shafts' containment. Parts the beam passes through must sit on its line
(within a third of their opening) and face along it (within 2°); otherwise the beam burns through them.

## Antimatter

Antimatter uses Far Future Technologies' units: 1 unit releases 36 GJ, about 8.6 t of TNT.
Anything that holds antimatter (the rifle, the trap, FFT's tanks) needs ElectricCharge for its magnetic containment
all the time, even when idle: 0.5 EC/s for the rifle, 2 EC/s for the trap.
**If the power runs out**, the containment holds for 2–3 seconds. Then the antimatter starts annihilating against
the walls and heats the part until it explodes. Keep batteries charged, or empty the trap.

Without Far Future Technologies (or the Community Resource Pack), this mod defines the Antimatter resource itself.

## Licence

Code: MIT. Configs and assets: CC BY-SA 4.0. Every model is the mod's own, except the XBM-1 Bio-Organic Missile's (North Kerbin Dynamics' Exocet, by Harpwner, re-skinned). The BW-1 Cloaking Device's model (2.1.0) is FFW's own, after BDArmory Extended's cloaking device by
SuicidalInsanity. The superlaser's sounds are mixed from Kenney's Sci-Fi Sounds (CC0). The roar in Jool is mixed
from the Yellowstone sound library's grizzly bears (US National Park Service, public domain) and rubberduck's 80 CC0 creature SFX (CC0). Some sounds and beam textures come from BDArmory
(CC BY-SA 2.0) and BDArmory Extended (CC BY-SA 4.0); see `LICENSE` and `Licences/`.
