using System;
using System.Collections.Generic;
using FarFutureWeaponry.Core;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// The superlaser's firing console (the dish's "Firing console" button): a column for each tributary beam, with what
    /// it's made of and what it draws above a red toggle switch and a fader. The switch turns the beam on (the tributaries
    /// meet in a small sphere, on standby); the fader sets its power through its power modulators (with none, it only shows
    /// it). Once every beam switched on has got to the sphere, the fire button lights: pressed, the sphere builds up and
    /// the main beam fires for <see cref="Convergence.ShotSeconds"/> (or until a tributary runs out of charge or
    /// overheats), then thins away, and every tributary shuts down (their switches drop back off).
    /// <para>A tributary beam is everything that feeds one: generators whose beams go into the same mergers are one
    /// beam (one switch, the fader over all their modulators).</para>
    /// <para>The ship's accumulators have one switch between them all, in a column of its own with what they hold together:
    /// none has a column or a switch of its own (their beams still count towards the shot, and the MASTER fader sets any
    /// modulators on them).</para>
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class SuperlaserConsole : MonoBehaviour
    {
        static SuperlaserConsole instance;
        static Vessel shown;
        static Rect window = new Rect(160, 120, 0, 0);
        const int WindowId = 0x5F1C0A;
        const string LockId = "FFWSuperlaserConsole";

        public static bool IsOpenFor(Vessel v) => v != null && shown == v;

        /// <summary>Opens the console for this ship, or closes it if it's open for it.</summary>
        public static void Toggle(Vessel v)
        {
            if (v == null) return;
            if (shown == v) { shown = null; return; }
            shown = v;
            if (instance != null) { instance.channels.Clear(); instance.nextBuild = 0; }
        }

        // ---- One tributary beam ----

        sealed class Channel
        {
            public readonly List<ModuleFFWBeamGenerator> Gens = new List<ModuleFFWBeamGenerator>();
            public readonly List<ModuleFFWCrystal> Crystals = new List<ModuleFFWCrystal>();
            public readonly Dictionary<ModuleFFWModulator, double> Open = new Dictionary<ModuleFFWModulator, double>();   // modulator -> what it would let through with the fader up
            public readonly List<ModuleFFWModulator> Mods = new List<ModuleFFWModulator>();
            public double Power, Unheld, Draw, HeatMW;
            public bool On, WasOn, Meeting, Overheated, Pulling, Firing;
            public ModuleFFWAccumulator Fills;         // it fills this accumulator
            public readonly List<ModuleFFWBeamGenerator> Emitters = new List<ModuleFFWBeamGenerator>();   // its generators: none if it's only accumulators'
            public int Number;                         // as the console counts them (0: only accumulators', not shown)
            public bool EmitterOn;
            public string Heat = "";
            public float Fader = 1, ShownFader = 1, LastTick = -1;
            public long Key;
            public readonly List<string> Problems = new List<string>();
            public double CrystalSafe = 1;
        }

        readonly List<Channel> channels = new List<Channel>(), columns = new List<Channel>();     // (columns: those with a generator, shown)
        float nextBuild, nextRead;
        int dragging = -1;      // the fader being moved: a beam's, or Master (-2)
        const int Master = -2;
        Vector2 scroll;
        bool locked;

        void Awake() { instance = this; }

        void OnDestroy()
        {
            if (instance == this) instance = null;
            InputLockManager.RemoveControlLock(LockId);
            foreach (Texture2D t in textures) if (t != null) Destroy(t);
        }

        void Update()
        {
            if (shown == null) return;
            if (shown != FlightGlobals.ActiveVessel || shown.packed && !shown.loaded) { shown = null; channels.Clear(); return; }
            if (dragging != -1 && !Input.GetMouseButton(0)) { dragging = -1; Sound("consoleTick", 0.5f); }   // (let go, even off the window)
            if (Time.time >= nextBuild) { nextBuild = Time.time + 1; Build(); }
            if (Time.time >= nextRead) { nextRead = Time.time + 0.25f; Read(); }
            // a switch thrown by itself (the shot over, a beam out of charge): it clacks back off
            foreach (Channel c in channels)
            {
                c.On = c.EmitterOn = false;
                foreach (var g in c.Gens) if (g != null && g.On) c.On = true;
                foreach (var g in c.Emitters) if (g != null && g.On) c.EmitterOn = true;
                if (c.EmitterOn != c.WasOn) { if (!c.EmitterOn) Sound("consoleSwitch", 0.6f); c.WasOn = c.EmitterOn; }
            }
            bool any = false; foreach (ModuleFFWAccumulator a in Stores) if (a != null && a.On) any = true;
            if (any != storesOn) { if (!any) Sound("consoleSwitch", 0.6f); storesOn = any; }
        }

        // The ship's tributary beams: its generators whose beams leave a tributary array, joined where they share a merger.
        void Build()
        {
            var gens = new List<ModuleFFWBeamGenerator>();
            foreach (Part p in shown.parts)
                foreach (ModuleFFWBeamGenerator g in p.FindModulesImplementing<ModuleFFWBeamGenerator>())
                    if (g.EndsAtTributaryArray || g.Fills != null && !(g is ModuleFFWAccumulator)) gens.Add(g);
            var group = new int[gens.Count];
            for (int i = 0; i < group.Length; i++) group[i] = i;
            int Root(int i) { while (group[i] != i) i = group[i] = group[group[i]]; return i; }
            var byMerger = new Dictionary<Part, int>();
            for (int i = 0; i < gens.Count; i++)
                foreach (Part m in gens[i].Mergers())
                {
                    if (byMerger.TryGetValue(m, out int j)) group[Root(i)] = Root(j);
                    else byMerger[m] = i;
                }
            var old = new Dictionary<long, Channel>();
            foreach (Channel c in channels) old[c.Key] = c;
            channels.Clear();
            var at = new Dictionary<int, Channel>();
            for (int i = 0; i < gens.Count; i++)
            {
                int r = Root(i);
                if (!at.TryGetValue(r, out Channel c)) { at[r] = c = new Channel(); channels.Add(c); }
                c.Gens.Add(gens[i]);
                if (!(gens[i] is ModuleFFWAccumulator)) c.Emitters.Add(gens[i]);
            }
            foreach (Channel c in channels)
            {
                c.Key = long.MaxValue;
                foreach (var g in c.Gens) c.Key = Math.Min(c.Key, (long)g.part.flightID);
                if (old.TryGetValue(c.Key, out Channel was)) { c.WasOn = was.WasOn; c.ShownFader = was.ShownFader; c.LastTick = was.LastTick; }
            }
            channels.Sort((a, b) => a.Key.CompareTo(b.Key));
            columns.Clear();
            foreach (Channel c in channels) if (c.Emitters.Count > 0) { columns.Add(c); c.Number = columns.Count; }
            Read();
        }

        void Read()
        {
            // how full the flux dampeners are (the Graviolium in their own tanks)
            double grav = 0, gravMax = 0;
            foreach (ModuleFFWDampener d in ShipIndex.Of(shown).Dampeners)
                if (d != null)
                    foreach (PartResource res in d.part.Resources) if (res.resourceName == "Graviolium") { grav += res.amount; gravMax += res.maxAmount; }
            damped = gravMax > 0 ? (float)(grav / gravMax) : -1;
            foreach (Channel c in channels)
            {
                c.Crystals.Clear(); c.Open.Clear(); c.Mods.Clear();
                c.Power = c.Unheld = c.Draw = c.HeatMW = 0;
                c.Fills = null;
                c.Meeting = true; c.Overheated = c.Pulling = c.Firing = false; c.Heat = "";
                bool anyOn = false;
                foreach (ModuleFFWBeamGenerator g in c.Gens)
                {
                    if (g == null) continue;
                    if (!(g is ModuleFFWAccumulator) && g.Fills != null) c.Fills = g.Fills;
                    foreach (ModuleFFWCrystal k in g.Crystals()) if (!c.Crystals.Contains(k)) c.Crystals.Add(k);
                    foreach (ModuleFFWModulator m in g.PowerModulators()) if (!c.Mods.Contains(m)) c.Mods.Add(m);
                    c.Power += g.OwnPower; c.Draw += g.ChargePerSecond; c.HeatMW += g.HeatMW;
                    c.Unheld += g.Unheld(c.Open);
                    if (g.On) { anyOn = true; if (!g.Meeting) c.Meeting = false; }
                    c.Overheated |= g.IsOverheated; c.Pulling |= g.PullingBack; c.Firing |= g.Firing;
                    if (c.Heat.Length == 0) c.Heat = g.HeatText;
                }
                if (!anyOn) c.Meeting = false;
                c.Fader = c.Unheld > 0 ? Mathf.Clamp01((float)(c.Power / c.Unheld)) : 1;
                // (a cracked crystal's power never stays still: its fader is where it was set, not where its power is)
                if (c.Crystals.Exists(k => k.Cracked) && c.Open.Count > 0)
                {
                    float sum = 0; foreach (var kv in c.Open) sum += kv.Key.Cap <= 0 ? 1 : Mathf.Clamp01((float)(kv.Key.Cap / kv.Value));
                    c.Fader = sum / c.Open.Count;
                }
                if (dragging == -1) c.ShownFader = c.Fader;
                c.Problems.Clear(); c.CrystalSafe = 1;
                foreach (ModuleFFWBeamGenerator g in c.Gens)
                {
                    if (g == null) continue;
                    List<string> found = g.Problems(out double safe);
                    foreach (string s in found) if (!c.Problems.Contains(s)) c.Problems.Add(s);
                    c.CrystalSafe = Math.Min(c.CrystalSafe, safe);
                }
            }
            Warnings();
        }

        // ---- What would go wrong ----

        readonly List<string> warnings = new List<string>();

        void Warnings()
        {
            warnings.Clear();
            ShipIndex ix = ShipIndex.Of(shown);
            ModuleFFWDish dish = null;
            foreach (ModuleFFWDish d in ix.Dishes) if (d != null) { dish = d; break; }
            if (channels.Count == 0 && Stores.Count > 0) return;
            if (channels.Count == 0)
            {
                if (ix.Generators.Count == 0) warnings.Add("No superlaser generator");
                else if (ix.Tributaries.Count == 0) warnings.Add("No tributary targeting array: the ship's beams are fired from their own generators, not from here");
                else warnings.Add("No generator's beam reaches a tributary targeting array: something's in its way, or the parts aren't lined up");
                if (dish == null) warnings.Add("No focusing dish");
                return;
            }
            int main = channels.FindAll(c => c.Fills == null).Count;
            double total = 0; foreach (Channel c in channels) if (c.Fills == null) total += c.Power;
            if (main == 0) { }
            else if (dish == null)
                warnings.Add(main > 1 ? "No focusing dish: the tributaries can't combine into a main beam (aligned, they scatter into random beams)" :
                                                  "No focusing dish: the beam can't be fired as a main beam");
            else if (total > dish.maxPower)
                warnings.Add($"The dish is over its limit ({total:N0} of {dish.maxPower:N0}): it overheats, and breaks. Safe up to {100 * dish.maxPower / total:0}% of this power (the MASTER fader)");
            foreach (Channel c in columns)
            {
                if (c.CrystalSafe < 0.999)
                    warnings.Add($"Beam {c.Number}: too much power for its crystal: it wears out. Safe up to {100 * c.Fader * c.CrystalSafe:0}% on its fader");
                foreach (string s in c.Problems) warnings.Add($"Beam {c.Number}: {s}");
            }
            // (the accumulators': each thing once, however many it's true of)
            double safe = 1;
            foreach (Channel c in channels)
            {
                if (c.Emitters.Count > 0) continue;
                safe = Math.Min(safe, c.CrystalSafe);
                foreach (string s in c.Problems) { string all = $"Accumulators: {s}"; if (!warnings.Contains(all)) warnings.Add(all); }
            }
            if (safe < 0.999) warnings.Add($"Accumulators: too much power for a crystal: it wears out. Safe at {100 * safe:0}% of their output");
        }

        // The fader moved: each of the beam's modulators lets through this share of what it would with the fader up (so never over
        // the limit in its own menu, which the console leaves alone).
        void SetPower(Channel c, float share)
        {
            foreach (var kv in c.Open)
                kv.Key.consolePower = share >= 0.995f ? 0 : Mathf.Max(1, (float)(kv.Value * share));
        }

        // ---- Drawing ----

        void OnGUI()
        {
            if (shown == null || !HighLogic.LoadedSceneIsFlight) { Lock(false); return; }
            if (switchOff == null) MakeTextures();
            float scale = GameSettings.UI_SCALE;
            int cols = Mathf.Min(columns.Count, 6) + (Stores.Count > 0 ? 1 : 0);
            float w = Mathf.Max(cols, 2) * ColW + 24, h = (channels.Count > 0 ? 560 : cols > 0 ? 404 : 90) + WarningsHeight(w);
            window.width = w; window.height = h;
            window.x = Mathf.Clamp(window.x, 0, Mathf.Max(0, Screen.width / scale - w));
            window.y = Mathf.Clamp(window.y, 0, Mathf.Max(0, Screen.height / scale - h));
            Matrix4x4 keep = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            GUI.skin = HighLogic.Skin;
            window = GUI.Window(WindowId, window, Draw, "Superlaser Firing Console");
            if (info)
            {
                infoRect.width = 300; infoRect.height = 230;
                if (infoRect.x < 0) infoRect.position = new Vector2(window.xMax + 6, window.y);
                infoRect.x = Mathf.Clamp(infoRect.x, 0, Mathf.Max(0, Screen.width / scale - infoRect.width));
                infoRect.y = Mathf.Clamp(infoRect.y, 0, Mathf.Max(0, Screen.height / scale - infoRect.height));
                infoRect = GUI.Window(WindowId + 1, infoRect, Info, "Power to destroy");
            }
            GUI.matrix = keep;
            if (Event.current.type == EventType.Repaint)
            {
                var mouse = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
                Lock(new Rect(window.position * scale, window.size * scale).Contains(mouse) || info && new Rect(infoRect.position * scale, infoRect.size * scale).Contains(mouse));
            }
        }

        void Lock(bool on)
        {
            if (on == locked) return;
            locked = on;
            if (on) InputLockManager.SetControlLock(ControlTypes.CAMERACONTROLS, LockId);
            else InputLockManager.RemoveControlLock(LockId);
        }

        const float ColW = 168, InfoH = 150;

        void Draw(int id)
        {
            if (GUI.Button(new Rect(window.width - 26, 4, 20, 20), "×")) { shown = null; return; }
            if (GUI.Button(new Rect(window.width - 50, 4, 20, 20), "i")) { info = !info; infoRect.x = -1; }
            Convergence.Phase phase = Convergence.State(shown, out int met, out float left);
            bool busy = phase == Convergence.Phase.Charging || phase == Convergence.Phase.Firing || phase == Convergence.Phase.Ending;
            Styles();
            if (channels.Count == 0 && Stores.Count == 0)
            {
                GUI.Label(new Rect(12, 40, window.width - 24, 60), "No tributary beams: no generator's beam leaves a tributary targeting array.", dimWrap);
                if (WarningsHeight(window.width) > 0) DrawWarnings(new Rect(12, 80, window.width - 24, WarningsHeight(window.width) - 4));
                GUI.DragWindow();
                return;
            }
            float beams = Mathf.Min(columns.Count, 6) * ColW, wide = beams + (Stores.Count > 0 ? ColW : 0), left0 = 12 + Mathf.Max(0, (window.width - 24 - wide) / 2);
            if (columns.Count > 0)
            {
                Rect view = new Rect(left0, 30, beams, 370);
                Rect inner = new Rect(0, 0, columns.Count * ColW, columns.Count > 6 ? 352 : 368);
                scroll = GUI.BeginScrollView(view, scroll, inner);
                for (int i = 0; i < columns.Count; i++) Column(i, columns[i], new Rect(i * ColW, 0, ColW - 8, 365), busy);
                GUI.EndScrollView();
            }
            if (Stores.Count > 0) StoreColumn(new Rect(left0 + beams, 30, ColW - 8, 365), busy);
            float wh = WarningsHeight(window.width);
            if (wh > 0) DrawWarnings(new Rect(12, 404, window.width - 24, wh - 4));
            if (channels.Count > 0) Footer(new Rect(12, 404 + wh, window.width - 24, 150), phase, left, busy);
            GUI.DragWindow(new Rect(0, 0, window.width, 26));
        }

        float WarningsHeight(float w)
        {
            if (warnings.Count == 0 || text == null) return warnings.Count == 0 ? 0 : 22 + 18 * warnings.Count;
            float h = 26;
            foreach (string s in warnings) h += warnWrap.CalcHeight(new GUIContent(s), w - 44) + 2;
            return Mathf.Min(h, 260);
        }

        void DrawWarnings(Rect r)
        {
            GUI.Box(r, "");
            GUI.Label(new Rect(r.x + 8, r.y + 3, r.width - 16, 18), $"WARNINGS ({warnings.Count})", warnLeft);
            float y = r.y + 22;
            foreach (string s in warnings)
            {
                float h = warnWrap.CalcHeight(new GUIContent(s), r.width - 20);
                if (y + h > r.yMax) { GUI.Label(new Rect(r.x + 8, y, r.width - 16, 16), "…", warnWrap); break; }
                GUI.Label(new Rect(r.x + 10, y, r.width - 20, h), s, warnWrap);
                y += h + 2;
            }
        }

        // ---- The ship's accumulators: one switch for them all ----

        static readonly List<ModuleFFWAccumulator> none = new List<ModuleFFWAccumulator>();
        List<ModuleFFWAccumulator> Stores => ShipIndex.Of(shown)?.Accumulators ?? none;
        bool storesOn;

        static bool CanGive(ModuleFFWAccumulator a) => a.Stored > 0 && a.Output > 0 && !a.PullingBack;

        void StoreColumn(Rect r, bool busy)
        {
            int count = 0, on = 0, can = 0, held = 0; bool pulling = false, array = false;
            double stored = 0, output = 0, ec = 0, fill = 0, contained = 1, lasts = double.MaxValue;
            string bomb = null;
            foreach (ModuleFFWAccumulator a in Stores)
            {
                if (a == null) continue;
                count++; if (a.On) on++; if (CanGive(a)) can++;
                pulling |= a.PullingBack; array |= a.EndsAtTributaryArray;
                output += a.Output; fill += a.FillRate;
                if (a.Stored <= 1) continue;
                held++; stored += a.Stored; ec += a.ContainEC; contained = Math.Min(contained, a.Contained);
                if (a.Output > 0) lasts = Math.Min(lasts, a.Stored / a.Output);
                // (going off on the body it's at, this one would destroy it)
                CelestialBody b = a.vessel != null ? a.vessel.mainBody : null;
                if (bomb == null && b != null && PlanetKill.CanDestroy(b, out _) && a.Stored >= Core.BombBurst.Needs(Core.Superlaser.PowerToDestroy(b.Mass))) bomb = b.displayName.LocalizeRemoveGender();
            }
            GUI.Box(new Rect(r.x, r.y, r.width, InfoH), "");
            float y = r.y + 4;
            GUI.Label(new Rect(r.x + 6, y, r.width - 12, 18), count > 1 ? $"ACCUMULATORS ({count})" : "ACCUMULATOR", head); y += 22;
            Line(r, ref y, "Stored", ModuleFFWAccumulator.Amount(stored));
            Line(r, ref y, "Output", ModuleFFWAccumulator.Amount(output));
            Line(r, ref y, "Lasts", lasts < double.MaxValue ? $"{lasts:0.#} s" : "-");
            Line(r, ref y, "Uses", $"{ec:N0} EC/s");
            if (fill > 0) Line(r, ref y, "Filling", $"+{ModuleFFWAccumulator.Amount(fill)}/s");
            y = r.y + InfoH - 38;
            if (held > 0 && contained < 0.95) GUI.Label(new Rect(r.x + 6, y, r.width - 12, 34), $"CONTAINMENT {contained:P0}: not enough EC", warnWrap);
            else if (bomb != null) GUI.Label(new Rect(r.x + 6, y, r.width - 12, 34), $"holds enough to be a bomb for {bomb}", dimWrap);

            // (a shot under way can't be cut off, as with the beams' own switches)
            bool canSwitch = !(busy && array) && (on > 0 || can > 0);
            if (Switch(new Rect(r.center.x - 26, r.y + InfoH + 34, 52, 88), on > 0, canSwitch))
            {
                bool to = on == 0;
                foreach (ModuleFFWAccumulator a in Stores) if (a != null && (to ? CanGive(a) : a.On)) a.SetManual(to);
                storesOn = to;
            }
            string state = on > 0 ? (count > 1 ? $"{on} of {count} on" : "on") : pulling ? "pulling back" : held == 0 ? "empty" : can == 0 ? "no output set" : "off";
            GUI.Label(new Rect(r.x, r.y + InfoH + 144, r.width, 18), state, dimMid);
        }

        // A switch with its lamps: true as it's thrown.
        bool Switch(Rect sw, bool on, bool can)
        {
            GUI.Label(new Rect(sw.x - 6, sw.y - 22, sw.width + 12, 18), "ON", on ? lampOn : lampOff);
            GUI.DrawTexture(sw, on ? switchOn : switchOff);
            GUI.Label(new Rect(sw.x - 6, sw.yMax + 2, sw.width + 12, 18), "OFF", on ? lampOff : dim2);
            if (Event.current.type != EventType.MouseDown || Event.current.button != 0 || !sw.Contains(Event.current.mousePosition)) return false;
            if (can) Sound("consoleSwitch"); else Sound("consoleDenied", 0.7f);
            Event.current.Use();
            return can;
        }

        // ---- The power to destroy a planet or moon ----

        bool info, pickOpen;
        Rect infoRect = new Rect(-1, 0, 300, 230);
        string picked;
        Vector2 pickScroll;

        void Info(int id)
        {
            if (GUI.Button(new Rect(infoRect.width - 26, 4, 20, 20), "×")) { info = false; return; }
            var bodies = new List<CelestialBody>();
            foreach (CelestialBody b in FlightGlobals.Bodies) if (b != null && b.orbit != null && b.referenceBody != null && b.referenceBody != b) bodies.Add(b);
            if (bodies.Count == 0) return;
            CelestialBody sel = bodies.Find(b => b.bodyName == picked);
            if (sel == null) { sel = shown != null && bodies.Contains(shown.mainBody) ? shown.mainBody : bodies[0]; picked = sel.bodyName; }
            double unheld = 0, now = 0;
            foreach (Channel c in channels) if (c.Fills == null) { now += c.Power; unheld += c.Unheld; }
            double need = FarFutureWeaponry.Core.Superlaser.PowerToDestroy(sel.Mass);
            if (PlanetKill.IsDestroyed(sel) && sel.bodyName == PlanetKill.Home) need = 0;
            float y = 30;
            GUI.Label(new Rect(12, y, 80, 20), "Planet:", text);
            if (GUI.Button(new Rect(80, y - 2, infoRect.width - 92, 22), sel.displayName.LocalizeRemoveGender() + "  ▾")) pickOpen = !pickOpen;
            y += 28;
            if (pickOpen)
            {
                Rect view = new Rect(80, y, infoRect.width - 92, 150), inner = new Rect(0, 0, view.width - 18, bodies.Count * 22);
                pickScroll = GUI.BeginScrollView(view, pickScroll, inner);
                for (int i = 0; i < bodies.Count; i++)
                    if (GUI.Button(new Rect(0, i * 22, inner.width, 21), bodies[i].displayName.LocalizeRemoveGender())) { picked = bodies[i].bodyName; pickOpen = false; }
                GUI.EndScrollView();
                GUI.DragWindow(new Rect(0, 0, infoRect.width, 26));
                return;
            }
            string why = null;
            bool can = PlanetKill.CanDestroy(sel, out why);
            Line(new Rect(0, 0, infoRect.width - 12, 0), ref y, "Needs", need > 0 ? $"{need:N0}" : "-");
            Line(new Rect(0, 0, infoRect.width - 12, 0), ref y, "Set now", $"{now:N0}");
            Line(new Rect(0, 0, infoRect.width - 12, 0), ref y, "At full", $"{unheld:N0}");
            y += 6;
            string verdict;
            GUIStyle st = text;
            if (!can) { verdict = $"Can't be destroyed: {why}."; st = warnWrap; }
            else if (now >= need) { verdict = "Enough power to destroy it" + (sel.bodyName == PlanetKill.Home ? " (it breaks, leaving a fragment round the KSC)." : GasGiant.Is(sel) ? " (its gas is blown off, leaving its core)." : ChunkBodies.Breaks(sel.bodyName) ? $" (it breaks into {Core.ChunkPlan.Of(sel.bodyName).Shares.Length} pieces)." : "."); st = readyWrap; }
            else if (unheld >= need) verdict = $"Enough at full power: raise the faders to {100 * need / Math.Max(unheld, 1):0}% or more.";
            else { verdict = $"Not enough: {need - unheld:N0} more power needed at full power."; st = warnWrap; }
            GUI.Label(new Rect(12, y, infoRect.width - 24, 60), verdict, st);
            y += 44;
            GUI.Label(new Rect(12, y, infoRect.width - 24, 40), "(Only the main beam, combined at a dish from aligned tributaries, can destroy a planet.)", dimWrap);
            GUI.DragWindow(new Rect(0, 0, infoRect.width, 26));
        }

        float damped = -1;     // Gravitational Stability: how full the ship's flux dampeners are of Graviolium (-1: none)

        void Column(int i, Channel c, Rect r, bool busy)
        {
            GUI.Box(new Rect(r.x, r.y, r.width, InfoH), "");
            float y = r.y + 4;
            GUI.Label(new Rect(r.x + 6, y, r.width - 12, 18), $"BEAM {c.Number}" + (c.Gens.Count > 1 ? $"  ({c.Gens.Count} merged)" : ""), head); y += 19;
            if (c.Crystals.Count == 0) { GUI.Label(new Rect(r.x + 6, y, r.width - 12, 16), "no crystal", dim); y += 16; }
            int shownCrystals = 0;
            foreach (ModuleFFWCrystal k in c.Crystals)
            {
                if (++shownCrystals > 3) { GUI.Label(new Rect(r.x + 6, y, r.width - 12, 16), $"+ {c.Crystals.Count - 3} more", dim); y += 16; break; }
                Color was = GUI.color; GUI.color = k.Colour;
                GUI.DrawTexture(new Rect(r.x + 6, y + 4, 9, 9), Texture2D.whiteTexture);
                GUI.color = was;
                GUI.Label(new Rect(r.x + 19, y, r.width - 25, 16), $"{Short(k.crystalTitle)} {(k.Cracked ? $"×{k.Now:0.0}" : k.Times)}", text); y += 16;
            }
            y = Mathf.Max(y, r.y + 72);
            Line(r, ref y, "Power", $"{c.Power:N0}");
            Line(r, ref y, "Draw", $"{c.Draw:0.#} charge/s");
            Line(r, ref y, "Heat", $"{c.HeatMW:0.#} MW");
            GUI.Label(new Rect(r.x + 6, y, r.width - 12, 16), "Gravitational Stability", dim);
            GUI.Label(new Rect(r.x + 6, y, r.width - 12, 16), damped < 0 ? "—" : $"{damped:P0}", damped >= 0 && damped < 0.25f ? warnRight : right);
            y += 16;

            // the switch
            Rect sw = new Rect(r.x + 14, r.y + InfoH + 34, 52, 88);
            if (Switch(sw, c.EmitterOn, !busy && !c.Pulling && !(c.Overheated && !c.EmitterOn)))
            {
                bool on = !c.EmitterOn;
                foreach (var g in c.Emitters) if (g != null) g.SetManual(on);
                c.EmitterOn = c.WasOn = on; if (on) c.On = true;
            }
            string state = c.Overheated ? "OVERHEATED" : c.Pulling ? "pulling back" : !c.EmitterOn ? "off" : !c.Firing ? "starting" : c.Fills != null ? (c.Meeting ? "filling an accumulator" : "on its way") : c.Meeting ? "at the sphere" : "on its way";
            GUI.Label(new Rect(r.x, sw.yMax + 22, 80, 34), state, c.Overheated ? warn : dim);

            // the fader
            Rect track = new Rect(r.x + r.width - 62, r.y + InfoH + 12, 40, 196);
            Fader(i, c, track);
        }

        void Fader(int i, Channel c, Rect track)
        {
            bool has = c.Open.Count > 0;
            GUI.DrawTexture(track, faderTrack);
            // its level: lit marks up the side
            float level = c.Firing ? c.Fader : 0;
            int marks = 16;
            for (int k = 0; k < marks; k++)
            {
                float f = (k + 0.5f) / marks;
                Rect led = new Rect(track.xMax + 2, track.yMax - 10 - (k + 1) * (track.height - 20) / marks + 1, 6, (track.height - 20) / marks - 2);
                Color was = GUI.color;
                GUI.color = f <= level ? (f > 0.85f ? new Color(1, 0.3f, 0.2f) : f > 0.6f ? new Color(1, 0.75f, 0.2f) : new Color(0.4f, 1, 0.4f)) : new Color(0.18f, 0.2f, 0.2f);
                GUI.DrawTexture(led, Texture2D.whiteTexture);
                GUI.color = was;
            }
            float travel = track.height - 20;
            float share = c.ShownFader;
            Rect knob = new Rect(track.center.x - 17, track.y + 10 + (1 - share) * travel - 11, 34, 22);
            Color keep = GUI.color;
            if (!has) GUI.color = new Color(0.65f, 0.65f, 0.65f, 0.8f);
            GUI.DrawTexture(knob, faderKnob);
            GUI.color = keep;
            GUI.Label(new Rect(track.x - 20, track.yMax + 2, track.width + 40, 16), has ? $"{share:P0}" : "no modulator", dim);
            Event e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 0 && (knob.Contains(e.mousePosition) || track.Contains(e.mousePosition)))
            {
                if (!has) { Sound("consoleDenied", 0.5f); e.Use(); return; }
                dragging = i; Sound("consoleTick", 0.6f);
                e.Use();
            }
            if (dragging == i && (e.type == EventType.MouseDrag || e.type == EventType.MouseDown))
            {
                float s = Mathf.Clamp01(1 - (e.mousePosition.y - track.y - 10) / travel);
                s = Mathf.Round(s * 100) / 100;
                // (a detent click every 5%)
                if (Mathf.FloorToInt(s * 20) != Mathf.FloorToInt(c.ShownFader * 20)) Sound("consoleTick", 0.35f);
                c.ShownFader = s;
                SetPower(c, s);
                e.Use();
            }
        }

        // Master: every beam with power modulators at once (to the same share of what each would put out unheld). It shows
        // their average; moved, they all go to where it is.
        void MasterFader(Rect track)
        {
            int n = 0; float sum = 0;
            foreach (Channel c in channels) if (c.Open.Count > 0) { n++; sum += c.ShownFader; }
            float share = n > 0 ? sum / n : 1;
            GUI.Label(new Rect(track.x - 30, track.y - 4, track.width + 60, 14), "MASTER", dim2);
            track.y += 12;
            GUI.DrawTexture(track, faderTrack);
            float travel = track.height - 20;
            Rect knob = new Rect(track.center.x - 17, track.y + 10 + (1 - share) * travel - 11, 34, 22);
            Color keep = GUI.color;
            if (n == 0) GUI.color = new Color(0.65f, 0.65f, 0.65f, 0.8f);
            GUI.DrawTexture(knob, faderKnob);
            GUI.color = keep;
            GUI.Label(new Rect(track.xMax + 6, track.center.y - 8, 90, 16), n > 0 ? $"{share:P0}" : "no modulators", dim);
            Event e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 0 && (knob.Contains(e.mousePosition) || track.Contains(e.mousePosition)))
            {
                if (n == 0) { Sound("consoleDenied", 0.5f); e.Use(); return; }
                dragging = Master; Sound("consoleTick", 0.6f);
                e.Use();
            }
            if (dragging == Master && (e.type == EventType.MouseDrag || e.type == EventType.MouseDown))
            {
                float s = Mathf.Round(Mathf.Clamp01(1 - (e.mousePosition.y - track.y - 10) / travel) * 100) / 100;
                if (Mathf.FloorToInt(s * 20) != Mathf.FloorToInt(share * 20)) Sound("consoleTick", 0.35f);
                foreach (Channel c in channels) if (c.Open.Count > 0) { c.ShownFader = s; SetPower(c, s); }
                e.Use();
            }
        }

        void Line(Rect r, ref float y, string what, string value)
        {
            GUI.Label(new Rect(r.x + 6, y, 60, 16), what, dim);
            GUI.Label(new Rect(r.x + 60, y, r.width - 66, 16), value, right);
            y += 16;
        }

        static string Short(string crystal) => crystal.Replace("Amplification Crystal", "Crystal").Replace(" Amplification", "");

        void Footer(Rect r, Convergence.Phase phase, float left, bool busy)
        {
            // the ship: charge, Graviolium, dampeners
            double charge = 0, chargeMax = 0;
            foreach (ModuleFFWCapacitor cap in ShipIndex.Of(shown).Capacitors)
                if (cap != null) { charge += cap.Amount; chargeMax += cap.Max; }
            int on = 0, ready = 0;
            foreach (Channel c in channels) if (c.On && c.Fills == null) { on++; if (c.Meeting) ready++; }
            GUI.Box(new Rect(r.x, r.y, r.width, 40), "");
            GUI.Label(new Rect(r.x + 8, r.y + 3, r.width - 16, 16), $"Charge  {charge:N0} / {chargeMax:N0}", text);
            GUI.Label(new Rect(r.x + 8, r.y + 20, r.width - 16, 16),
                      "Gravitational Stability  " + (damped < 0 ? "no flux dampeners" : $"{damped:P0}"), damped < 0.25f ? warnLeft : text);

            bool canFire = phase == Convergence.Phase.Standby && on > 0 && ready == on;
            string status;
            switch (phase)
            {
                case Convergence.Phase.Charging: status = "CHARGING"; break;
                case Convergence.Phase.Firing: status = $"FIRING  {left:0.0} s"; break;
                case Convergence.Phase.Ending: status = "SHUTTING DOWN"; break;
                case Convergence.Phase.Exploded: status = "UNALIGNED: THE TRIBUTARIES EXPLODED"; break;
                case Convergence.Phase.Scattering: status = "NO DISH: THE BEAMS SCATTER"; break;
                default:
                    status = on == 0 ? columns.Count > 0 ? "SWITCH ON THE TRIBUTARY BEAMS" : "SWITCH ON THE ACCUMULATORS" : canFire ? "READY" : ready < on ? $"TRIBUTARIES FORMING  {ready}/{on}" : "STANDBY";
                    break;
            }
            GUI.Label(new Rect(r.x, r.y + 44, r.width, 20), status, busy ? warn : canFire ? ready_ : head);

            // the fire button
            Rect b = new Rect(r.center.x - 38, r.y + 66, 76, 76);
            bool lit = canFire || busy;
            Color keep = GUI.color;
            if (canFire) { float k = 0.8f + 0.2f * Mathf.Sin(Time.realtimeSinceStartup * 5); GUI.color = new Color(k, k, k, 1); }
            GUI.DrawTexture(b, busy ? firePressed : lit ? fireLit : fireDark);
            GUI.color = keep;
            GUI.Label(new Rect(b.x, b.y, b.width, b.height), "FIRE", lit ? fireText : fireTextDim);
            MasterFader(new Rect(b.xMax + 46, r.y + 62, 40, 70));
            if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && b.Contains(Event.current.mousePosition))
            {
                if (canFire && Convergence.AskFire(shown)) Sound("consoleButton");
                else Sound("consoleDenied", 0.7f);
                Event.current.Use();
            }
        }

        // ---- Its sounds ----

        AudioSource voice;
        void Sound(string clip, float volume = 1)
        {
            AudioClip c = GameDatabase.Instance.GetAudioClip("FarFutureWeaponry/Sounds/" + clip);
            if (c == null) return;
            if (voice == null)
            {
                voice = gameObject.AddComponent<AudioSource>();
                voice.spatialBlend = 0; voice.playOnAwake = false; voice.dopplerLevel = 0;
            }
            voice.PlayOneShot(c, volume * GameSettings.UI_VOLUME);
        }

        // ---- Its look ----

        GUIStyle text, dim, dimMid, dim2, right, head, warn, warnRight, warnLeft, ready_, lampOn, lampOff, fireText, fireTextDim, warnWrap, readyWrap, dimWrap;

        void Styles()
        {
            if (text != null) return;
            GUISkin s = HighLogic.Skin;
            text = new GUIStyle(s.label) { fontSize = 12, wordWrap = false, padding = new RectOffset(0, 0, 0, 0) };
            dim = new GUIStyle(text) { alignment = TextAnchor.UpperCenter, wordWrap = true }; dim.normal.textColor = new Color(0.62f, 0.66f, 0.66f);
            dim.alignment = TextAnchor.UpperLeft;
            dimMid = new GUIStyle(dim) { alignment = TextAnchor.UpperCenter };
            dim2 = new GUIStyle(text) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold }; dim2.normal.textColor = new Color(0.8f, 0.8f, 0.8f);
            right = new GUIStyle(text) { alignment = TextAnchor.UpperRight };
            head = new GUIStyle(text) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter }; head.normal.textColor = new Color(0.85f, 0.9f, 0.9f);
            warn = new GUIStyle(head); warn.normal.textColor = new Color(1, 0.45f, 0.3f);
            warnRight = new GUIStyle(right); warnRight.normal.textColor = warn.normal.textColor;
            warnLeft = new GUIStyle(text); warnLeft.normal.textColor = warn.normal.textColor;
            warnWrap = new GUIStyle(warnLeft) { wordWrap = true };
            dimWrap = new GUIStyle(dim) { wordWrap = true, fontSize = 11 };
            ready_ = new GUIStyle(head); ready_.normal.textColor = new Color(0.45f, 1, 0.45f);
            readyWrap = new GUIStyle(text) { wordWrap = true }; readyWrap.normal.textColor = ready_.normal.textColor;
            lampOn = new GUIStyle(dim2); lampOn.normal.textColor = new Color(1, 0.3f, 0.25f);
            lampOff = new GUIStyle(dim2); lampOff.normal.textColor = new Color(0.35f, 0.35f, 0.35f);
            fireText = new GUIStyle(head) { fontSize = 15 }; fireText.normal.textColor = Color.white;
            fireTextDim = new GUIStyle(fireText); fireTextDim.normal.textColor = new Color(0.5f, 0.4f, 0.4f);
        }

        Texture2D switchOn, switchOff, faderTrack, faderKnob, fireDark, fireLit, firePressed;
        readonly List<Texture2D> textures = new List<Texture2D>();

        // Drawn here (no image files): each pixel from shapes, 3x3 supersampled.
        Texture2D Paint(int w, int h, Func<float, float, Color> f)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    Color sum = Color.clear;
                    for (int sy = 0; sy < 3; sy++)
                        for (int sx = 0; sx < 3; sx++)
                        {
                            Color c = f(x + (sx + 0.5f) / 3, h - (y + (sy + 0.5f) / 3));   // (y down, as GUI draws)
                            sum += new Color(c.r * c.a, c.g * c.a, c.b * c.a, c.a);
                        }
                    sum /= 9;
                    px[y * w + x] = sum.a > 0 ? new Color(sum.r / sum.a, sum.g / sum.a, sum.b / sum.a, sum.a) : Color.clear;
                }
            t.SetPixels(px); t.Apply();
            textures.Add(t);
            return t;
        }

        static float RoundRect(float x, float y, float x0, float y0, float x1, float y1, float r)
        {
            float dx = Mathf.Max(x0 + r - x, 0, x - (x1 - r)), dy = Mathf.Max(y0 + r - y, 0, y - (y1 - r));
            return Mathf.Sqrt(dx * dx + dy * dy) - r;     // under 0: inside
        }

        void MakeTextures()
        {
            // a toggle switch: a dark plate, a chrome hex nut, and a red-tipped lever up (on) or down (off)
            Texture2D Toggled(bool on) => Paint(52, 88, (x, y) =>
            {
                Color c = Color.clear;
                if (RoundRect(x, y, 2, 2, 50, 86, 6) < 0)
                {
                    float g = 0.2f + 0.06f * (1 - y / 88);
                    c = new Color(g, g, g + 0.01f, 1);
                    if (RoundRect(x, y, 2, 2, 50, 86, 6) > -1.5f) c = new Color(0.42f, 0.43f, 0.45f, 1);
                    foreach (var sc in new[] { new Vector2(8, 8), new Vector2(44, 8), new Vector2(8, 80), new Vector2(44, 80) })
                        if ((new Vector2(x, y) - sc).magnitude < 2.6f) c = new Color(0.55f, 0.56f, 0.58f, 1);
                }
                Vector2 mid = new Vector2(26, 44), p = new Vector2(x, y) - mid;
                // the nut
                float ang = Mathf.Atan2(p.y, p.x), hex = 12 / Mathf.Cos(((ang + Mathf.PI * 2) % (Mathf.PI / 3)) - Mathf.PI / 6);
                if (p.magnitude < hex) { float s = 0.55f + 0.3f * Mathf.Clamp01(-p.y / 12 * 0.5f + 0.5f); c = new Color(s, s, s * 1.03f, 1); }
                if (p.magnitude < 7) c = new Color(0.25f, 0.25f, 0.27f, 1);
                // the lever: from the nut to its red tip
                float dir = on ? -1 : 1, len = 30;
                float along = p.y * dir, across = Mathf.Abs(p.x);
                float wide = Mathf.Lerp(4.2f, 3, Mathf.Clamp01(along / len));
                if (along > 0 && along < len - 6 && across < wide)
                {
                    float s = 0.75f - 0.35f * across / wide; c = new Color(s, s, s * 1.05f, 1);
                }
                Vector2 tip = mid + new Vector2(0, dir * (len - 5));
                float d = (new Vector2(x, y) - tip).magnitude;
                if (d < 7.5f)
                {
                    Vector2 q = (new Vector2(x, y) - tip - new Vector2(-2.5f, -2.5f));
                    float hl = Mathf.Clamp01(1 - q.magnitude / 6);
                    c = new Color(0.72f + 0.28f * hl, 0.06f + 0.5f * hl * hl, 0.05f + 0.5f * hl * hl, 1);
                    if (d > 6.5f) c = new Color(0.4f, 0.02f, 0.02f, 1);
                }
                return c;
            });
            switchOn = Toggled(true); switchOff = Toggled(false);

            // a fader's slot, with marks either side
            faderTrack = Paint(40, 196, (x, y) =>
            {
                Color c = Color.clear;
                if (RoundRect(x, y, 0, 0, 40, 196, 5) < 0) c = new Color(0.16f, 0.17f, 0.18f, 1);
                if (Mathf.Abs(x - 20) < 3 && y > 8 && y < 188) c = new Color(0.03f, 0.03f, 0.03f, 1);
                for (int k = 0; k <= 10; k++)
                {
                    float my = 10 + k * 17.6f;
                    if (Mathf.Abs(y - my) < 0.6f && (Mathf.Abs(x - 7) < (k % 5 == 0 ? 5 : 3) || Mathf.Abs(x - 33) < (k % 5 == 0 ? 5 : 3))) c = new Color(0.6f, 0.62f, 0.64f, 1);
                }
                return c;
            });
            // its cap: grey, ridged, a white line across its middle
            faderKnob = Paint(34, 22, (x, y) =>
            {
                if (RoundRect(x, y, 1, 1, 33, 21, 3) >= 0) return Color.clear;
                float s = 0.62f - 0.25f * (y / 22) + (Mathf.Abs(y - 11) > 2 && (int)(y) % 3 == 0 ? -0.12f : 0);
                Color c = new Color(s, s, s * 1.03f, 1);
                if (Mathf.Abs(y - 11) < 1.1f) c = Color.white;
                if (RoundRect(x, y, 1, 1, 33, 21, 3) > -1.2f) c = new Color(0.25f, 0.25f, 0.26f, 1);
                return c;
            });

            // the fire button: a chrome bezel round a red dome (dark, lit, or pressed in)
            Texture2D Button(float glow, bool pressed) => Paint(76, 76, (x, y) =>
            {
                Vector2 p = new Vector2(x - 38, y - 38); float r = p.magnitude;
                if (r > 37.5f) return Color.clear;
                if (r > 30)
                {
                    float s = 0.5f + 0.35f * (-p.y / r) * 0.5f + 0.2f * Mathf.Sin(r);
                    return new Color(s, s, s * 1.03f, 1);
                }
                if (r > 28) return new Color(0.1f, 0.1f, 0.1f, 1);
                Vector2 hl = p - (pressed ? new Vector2(-4, -4) : new Vector2(-9, -10));
                float spec = Mathf.Clamp01(1 - hl.magnitude / (pressed ? 10 : 14));
                float body = Mathf.Lerp(1, 0.55f, r / 28);
                float baseR = Mathf.Lerp(0.35f, 1, glow) * body;
                return new Color(Mathf.Min(1, baseR + spec * 0.5f), Mathf.Min(1, 0.04f + glow * 0.12f * body + spec * 0.45f), Mathf.Min(1, 0.03f + glow * 0.08f + spec * 0.4f), 1);
            });
            fireDark = Button(0, false); fireLit = Button(1, false); firePressed = Button(0.85f, true);
        }
    }
}
