using System.Collections.Generic;
using UnityEngine;
using FarFutureWeaponry.Core;

namespace FarFutureWeaponry
{
    /// <summary>
    /// A ship's superlaser parts, found once and kept until the ship changes (instead of every generator, head and glow
    /// looking through every part of the ship every frame). Keyed by the ship's part list (a vessel's, or the editor's);
    /// thrown away when any ship is modified, gains or loses parts, docks or undocks, when its part count differs, on a
    /// scene change, and anyway after a few seconds.
    /// </summary>
    internal sealed class ShipIndex
    {
        public readonly List<Part> BeamParts = new List<Part>();          // with ModuleFFWBeamPart, in ship order
        public readonly List<ModuleFFWBeamPart> Beam = new List<ModuleFFWBeamPart>();
        public readonly List<ModuleFFWCapacitor> Capacitors = new List<ModuleFFWCapacitor>();
        public readonly List<ModuleFFWDampener> Dampeners = new List<ModuleFFWDampener>();
        public readonly List<ModuleFFWDish> Dishes = new List<ModuleFFWDish>();
        public readonly List<ModuleFFWTargetingArray> Arrays = new List<ModuleFFWTargetingArray>();
        public readonly List<ModuleFFWBeamGenerator> Generators = new List<ModuleFFWBeamGenerator>();
        public readonly List<ModuleFFWAccumulator> Accumulators = new List<ModuleFFWAccumulator>();   // (among the Generators too)
        public readonly List<ModuleFFWCrystalChamber> Chambers = new List<ModuleFFWCrystalChamber>();
        public readonly List<Part> Tributaries = new List<Part>();       // tributary targeting arrays
        int epoch, count; float made;

        // (the colour of the first crystal in a chamber, for SuperlaserTint: kept a second)
        public Color Tint; public float TintUntil = -1;

        const float Life = 5;
        static readonly Dictionary<List<Part>, ShipIndex> all = new Dictionary<List<Part>, ShipIndex>();
        static int changes;
        static bool hooked;

        public static ShipIndex Of(List<Part> parts)
        {
            if (parts == null) return null;
            Hook();
            if (all.TryGetValue(parts, out ShipIndex x) && x.epoch == changes && x.count == parts.Count && Time.time - x.made < Life) return x;
            if (x == null) all[parts] = x = new ShipIndex();
            x.Build(parts);
            return x;
        }

        public static ShipIndex Of(Vessel v) => v != null ? Of(v.parts) : null;

        void Build(List<Part> parts)
        {
            BeamParts.Clear(); Beam.Clear(); Capacitors.Clear(); Dampeners.Clear(); Dishes.Clear(); Arrays.Clear();
            Generators.Clear(); Accumulators.Clear(); Chambers.Clear(); Tributaries.Clear(); TintUntil = -1;
            foreach (Part p in parts)
            {
                if (p == null) continue;
                foreach (PartModule m in p.Modules)
                    switch (m)
                    {
                        case ModuleFFWBeamPart b:
                            if (!BeamParts.Contains(p)) { BeamParts.Add(p); Beam.Add(b); if (b.Kind == BeamPartKind.TributaryArray) Tributaries.Add(p); }
                            break;
                        case ModuleFFWCapacitor c: Capacitors.Add(c); break;
                        case ModuleFFWDampener d: Dampeners.Add(d); break;
                        case ModuleFFWDish d: Dishes.Add(d); break;
                        case ModuleFFWTargetingArray a: Arrays.Add(a); break;
                        case ModuleFFWBeamGenerator g: Generators.Add(g); if (g is ModuleFFWAccumulator acc) Accumulators.Add(acc); break;
                        case ModuleFFWCrystalChamber ch: Chambers.Add(ch); break;
                    }
            }
            epoch = changes; count = parts.Count; made = Time.time;
        }

        /// <summary>Something about some ship changed: look again.</summary>
        public static void Changed() => changes++;

        static void Hook()
        {
            if (hooked) return;
            hooked = true;
            // (static handlers, once for the game: they never outlive anything)
            GameEvents.onVesselWasModified.Add(v => Changed());
            GameEvents.onVesselPartCountChanged.Add(v => Changed());
            GameEvents.onVesselCreate.Add(v => Changed());
            GameEvents.onVesselGoOffRails.Add(v => Changed());
            GameEvents.onPartDie.Add(p => Changed());
            GameEvents.onPartCouple.Add(a => Changed());
            GameEvents.onPartUndock.Add(p => Changed());
            GameEvents.onEditorShipModified.Add(s => Changed());
            GameEvents.onGameSceneLoadRequested.Add(s => { all.Clear(); Changed(); });
        }
    }
}
