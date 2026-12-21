using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FarFutureWeaponry
{
    /// <summary>
    /// Other mods' looks and sites on Kerbin, off while it's a fragment (all by reflection: none of them is needed). Each
    /// is best effort: a mod that's missing, or changed, is skipped (and logged once).
    /// <list type="bullet">
    /// <item>Scatterer (0.0878): Kerbin's sky, scattering and ocean unloaded and kept from loading again (it rebuilds its
    /// list every scene, so checked every second).</item>
    /// <item>EVE (and EVE Redux): Kerbin's clouds and city lights removed (kept, to put back).</item>
    /// <item>Parallax Continued (1.1): Kerbin's terrain shader and scatters off; the fragment's terrain is drawn instead.</item>
    /// <item>Kerbal Konstructs: Kerbin's statics hidden and its launch sites taken out of the lists, but for those at the
    /// KSC.</item>
    /// </list>
    /// </summary>
    internal static class OtherMods
    {
        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        const string Kerbin = "Kerbin";
        static readonly HashSet<string> warned = new HashSet<string>();
        static float nextTick;

        static void Warn(string what, Exception e)
        {
            if (warned.Add(what)) Log.Warn($"superlaser: {what} on Kerbin's fragment: {e.GetType().Name}: {e.Message}");
        }

        static Type T(string name)
        {
            foreach (AssemblyLoader.LoadedAssembly a in AssemblyLoader.loadedAssemblies)
            {
                Type t = a.assembly.GetType(name, false);
                if (t != null) return t;
            }
            return null;
        }
        static object Get(object o, string name, Type t = null)
        {
            t = t ?? o?.GetType();
            for (Type k = t; k != null; k = k.BaseType)
            {
                FieldInfo f = k.GetField(name, Any); if (f != null) return f.GetValue(f.IsStatic ? null : o);
                PropertyInfo p = k.GetProperty(name, Any); if (p != null) return p.GetValue(p.GetGetMethod(true).IsStatic ? null : o, null);
            }
            return null;
        }
        static void Set(object o, string name, object v)
        {
            for (Type k = o.GetType(); k != null; k = k.BaseType)
            {
                FieldInfo f = k.GetField(name, Any); if (f != null) { f.SetValue(o, v); return; }
                PropertyInfo p = k.GetProperty(name, Any); if (p != null && p.CanWrite) { p.SetValue(o, v, null); return; }
            }
        }
        static object Call(object o, string name, Type t, params object[] args)
        {
            t = t ?? o.GetType();
            foreach (MethodInfo m in t.GetMethods(Any))
            {
                if (m.Name != name) continue;
                ParameterInfo[] ps = m.GetParameters();
                if (ps.Length != args.Length) continue;
                bool ok = true;
                for (int i = 0; i < ps.Length && ok; i++) ok = args[i] == null ? !ps[i].ParameterType.IsValueType : ps[i].ParameterType.IsInstanceOfType(args[i]);
                if (ok) return m.Invoke(m.IsStatic ? null : o, args);
            }
            throw new MissingMethodException(t.Name, name);
        }

        internal static void Off(CelestialBody b)
        {
            try { Scatterer(); } catch (Exception e) { Warn("Scatterer", e); }
            try { EveOff(); } catch (Exception e) { Warn("EVE", e); }
            try { ParallaxOff(b); } catch (Exception e) { Warn("Parallax", e); }
            try { KkStaticsOff(b); } catch (Exception e) { Warn("Kerbal Konstructs statics", e); }
        }

        /// <summary>Every frame while Kerbin's a fragment (does its work once a second).</summary>
        internal static void Tick()
        {
            if (Time.realtimeSinceStartup < nextTick) return;
            nextTick = Time.realtimeSinceStartup + 1;
            try { Scatterer(); } catch (Exception e) { Warn("Scatterer", e); }
        }

        internal static void On()
        {
            try { ScattererOn(); } catch (Exception e) { Warn("Scatterer (putting back)", e); }
            try { EveOn(); } catch (Exception e) { Warn("EVE (putting back)", e); }
            try { ParallaxOn(); } catch (Exception e) { Warn("Parallax (putting back)", e); }
            try { KkOn(); } catch (Exception e) { Warn("Kerbal Konstructs (putting back)", e); }
        }

        // ---- Scatterer ----

        static IEnumerable ScattererBodies(out object manager)
        {
            manager = null;
            Type t = T("Scatterer.Scatterer");
            object inst = t != null ? Get(null, "Instance", t) : null;
            if (inst == null) return null;
            manager = Get(inst, "scattererCelestialBodiesManager");
            return Get(Get(inst, "planetsConfigsReader"), "scattererCelestialBodies") as IEnumerable;
        }

        static void Scatterer()
        {
            IEnumerable list = ScattererBodies(out object manager);
            if (list == null) return;
            foreach (object sb in list)
            {
                if (sb == null || (Get(sb, "celestialBodyName") as string) != Kerbin) continue;
                if (Get(sb, "active") is bool on && on)
                {
                    if (manager != null) Call(manager, "unloadEffectsForBody", null, sb);
                    else
                    {
                        object pm = Get(sb, "prolandManager");
                        if (pm is Object po && po != null) { Call(pm, "OnDestroy", null); Object.DestroyImmediate(po); }
                        Set(sb, "prolandManager", null); Set(sb, "active", false);
                    }
                    Log.Info("superlaser: Scatterer's Kerbin (sky and ocean) unloaded");
                }
                if (Get(sb, "isFound") is bool found && found) Set(sb, "isFound", false);
            }
        }

        static void ScattererOn()
        {
            IEnumerable list = ScattererBodies(out _);
            if (list == null) return;
            foreach (object sb in list)
                if (sb != null && (Get(sb, "celestialBodyName") as string) == Kerbin && Get(sb, "transform") != null) Set(sb, "isFound", true);
        }

        static void ScattererCloudsChanged()
        {
            Type t = T("Scatterer.Scatterer");
            object inst = t != null ? Get(null, "Instance", t) : null;
            if (inst != null) try { Call(inst, "TriggerOnCloudReapplied", null); } catch (Exception e) { Warn("Scatterer (EVE's clouds)", e); }
        }

        // ---- EVE ----

        static readonly List<KeyValuePair<IList, object>> eveOff = new List<KeyValuePair<IList, object>>();
        static readonly string[] EveManagers = { "Atmosphere.CloudsManager", "CityLights.CityLightsManager" };

        static IList EveList(string manager)
        {
            Type t = T(manager);
            if (t == null) return null;
            for (Type k = t; k != null; k = k.BaseType)
            {
                FieldInfo f = k.GetField("ObjectList", Any);
                if (f != null && f.IsStatic) return f.GetValue(null) as IList;
            }
            return null;
        }

        static bool OnKerbin(object o) => (Get(o, "body") as string) == Kerbin;

        static void EveOff()
        {
            bool any = false;
            foreach (string m in EveManagers)
            {
                IList list = EveList(m);
                if (list == null) continue;
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    object o = list[i];
                    if (o == null || !OnKerbin(o)) continue;
                    list.RemoveAt(i);      // (first: EVE's own clean-up mustn't remove it a second time)
                    try { Call(o, "Remove", null); } catch (Exception e) { Warn("EVE (" + m + ")", e); }
                    eveOff.Add(new KeyValuePair<IList, object>(list, o));
                    any = true;
                }
            }
            if (any) { Log.Info("superlaser: EVE's Kerbin clouds and city lights removed"); ScattererCloudsChanged(); }
        }

        static void EveOn()
        {
            foreach (var kv in eveOff)
            {
                IList list = kv.Key; object o = kv.Value;
                bool there = false;
                foreach (object x in list) if (x != null && OnKerbin(x)) { there = true; break; }    // (EVE made them again: back in the main menu)
                if (there || (o is Object uo && uo == null)) { if (o is Component c && c != null) Object.Destroy(c.gameObject); continue; }
                try { Call(o, "Apply", null); list.Add(o); } catch (Exception e) { Warn("EVE (putting back)", e); }
            }
            if (eveOff.Count > 0) ScattererCloudsChanged();
            eveOff.Clear();
        }

        // ---- Parallax ----

        sealed class ParallaxSaved { public object Terrain, Scatter, Scaled; public PQSMod Mod; public bool HadShader; }
        static ParallaxSaved parallax;

        static void ParallaxOff(CelestialBody b)
        {
            if (parallax != null) { KeepParallaxOffBody(b); return; }
            Type loader = T("Parallax.ConfigLoader");
            if (loader == null) return;
            var terrain = Get(null, "parallaxTerrainBodies", loader) as IDictionary;
            var scatter = Get(null, "parallaxScatterBodies", loader) as IDictionary;
            var scaled = Get(null, "parallaxScaledBodies", loader) as IDictionary;
            var saved = new ParallaxSaved();
            // 1. its scatters, while it's still listed
            Type sm = T("Parallax.ScatterManager");
            object smi = sm != null ? Get(null, "Instance", sm) : null;
            if (smi != null && scatter != null && scatter.Contains(Kerbin))
                try { Call(smi, "DominantBodyUnloaded", null, Kerbin); } catch (Exception e) { Warn("Parallax scatters", e); }
            // 2. the scatters' quads
            Type sc = T("Parallax.ScatterComponent");
            if (sc != null && Get(null, "scatterQuadData", sc) is IDictionary sq) Clean(sq);
            // 3. the terrain shader's quads (their mesh back to the stock one)
            Type pm = T("Parallax.PQSMod_Parallax");
            if (pm != null && Get(null, "terrainQuadData", pm) is IDictionary tq) Clean(tq);
            // 4. its textures
            if (terrain != null && terrain.Contains(Kerbin))
            {
                object tb = terrain[Kerbin];
                try { if (Get(tb, "Loaded") is bool l && l) Call(tb, "Unload", null); } catch (Exception e) { Warn("Parallax textures", e); }
            }
            // 5. out of its lists
            if (terrain != null && terrain.Contains(Kerbin)) { saved.Terrain = terrain[Kerbin]; terrain.Remove(Kerbin); }
            if (scatter != null && scatter.Contains(Kerbin)) { saved.Scatter = scatter[Kerbin]; scatter.Remove(Kerbin); }
            if (scaled != null && scaled.Contains(Kerbin)) { saved.Scaled = scaled[Kerbin]; scaled.Remove(Kerbin); }
            // 7. its terrain mod off
            if (pm != null && b.pqsController != null)
                foreach (PQSMod m in b.pqsController.GetComponentsInChildren<PQSMod>(true))
                    if (m != null && pm.IsInstanceOfType(m))
                    {
                        saved.Mod = m; saved.HadShader = Get(m, "hasTerrainShader") is bool h && h;
                        Set(m, "hasTerrainShader", false); m.modEnabled = false;
                    }
            if (saved.Terrain != null || saved.Scatter != null || saved.Scaled != null || saved.Mod != null)
            {
                parallax = saved;
                Log.Info("superlaser: Parallax's Kerbin terrain and scatters off");
            }
            KeepParallaxOffBody(b);
        }

        // 6. (and each scene) not its current body
        static void KeepParallaxOffBody(CelestialBody b)
        {
            Type eh = T("Parallax.EventHandler");
            if (eh == null) return;
            object cur = Get(null, "currentParallaxBody", eh);
            if (cur == null) return;
            if ((cur is CelestialBody cb && cb == b) || (cur is string s && s == Kerbin) || (Get(cur, "bodyName") as string) == Kerbin)
                foreach (FieldInfo f in new[] { eh.GetField("currentParallaxBody", Any) }) if (f != null) f.SetValue(null, null);
        }

        // Each of Parallax's per-quad records for one of Kerbin's quads: cleaned up and dropped.
        static void Clean(IDictionary d)
        {
            var drop = new List<object>();
            foreach (DictionaryEntry e in d)
            {
                PQ q = e.Key as PQ;
                if (q == null || q.sphereRoot == null || q.sphereRoot.name != Kerbin) continue;
                try { Call(e.Value, "Cleanup", null); } catch (Exception ex) { Warn("Parallax quads", ex); }
                drop.Add(e.Key);
            }
            foreach (object k in drop) d.Remove(k);
        }

        static void ParallaxOn()
        {
            if (parallax == null) return;
            ParallaxSaved s = parallax; parallax = null;
            Type loader = T("Parallax.ConfigLoader");
            if (loader != null)
            {
                if (s.Terrain != null && Get(null, "parallaxTerrainBodies", loader) is IDictionary t) t[Kerbin] = s.Terrain;
                if (s.Scatter != null && Get(null, "parallaxScatterBodies", loader) is IDictionary sc) sc[Kerbin] = s.Scatter;
                if (s.Scaled != null && Get(null, "parallaxScaledBodies", loader) is IDictionary sd) sd[Kerbin] = s.Scaled;
            }
            if (s.Mod != null)
            {
                s.Mod.modEnabled = true;
                Set(s.Mod, "hasTerrainShader", s.HadShader);
                try { Call(s.Mod, "DetermineRequirements", null); } catch (Exception e) { Warn("Parallax (its terrain mod)", e); }
            }
            Type eh = T("Parallax.EventHandler");
            if (eh != null) try { Call(null, "RequestLoad", eh, Kerbin, "x"); } catch (Exception e) { Warn("Parallax (loading)", e); }
            Type sm = T("Parallax.ScatterManager");
            object smi = sm != null ? Get(null, "Instance", sm) : null;
            if (smi != null && s.Scatter != null) try { Call(smi, "DominantBodyLoaded", null, Kerbin); } catch (Exception e) { Warn("Parallax scatters (loading)", e); }
        }

        // ---- Kerbal Konstructs ----

        static readonly List<GameObject> kkHidden = new List<GameObject>();
        static readonly List<object> kkSites = new List<object>();
        static readonly List<object> kkFacilities = new List<object>();

        static bool NearKsc(CelestialBody b, Vector3d world)
        {
            if (b.pqsController == null) return false;
            Vector3d d = b.GetRelSurfaceNVector(b.GetLatitude(world), b.GetLongitude(world));
            return Vector3d.Angle(d, KerbinChunk.KscDirection(b)) * Math.PI / 180 < KerbinChunk.ClearRadians;
        }

        static void KkStaticsOff(CelestialBody b)
        {
            Type db = T("KerbalKonstructs.Core.StaticDatabase");
            if (db == null) return;
            if (!(Get(null, "centersByPlanet", db) is IDictionary byPlanet) || !byPlanet.Contains(Kerbin)) return;
            if (!(byPlanet[Kerbin] is IDictionary centers)) return;
            int n = 0;
            foreach (DictionaryEntry e in centers)
            {
                object gc = e.Value;
                if (!(Get(gc, "gameObject") is GameObject go) || go == null || !go.activeSelf) continue;
                if (NearKsc(b, go.transform.position)) continue;
                try { Call(gc, "SetInstancesEnabled", null, false); } catch (Exception ex) { Warn("Kerbal Konstructs statics", ex); }
                go.SetActive(false); kkHidden.Add(go); n++;
                // (and off the list of things to find on its surface)
                if (Get(gc, "pqsCity") is PQSSurfaceObject so && b.pqsSurfaceObjects != null && Array.IndexOf(b.pqsSurfaceObjects, so) >= 0)
                {
                    var l = new List<PQSSurfaceObject>(b.pqsSurfaceObjects); l.Remove(so); b.pqsSurfaceObjects = l.ToArray();
                }
            }
            if (n > 0) Log.Info($"superlaser: {n} of Kerbal Konstructs' groups on Kerbin hidden");
        }

        /// <summary>Kerbal Konstructs' launch sites on Kerbin, but the KSC's, out of its lists (and KSP's facilities).</summary>
        internal static void LaunchSitesOff()
        {
            try
            {
                Type lsm = T("KerbalKonstructs.Core.LaunchSiteManager");
                if (lsm == null) return;
                CelestialBody b = FlightGlobals.GetBodyByName(Kerbin);
                if (!(Get(null, "launchSites", lsm) is IList sites)) return;
                var names = Get(null, "launchSiteNames", lsm) as IList;
                var gone = new List<object>();
                for (int i = sites.Count - 1; i >= 0; i--)
                {
                    object s = sites[i];
                    if (s == null) continue;
                    object body = Get(s, "body");
                    bool onKerbin = (body is CelestialBody cb && cb == b) || (body as string) == Kerbin;
                    if (!onKerbin) continue;
                    string name = Get(s, "LaunchSiteName") as string;
                    if (name == "Runway" || name == "LaunchPad") continue;
                    sites.RemoveAt(i); gone.Add(s); kkSites.Add(s);
                    if (names != null && name != null) names.Remove(name);
                    Log.Info($"superlaser: Kerbal Konstructs' {name} launch site is gone");
                }
                if (gone.Count == 0) return;
                RebuildKkArray(lsm, sites);
                // its facilities, out of KSP's list
                if (PSystemSetup.Instance != null)
                {
                    var keep = new List<PSystemSetup.SpaceCenterFacility>();
                    foreach (PSystemSetup.SpaceCenterFacility f in PSystemSetup.Instance.SpaceCenterFacilities)
                    {
                        bool drop = false;
                        foreach (object s in gone) if (ReferenceEquals(Get(s, "spaceCenterFacility"), f)) drop = true;
                        if (drop) kkFacilities.Add(f); else keep.Add(f);
                    }
                    PSystemSetup.Instance.SpaceCenterFacilities = keep.ToArray();
                }
                // the one chosen: back to the pad
                object cur = null;
                try { cur = Call(null, "getCurrentLaunchSite", lsm); } catch { }
                if (cur != null && gone.Contains(cur))
                    try { Call(null, "setLaunchSite", lsm, Call(null, "GetLaunchSiteByName", lsm, "LaunchPad")); } catch (Exception e) { Warn("Kerbal Konstructs (choosing the pad)", e); }
            }
            catch (Exception e) { Warn("Kerbal Konstructs launch sites", e); }
        }

        static void RebuildKkArray(Type lsm, IList sites)
        {
            FieldInfo all = lsm.GetField("allLaunchSites", Any);
            if (all == null || !all.FieldType.IsArray) return;
            Array arr = Array.CreateInstance(all.FieldType.GetElementType(), sites.Count);
            sites.CopyTo(arr, 0);
            all.SetValue(null, arr);
        }

        static void KkOn()
        {
            foreach (GameObject go in kkHidden) if (go != null) go.SetActive(true);
            bool any = kkHidden.Count > 0 || kkSites.Count > 0;
            kkHidden.Clear();
            Type lsm = T("KerbalKonstructs.Core.LaunchSiteManager");
            if (lsm != null && kkSites.Count > 0 && Get(null, "launchSites", lsm) is IList sites)
            {
                var names = Get(null, "launchSiteNames", lsm) as IList;
                foreach (object s in kkSites)
                {
                    if (sites.Contains(s)) continue;
                    sites.Add(s);
                    if (names != null && Get(s, "LaunchSiteName") is string n && !names.Contains(n)) names.Add(n);
                }
                RebuildKkArray(lsm, sites);
            }
            kkSites.Clear();
            if (PSystemSetup.Instance != null && kkFacilities.Count > 0)
            {
                var l = new List<PSystemSetup.SpaceCenterFacility>(PSystemSetup.Instance.SpaceCenterFacilities);
                foreach (object f in kkFacilities) if (f is PSystemSetup.SpaceCenterFacility sf && !l.Contains(sf)) l.Add(sf);
                PSystemSetup.Instance.SpaceCenterFacilities = l.ToArray();
            }
            kkFacilities.Clear();
            if (any)
            {
                Type kk = T("KerbalKonstructs.KerbalKonstructs");
                object inst = kk != null ? Get(null, "instance", kk) : null;
                if (inst != null) try { Call(inst, "UpdateCache", null); } catch (Exception e) { Warn("Kerbal Konstructs (its cache)", e); }
            }
        }
    }
}
