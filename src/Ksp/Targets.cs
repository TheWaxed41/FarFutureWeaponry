using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using CommNet;
using FarFutureWeaponry.Core;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// What FFW's trackers sense about craft (Core/Tracking decides), and which craft a weapon goes for: the KSP target
    /// of the craft that fired it, or, in guard mode, its weapon manager's target.
    /// Also the antenna blackouts of the Telemetry Leech and the signal scrambler, and CommNet Managers switched off.
    /// </summary>
    internal static class Targets
    {
        static readonly Dictionary<Vessel, float> blackoutUntil = new Dictionary<Vessel, float>();
        static readonly List<(ModuleDataTransmitter m, bool enabled, bool isEnabled, Vessel v)> silenced = new List<(ModuleDataTransmitter, bool, bool, Vessel)>();

        public static TargetSense Sense(Vector3 from, Vessel target)
        {
            var s = new TargetSense();
            if (target == null) return s;
            s.Distance = Vector3.Distance(from, Position(target));
            s.Cloaked = Bda.Cloaked(target) || ModuleFFWCloak.IsCloaked(target);
            s.Scrambled = Hidden(target);
            s.Connected = Connected(target);
            s.Crew = target.GetCrewCount();
            s.Dazzled = Dazzled(from, Position(target));
            return s;
        }

        /// <summary>Where a craft is now, loaded or not (an unloaded craft's CoM isn't kept up to date: its orbit is).</summary>
        public static Vector3 Position(Vessel v) => v == null ? Vector3.zero : v.loaded && !v.packed ? v.CoM : (Vector3)v.GetWorldPos3D();

        /// <summary>Whether a tracker can follow the target now. CommNet tracking rides the target's radio link, so it
        /// follows craft beyond physics range too (unloaded); the others need it loaded.</summary>
        public static bool CanSee(TrackerKind kind, Vector3 from, Vessel target) =>
            target != null && (target.loaded || kind == TrackerKind.CommNet) && Tracking.CanSee(kind, Sense(from, target));

        /// <summary>
        /// On the CommNet: connected (with CommNet off in the difficulty settings: has a working antenna). Never while its
        /// antennas are blacked out.
        /// </summary>
        public static bool Connected(Vessel v)
        {
            if (v == null || BlackedOut(v)) return false;
            if (CommNetScenario.CommNetEnabled) return v.connection != null && v.connection.IsConnected;
            foreach (Part p in v.parts)
                foreach (PartModule m in p.Modules)
                    if (m is ModuleDataTransmitter t && t.isEnabled && t.enabled) return true;
            return false;
        }

        /// <summary>
        /// The craft a weapon fired from <paramref name="source"/> goes for. Optical (and untracked) weapons: its KSP target,
        /// else its guard-mode target. CommNet and consciousness tracking can't use the KSP target (1.3.0): in guard mode
        /// they take the weapon manager's target, otherwise only the one picked in that tracker's view (Modules tab).
        /// </summary>
        public static Vessel Choose(Vessel source, TrackerKind kind = TrackerKind.None)
        {
            if (source == null) return null;
            if (kind == TrackerKind.CommNet || kind == TrackerKind.Consciousness)
            {
                Vessel g = Bda.GuardMode(source) ? Bda.GuardTarget(source) : TrackerLocks.Get(source, kind);
                return g != null && g != source ? g : null;
            }
            Vessel t = null;
            if (source.isActiveVessel && FlightGlobals.fetch != null) t = FlightGlobals.fetch.VesselTarget?.GetVessel();
            if (t == null) t = source.targetObject?.GetVessel();
            if (t == null) t = Bda.GuardTarget(source);
            return t != null && t != source ? t : null;
        }

        // ---- Antenna blackouts ----

        /// <summary>
        /// Its antennas are off: blacked out for a while (Telemetry Leech, signal scrambler) or switched off by a CommNet
        /// Manager aboard. KSP's CommNet then gets nothing from them (a Harmony postfix on ModuleDataTransmitter.CanComm).
        /// </summary>
        public static bool BlackedOut(Vessel v) => v != null && (blackoutUntil.TryGetValue(v, out float until) && Time.time < until || SwitchedOff(v));

        /// <summary>Switch a craft's antennas off for a while (the Telemetry Leech): no CommNet link, can't be CommNet-tracked.</summary>
        public static void Blackout(Vessel v, float seconds)
        {
            if (v == null || seconds <= 0) return;
            bool already = BlackedOut(v);
            blackoutUntil[v] = Mathf.Max(Time.time + seconds, blackoutUntil.TryGetValue(v, out float was) ? was : 0);
            if (!already) Silence(v);
            Log.Info($"{v.vesselName}: antennas blacked out for {seconds:0} s.");
        }

        // ---- CommNet Managers switched off ----

        static readonly HashSet<PartModule> switchedOff = new HashSet<PartModule>();

        /// <summary>A CommNet Manager switching its craft's CommNet off (until switched back on, or the manager's gone).</summary>
        public static void SwitchOff(PartModule manager, bool off)
        {
            if (manager == null) return;
            if (!off) { switchedOff.Remove(manager); return; }     // (Tick gives the antennas back)
            bool already = BlackedOut(manager.vessel);
            switchedOff.Add(manager);
            if (!already && manager.vessel != null) Silence(manager.vessel);
        }

        public static bool SwitchedOff(Vessel v)
        {
            if (v == null || switchedOff.Count == 0) return false;
            foreach (PartModule m in switchedOff) if (m != null && m.vessel == v) return true;
            return false;
        }

        static void Silence(Vessel v)
        {
            foreach (Part p in v.parts)
                foreach (PartModule m in p.Modules)
                    if (m is ModuleDataTransmitter t)
                    {
                        silenced.Add((t, t.enabled, t.isEnabled, v));
                        TimeStop.Suppressed[t] = t.isEnabled;     // (saved as it was, not switched off)
                        t.isEnabled = false; t.enabled = false;
                    }
        }

        static bool commPatched;

        /// <summary>No CommNet link through a blacked-out craft's antennas (KSP's CommNet ignores their isEnabled).</summary>
        public static void InstallCommPatch()
        {
            if (commPatched) return;
            commPatched = true;
            MethodInfo canComm = typeof(ModuleDataTransmitter).GetMethod("CanComm", BindingFlags.Instance | BindingFlags.Public, null, Type.EmptyTypes, null);
            if (!HarmonyBridge.Patch(canComm, null, typeof(Targets).GetMethod(nameof(CanCommPostfix), BindingFlags.Static | BindingFlags.NonPublic)))
                Log.Warn("CommNet blackouts only hide craft from FFW's CommNet tracking (no Harmony): KSP's own CommNet link stays up.");
        }

        static void CanCommPostfix(PartModule __instance, ref bool __result)
        {
            if (__result && __instance != null && BlackedOut(__instance.vessel)) __result = false;
        }

        /// <summary>Each frame (FieldManager): give antennas back when their blackout ends.</summary>
        public static void Tick()
        {
            float now = Time.time;
            if (switchedOff.Count > 0) switchedOff.RemoveWhere(m => m == null);
            for (int i = radarsOff.Count - 1; i >= 0; i--)
            {
                if (radarsOff[i].radar != null && now < radarsOff[i].until) continue;
                if (radarsOff[i].radar != null) radarsOff[i].radar.GetType().GetMethod("EnableRadar")?.Invoke(radarsOff[i].radar, null);
                radarsOff.RemoveAt(i);
            }
            scratch.Clear();
            foreach (var kv in noControl) if (kv.Key == null || now > kv.Value.until) scratch.Add(kv.Key);
            foreach (Vessel v in scratch) { if (v != null) { v.OnFlyByWire -= noControl[v].cb; Log.Info($"{v.vesselName}: remote control back."); } noControl.Remove(v); }
            for (int i = silenced.Count - 1; i >= 0; i--)
            {
                var (m, en, isEn, v) = silenced[i];
                if (m == null) { silenced.RemoveAt(i); continue; }
                if (BlackedOut(v)) continue;
                m.enabled = en; m.isEnabled = isEn;
                TimeStop.Suppressed.Remove(m);
                silenced.RemoveAt(i);
            }
        }

        // ---- Signal scrambler ----

        static readonly Dictionary<Vessel, float> hiddenUntil = new Dictionary<Vessel, float>();
        static readonly List<(PartModule radar, float until)> radarsOff = new List<(PartModule, float)>();
        static readonly Dictionary<Vessel, (float until, FlightInputCallback cb)> noControl = new Dictionary<Vessel, (float, FlightInputCallback)>();
        static readonly List<Vessel> scratch = new List<Vessel>();

        /// <summary>A craft running a signal scrambler: CommNet tracking can't follow it for a while.</summary>
        // ---- Blind zones (1.9.0, the Photon Torpedo): optical trackers can't see into, out of or through them ----

        static readonly List<(Vector3d at, float radius, float until)> dazzle = new List<(Vector3d, float, float)>();

        public static void Dazzle(Vector3 at, float radius, float seconds) => dazzle.Add((Visuals.ToFrame(at), radius, Time.time + seconds));

        public static bool Dazzled(Vector3 from, Vector3 to)
        {
            if (dazzle.Count == 0) return false;
            dazzle.RemoveAll(z => Time.time >= z.until);
            foreach (var z in dazzle)
            {
                Vector3 c = Visuals.FromFrame(z.at);
                if (Tracking.LineNear(new double[] { from.x, from.y, from.z }, new double[] { to.x, to.y, to.z }, new double[] { c.x, c.y, c.z }, z.radius)) return true;
            }
            return false;
        }

        public static void Hide(Vessel v, float seconds) { if (v != null) hiddenUntil[v] = Time.time + seconds; }
        public static bool Hidden(Vessel v) => v != null && hiddenUntil.TryGetValue(v, out float until) && Time.time < until;

        /// <summary>Scrambled: the craft's radars go dark for a while (BDArmory's DisableRadar; switched back on after).</summary>
        public static void RadarsOff(Vessel v, float seconds)
        {
            Type radar = Bda.FindType("BDArmory.Radar.ModuleRadar");
            if (v == null || radar == null) return;
            FieldInfo on = radar.GetField("radarEnabled");
            foreach (Part p in v.parts)
                foreach (PartModule m in p.Modules)
                {
                    if (!radar.IsInstanceOfType(m) || on == null || !(bool)on.GetValue(m)) continue;
                    radar.GetMethod("DisableRadar")?.Invoke(m, null);
                    radarsOff.Add((m, Time.time + seconds));
                }
        }

        /// <summary>Scrambled: a remotely controlled craft (no Kerbals aboard) can't be flown for a while (its controls held neutral).</summary>
        public static void NoControl(Vessel v, float seconds, bool crewedToo = false)
        {
            if (v == null || (!crewedToo && v.GetCrewCount() > 0) || v.isEVA) return;
            if (noControl.TryGetValue(v, out var old)) { noControl[v] = (Time.time + seconds, old.cb); return; }
            FlightInputCallback cb = st => { st.Neutralize(); };
            v.OnFlyByWire += cb;
            noControl[v] = (Time.time + seconds, cb);
            Log.Info($"{v.vesselName}: remote control lost for {seconds:0} s.");
        }

        // ---- Breaking locks (the micro-hop drive) ----

        static readonly Dictionary<Vessel, float> lockBroken = new Dictionary<Vessel, float>();

        /// <summary>When the craft last broke every lock on it, or -1.</summary>
        public static float LockBrokenAt(Vessel v) => v != null && lockBroken.TryGetValue(v, out float at) ? at : -1;

        /// <summary>
        /// Break every lock on the craft: FFW seekers lose it (ModuleFFWSeeker checks LockBrokenAt), BDArmory radars
        /// locked on it drop their locks, and BDArmory missiles going for it lose their target.
        /// </summary>
        public static void BreakLocks(Vessel v)
        {
            if (v == null) return;
            lockBroken[v] = Time.time;
            Type radar = Bda.FindType("BDArmory.Radar.ModuleRadar");
            FieldInfo locks = radar?.GetField("lockedTargets", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            Type missile = Bda.FindType("BDArmory.Weapons.Missiles.MissileBase");
            PropertyInfo targetVessel = missile?.GetProperty("targetVessel", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);   // (a property in both BDArmorys)
            int radars = 0, missiles = 0;
            foreach (Vessel other in FlightGlobals.VesselsLoaded)
            {
                if (other == null || other == v) continue;
                foreach (Part p in other.parts)
                    foreach (PartModule m in p.Modules)
                    {
                        if (radar != null && locks != null && radar.IsInstanceOfType(m) && locks.GetValue(m) is IList list)
                        {
                            bool onUs = false;
                            foreach (object t in list)
                                if (t?.GetType().GetField("vessel")?.GetValue(t) is Vessel tv && tv == v) { onUs = true; break; }
                            if (onUs) { radar.GetMethod("UnlockAllTargets")?.Invoke(m, null); radars++; }
                        }
                        if (missile != null && missile.IsInstanceOfType(m) && Bda.MissileFired(m) && targetVessel != null)
                        {
                            object ti = targetVessel.GetValue(m);
                            if (ti is Component c && c != null && Bda.InfoVessel(ti) is Vessel mv && mv == v)
                            {
                                if (targetVessel.CanWrite) targetVessel.SetValue(m, null, null);     // (drop the target itself)
                                Bda.SteerMissile(m, Bda.MissileTargetPosition(m), Vector3.zero, false);
                                missiles++;
                            }
                        }
                    }
            }
            Log.Info($"{v.vesselName}: locks broken ({radars} radar(s), {missiles} BDArmory missile(s), and FFW seekers).");
        }

        // ---- Holograms ----

        static readonly Dictionary<Vessel, Func<int, Vector3?>> holograms = new Dictionary<Vessel, Func<int, Vector3?>>();

        /// <summary>A craft's hologram generator, while it runs: where hologram i is (null when they're gone).</summary>
        public static void SetHolograms(Vessel v, Func<int, Vector3?> where) { if (v != null) { if (where == null) holograms.Remove(v); else holograms[v] = where; } }
        public static Vector3? Hologram(Vessel v, int i) => v != null && holograms.TryGetValue(v, out var f) ? f(i) : null;

        public static void Clear()
        {
            foreach (var (m, _) in radarsOff) if (m != null) m.GetType().GetMethod("EnableRadar")?.Invoke(m, null);
            radarsOff.Clear();
            foreach (var kv in noControl) if (kv.Key != null) kv.Key.OnFlyByWire -= kv.Value.cb;
            noControl.Clear();
            hiddenUntil.Clear(); lockBroken.Clear(); holograms.Clear(); dazzle.Clear();
            foreach (var (m, en, isEn, _) in silenced) if (m != null) { m.enabled = en; m.isEnabled = isEn; TimeStop.Suppressed.Remove(m); }
            silenced.Clear();
            blackoutUntil.Clear();
            switchedOff.Clear();
        }
    }
}
