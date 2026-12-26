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
    /// <item>Scatterer (0.0878 and the volumetric 0.9xx): Kerbin's sky, scattering and ocean unloaded and kept from loading
    /// again (it rebuilds its list every scene, so checked all the time).</item>
    /// <item>EVE (Redux, and the volumetric 3.x, which loads and unloads each body's clouds by distance: Kerbin's handler is
    /// taken off its list): Kerbin's clouds and city lights removed (kept, to put back).</item>
    /// <item>Realistic Volumetric Aurorae: Kerbin's aurora switched off (found by what its components refer to).</item>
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
        static float nextTick; static int ticks;

        static void Warn(string what, Exception e)
        {
            if (warned.Add(what)) Log.Warn($"superlaser: {what} on Kerbin's fragment: {e.GetType().Name}: {e.Message}");
        }

        static readonly Dictionary<string, Type> types = new Dictionary<string, Type>();       // (null: that mod isn't there)
        static Type T(string name) => types.TryGetValue(name, out Type t) ? t : types[name] = Find(name);
        static Type Find(string name)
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
                if (!string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase)) continue;    // (Scatterer renamed its own between versions)
                ParameterInfo[] ps = m.GetParameters();
                if (ps.Length != args.Length) continue;
                bool ok = true;
                for (int i = 0; i < ps.Length && ok; i++) ok = args[i] == null ? !ps[i].ParameterType.IsValueType : ps[i].ParameterType.IsInstanceOfType(args[i]);
                if (ok) return m.Invoke(m.IsStatic ? null : o, args);
            }
            throw new MissingMethodException(t.Name, name);
        }

        /// <summary>Kerbal Konstructs' places but the KSC's (before Kerbin's centre moves: they're told by where they are).</summary>
        internal static void SitesOff(CelestialBody b)
        {
            try { KkStaticsOff(b); } catch (Exception e) { Warn("Kerbal Konstructs statics", e); }
        }

        internal static void Off(CelestialBody b)
        {
            AirOff(b);
            sweepUntil = Time.time + 5;
            try { Sweep(b); } catch (Exception e) { Warn("other mods' objects", e); }
            try { ParallaxOff(b); } catch (Exception e) { Warn("Parallax", e); }
            try { KkStaticsOff(b); } catch (Exception e) { Warn("Kerbal Konstructs statics", e); }
        }

        /// <summary>Every frame while Kerbin's a fragment (does its work a few times a second).</summary>
        internal static void Tick()
        {
            // (as the ship's body changes, some make theirs again: at first, each frame)
            if (Time.time < sweepUntil) try { Sweep(FlightGlobals.GetBodyByName(Kerbin)); } catch (Exception e) { Warn("other mods' objects", e); }
            if (Time.realtimeSinceStartup < nextTick) return;
            nextTick = Time.realtimeSinceStartup + 0.25f;
            if (++ticks % 4 != 0) return;
            try { Sweep(FlightGlobals.GetBodyByName(Kerbin)); } catch (Exception e) { Warn("other mods' objects", e); }
        }

        static float sweepUntil;

        // ---- A body's air: Scatterer's sky and sea, EVE's clouds, its aurora, KSP's own ----

        static readonly HashSet<string> airless = new HashSet<string>();
        sealed class HiddenAir { public string Body; public GameObject Go; }
        static readonly List<HiddenAir> airHidden = new List<HiddenAir>();
        static float nextAir;

        internal static bool Airless(string body) => airless.Contains(body);

        // The blue rim KSP's own planet shader draws round a body (Scatterer leaves it on as it goes): off, and back.
        sealed class Rim { public string Body; public Material Mat; public float Was; }
        static readonly List<Rim> rims = new List<Rim>();
        static readonly List<Material> rimMats = new List<Material>();
        static void RimOff(CelestialBody b)
        {
            Renderer r = b.scaledBody != null ? b.scaledBody.GetComponent<Renderer>() : null;
            if (r == null) return;
            r.GetSharedMaterials(rimMats);
            foreach (Material m in rimMats)
            {
                if (m == null || !m.HasProperty("_rimBlend") || m.GetFloat("_rimBlend") == 0) continue;
                if (!rims.Exists(x => x.Mat == m)) rims.Add(new Rim { Body = b.bodyName, Mat = m, Was = m.GetFloat("_rimBlend") });
                m.SetFloat("_rimBlend", 0);
            }
        }

        /// <summary>Nothing draws this body's air any more (until <see cref="AirOn"/>).</summary>
        internal static void AirOff(CelestialBody b)
        {
            if (b == null) return;
            if (airless.Add(b.bodyName)) Log.Info($"superlaser: {b.bodyName}'s air is switched off");
            nextAir = 0; AirTick();
        }

        /// <summary>Every frame: kept off (other mods make theirs again as the scene or the ship's body changes).</summary>
        internal static void AirTick()
        {
            if (airless.Count == 0) return;
            foreach (string n in airless)
                try
                {
                    CelestialBody b = FlightGlobals.GetBodyByName(n);
                    if (b == null) continue;
                    AuroraOff(b);
                    if (b.afg != null) HideAir(b, b.afg.gameObject, null);
                    RimOff(b);
                }
                catch (Exception e) { Warn("the aurorae", e); }
            if (Time.realtimeSinceStartup < nextAir) return;
            nextAir = Time.realtimeSinceStartup + 0.25f;
            try { Scatterer(); } catch (Exception e) { Warn("Scatterer", e); }
            try { EveOff(); } catch (Exception e) { Warn("EVE", e); }
            try { CloudSearchOff(); } catch (Exception e) { Warn("the explosion mods' search for clouds", e); }
        }

        internal static void AirOn(string body)
        {
            if (!airless.Remove(body)) return;
            try { CloudSearchOn(); } catch (Exception e) { Warn("the explosion mods' search for clouds", e); }
            Log.Info($"superlaser: {body}'s air is back");
            for (int i = airHidden.Count - 1; i >= 0; i--)
                if (airHidden[i].Body == body) { if (airHidden[i].Go != null) airHidden[i].Go.SetActive(true); airHidden.RemoveAt(i); }
            for (int i = rims.Count - 1; i >= 0; i--)
                if (rims[i].Body == body) { if (rims[i].Mat != null) rims[i].Mat.SetFloat("_rimBlend", rims[i].Was); rims.RemoveAt(i); }
            try { ScattererOn(body); } catch (Exception e) { Warn("Scatterer (putting back)", e); }
            try { EveOn(body); } catch (Exception e) { Warn("EVE (putting back)", e); }
        }

        /// <summary>The air of any that weren't destroyed after all (a flight reverted just before).</summary>
        internal static void AirOnUnlessGone()
        {
            foreach (string n in new List<string>(airless)) if (!PlanetKill.IsDestroyed(FlightGlobals.GetBodyByName(n))) AirOn(n);
        }

        static void HideAir(CelestialBody b, GameObject g, string what)
        {
            if (g == null || !g.activeSelf) return;
            if (what != null) Log.Info($"superlaser: {b.bodyName}'s aurora: \"{what}\" off");
            if (!airHidden.Exists(h => h.Go == g)) airHidden.Add(new HiddenAir { Body = b.bodyName, Go = g });
            g.SetActive(false);
        }

        // Volumetric Explosion FX and VFX Reconfigured look through every object in the scene for EVE's clouds every 5 s: with a
        // big ship about, a stutter each time. Where there can't be any (a body that's lost its air, one that never had any, or the
        // Sun, which the ship goes round once Kerbin breaks), once they've looked, they needn't again. At another body they do.
        static readonly string[] CloudSearches = { "VolumetricExplosionFX.Ksp.CloudLayers", "VFXReconfigured.Ksp.CloudLayers" };
        static FieldInfo[] searchNext, searchBody;
        static void CloudSearchOff()
        {
            if (searchNext == null)
            {
                searchNext = new FieldInfo[CloudSearches.Length]; searchBody = new FieldInfo[CloudSearches.Length];
                for (int i = 0; i < CloudSearches.Length; i++)
                {
                    Type t = T(CloudSearches[i]);
                    FieldInfo next = t?.GetField("nextScan", Any), on = t?.GetField("scannedBody", Any);
                    if (next != null && next.FieldType == typeof(float) && on != null && on.FieldType == typeof(string)) { searchNext[i] = next; searchBody[i] = on; }
                }
            }
            for (int i = 0; i < searchNext.Length; i++)
                if (searchNext[i] != null && (float)searchNext[i].GetValue(null) < 1e9f && Cloudless((string)searchBody[i].GetValue(null))) searchNext[i].SetValue(null, 1e9f);
        }
        static bool Cloudless(string body)
        {
            if (string.IsNullOrEmpty(body)) return false;
            if (airless.Contains(body)) return true;
            CelestialBody b = FlightGlobals.GetBodyByName(body);
            return b != null && (!b.atmosphere || b.isStar || b.referenceBody == null || b.referenceBody == b);
        }
        static void CloudSearchOn()
        {
            if (searchNext != null) foreach (FieldInfo f in searchNext) if (f != null) f.SetValue(null, 0f);
        }

        static readonly HashSet<GameObject> swept = new HashSet<GameObject>();
        /// <summary>Whatever other mods hang on Kerbin, whatever their version: anything drawn that's on its scaled body
        /// (atmospheres, clouds, aurorae seen from afar) or on the body itself beside its terrain (clouds, skies close up),
        /// hidden (kept, to put back), but for KSP's terrain and FFW's own.</summary>
        static void Sweep(CelestialBody b)
        {
            if (b == null) return;
            if (b.scaledBody != null) foreach (Transform c in b.scaledBody.transform) SweepOne(c.gameObject, b);
            foreach (Transform c in b.transform)
            {
                if (b.pqsController != null && c.gameObject == b.pqsController.gameObject) continue;
                if (c.GetComponent<PQS>() != null || c.GetComponentInChildren<Renderer>(true) == null) continue;
                SweepOne(c.gameObject, b);
            }
        }

        static void SweepOne(GameObject g, CelestialBody b)
        {
            if (g == null || !g.activeSelf || g.name.StartsWith("FFW")) return;
            if (swept.Add(g)) Log.Info($"superlaser: hid \"{g.name}\" on Kerbin ({DescribeComponents(g)})");
            KerbinChunk.Hide(g);
        }

        static string DescribeComponents(GameObject g)
        {
            var names = new List<string>();
            foreach (Component c in g.GetComponentsInChildren<Component>(true))
                if (c != null && !(c is Transform) && names.Count < 6 && !names.Contains(c.GetType().Name)) names.Add(c.GetType().Name);
            return string.Join(", ", names.ToArray());
        }

        internal static void On()
        {
            swept.Clear();
            try { CloudSearchOn(); } catch (Exception e) { Warn("the explosion mods' search for clouds", e); }
            AirOn(Kerbin);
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
                if (sb == null || !(Get(sb, "celestialBodyName") is string name) || !airless.Contains(name)) continue;
                if (Get(sb, "isFound") is bool found && found) Set(sb, "isFound", false);
                if (Get(sb, "active") is bool on && on)
                {
                    if (manager != null) Call(manager, "unloadEffectsForBody", null, sb);
                    else
                    {
                        object pm = Get(sb, "prolandManager");
                        if (pm is Object po && po != null) { Call(pm, "OnDestroy", null); Object.DestroyImmediate(po); }
                        Set(sb, "prolandManager", null); Set(sb, "active", false);
                    }
                    Log.Info($"superlaser: Scatterer's {name} (sky and ocean) unloaded");
                }
            }
        }

        static void ScattererOn(string body)
        {
            IEnumerable list = ScattererBodies(out _);
            if (list == null) return;
            foreach (object sb in list)
                if (sb != null && (Get(sb, "celestialBodyName") as string) == body && Get(sb, "transform") != null) Set(sb, "isFound", true);
        }

        static void ScattererCloudsChanged()
        {
            Type t = T("Scatterer.Scatterer");
            object inst = t != null ? Get(null, "Instance", t) : null;
            if (inst != null) try { Call(inst, "TriggerOnCloudReapplied", null); } catch (Exception e) { Warn("Scatterer (EVE's clouds)", e); }
        }

        // ---- EVE ----

        static readonly List<KeyValuePair<IList, object>> eveOff = new List<KeyValuePair<IList, object>>();
        static readonly string[] EveManagers = { "Atmosphere.CloudsManager", "Atmosphere.AtmosphereManager", "CityLights.CityLightsManager" };

        // The volumetric EVE's per-body cloud handlers: Kerbin's unloaded and off the list (else it loads its clouds again,
        // and trips over the ones taken from it).
        static readonly List<object> eveHandlersOff = new List<object>();

        static IList EveHandlers(out object manager)
        {
            Type t = T("Atmosphere.CloudsManager");
            manager = t != null ? Get(null, "instance", t) : null;
            return manager != null ? Get(manager, "celestialBodyCloudsHandlers") as IList : null;
        }

        static string HandlerOf(object h) => h != null && Get(h, "celestialBody") is CelestialBody b && b != null ? b.bodyName : "";

        static void EveHandlerOff()
        {
            IList handlers = EveHandlers(out object manager);
            if (handlers == null) return;
            for (int i = handlers.Count - 1; i >= 0; i--)
            {
                object h = handlers[i];
                string of = HandlerOf(h);
                if (!airless.Contains(of)) continue;
                handlers.RemoveAt(i); eveHandlersOff.Add(h);
                if (!(Get(h, "isLoaded") is bool loaded) || !loaded) continue;
                Call(h, "UnloadBody", null, EveList("Atmosphere.CloudsManager"));
                Log.Info($"superlaser: EVE's {of} clouds unloaded");
                try { Call(manager, "PostApplyConfigNodes", null); } catch (Exception e) { Warn("EVE (after its clouds)", e); }    // (tells Scatterer)
            }
        }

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

        static string BodyOf(object o) => Get(o, "body") as string ?? "";

        static void EveOff()
        {
            EveHandlerOff();
            bool any = false; int old = eveOff.Count;
            foreach (string m in EveManagers)
            {
                IList list = EveList(m);
                if (list == null) continue;
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    object o = list[i];
                    if (o == null || !airless.Contains(BodyOf(o))) continue;
                    list.RemoveAt(i);      // (first: EVE's own clean-up mustn't remove it a second time)
                    try { Call(o, "Remove", null); } catch (Exception e) { Warn("EVE (" + m + ")", e); }
                    // (it's made them again since, in the main menu: those are the ones to put back, not the first as well)
                    for (int k = old - 1; k >= 0; k--)
                    {
                        if (eveOff[k].Key != list || BodyOf(eveOff[k].Value) != BodyOf(o)) continue;
                        if (eveOff[k].Value is Component c && c != null) Object.Destroy(c.gameObject);
                        eveOff.RemoveAt(k); old--;
                    }
                    eveOff.Add(new KeyValuePair<IList, object>(list, o));
                    any = true;
                }
            }
            if (any) { Log.Info("superlaser: EVE's clouds and city lights removed there"); ScattererCloudsChanged(); }
        }

        static void EveOn(string body)
        {
            bool any = false;
            for (int i = eveOff.Count - 1; i >= 0; i--)
            {
                IList list = eveOff[i].Key; object o = eveOff[i].Value;
                bool dead = o is Object uo && uo == null;
                if (!dead && BodyOf(o) != body) continue;
                eveOff.RemoveAt(i); any = true;
                bool there = false;
                foreach (object x in list) if (x != null && BodyOf(x) == body) { there = true; break; }    // (EVE made them again: back in the main menu)
                if (dead || there) { if (o is Component c && c != null) Object.Destroy(c.gameObject); continue; }
                try { Call(o, "Apply", null); } catch (Exception e) { Warn("EVE (putting back)", e); continue; }
                back.Add(new KeyValuePair<IList, object>(list, o));      // (listed after: the others of this body aren't "there" yet)
            }
            foreach (var kv in back) kv.Key.Add(kv.Value);
            back.Clear();
            if (any) ScattererCloudsChanged();
            IList handlers = EveHandlers(out _);
            for (int i = eveHandlersOff.Count - 1; i >= 0; i--)
            {
                object mine = eveHandlersOff[i];
                if (HandlerOf(mine) != body) continue;
                eveHandlersOff.RemoveAt(i);
                bool there = false;
                if (handlers != null) foreach (object h in handlers) there |= HandlerOf(h) == body;
                if (handlers != null && !there) handlers.Add(mine);    // (it loads its clouds itself, next time round)
            }
        }
        static readonly List<KeyValuePair<IList, object>> back = new List<KeyValuePair<IList, object>>();

        // ---- Realistic Volumetric Aurorae ----

        // Its objects for Kerbin, by the names it gives them (each does its own drawing, and stops with its object): in
        // flight, from afar, and in the tracking station. The other planets' aurorae, and the parts that run them all, stay.
        static void AuroraOff(CelestialBody b)
        {
            foreach (Transform t in new[] { b.transform.Find("RVA_" + b.bodyName), b.transform.Find("RVA_distantLocal_" + b.bodyName), b.scaledBody != null ? b.scaledBody.transform.Find("RVA_scaled_" + b.bodyName) : null })
                if (t != null) HideAir(b, t.gameObject, t.name);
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
            if (smi != null && scatter != null && scatter.Contains(Kerbin) && ParallaxHere())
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

        // Whether it's Kerbin that Parallax has out now: told that Kerbin's come or gone while it isn't, it clears or mixes up the scatters
        // of the body that is. (Not Kerbin: it loads it itself, on getting there.)
        static bool ParallaxHere()
        {
            Type t = T("Parallax.Harmony_Patches.PQSStartPatch");
            return t == null || !(Get(null, "currentLoadedBody", t) is string at) || at.Length == 0 || at == Kerbin;
        }

        // 6. (and each scene) not its current body
        static void KeepParallaxOffBody(CelestialBody b)
        {
            Type eh = T("Parallax.EventHandler");
            if (eh == null) return;
            object cur = Get(null, "currentParallaxBody", eh);
            if (cur == null) return;
            if ((cur is CelestialBody cb && cb == b) || (cur is string s && s == Kerbin) || (Get(cur, "bodyName") as string) == Kerbin)
                eh.GetField("currentParallaxBody", Any)?.SetValue(null, null);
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
            if (eh != null && ParallaxHere()) try { Call(null, "RequestLoad", eh, Kerbin, "x"); } catch (Exception e) { Warn("Parallax (loading)", e); }
            Type sm = T("Parallax.ScatterManager");
            object smi = sm != null ? Get(null, "Instance", sm) : null;
            if (smi != null && s.Scatter != null && ParallaxHere()) try { Call(smi, "DominantBodyLoaded", null, Kerbin); } catch (Exception e) { Warn("Parallax scatters (loading)", e); }
        }

        // ---- Kerbal Konstructs ----

        static readonly List<GameObject> kkHidden = new List<GameObject>();
        static readonly List<object> kkSites = new List<object>();
        static readonly List<object> kkFacilities = new List<object>();

        static bool NearKsc(CelestialBody b, Vector3d world)
        {
            if (b.pqsController == null) return false;
            return Vector3d.Angle(KerbinChunk.OldDirection(b, world), KerbinChunk.KscDirection(b)) * Math.PI / 180 < KerbinChunk.ClearRadians;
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
                }
                if (gone.Count == 0) return;
                Log.Info($"superlaser: {gone.Count} of Kerbal Konstructs' launch sites are gone");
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
