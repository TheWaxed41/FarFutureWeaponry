using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// B.U.T.T.O.N. (Ballistic Unit Termination &amp; Total Obliteration Node): a self-destruct button. Pressed (PAW, an
    /// action group, or a Kerbal on EVA beside it), it counts down <see cref="countdown"/> seconds, beeping, with a
    /// flashing countdown on screen; then explosions run out from the button through the parts joined to it, one link
    /// every <see cref="spread"/> seconds, destroying every part of the ship (as normal: whatever a part does when it's
    /// destroyed, it does). The countdown can be cancelled.
    /// <para>Shot (a BDArmory hit takes hitpoints or armour off it), it starts counting down by itself; that can be
    /// cancelled too. Shot to pieces, it can't: the countdown goes on without it, and the explosions start from the part
    /// it was on.</para>
    /// </summary>
    public class ModuleFFWSelfDestruct : PartModule
    {
        [KSPField] public float countdown = 5;
        [KSPField] public float spread = 0.15f;      // s per link from part to part
        [KSPField(guiActive = true, guiName = "Self-destruct")] public string status = "ready";

        PartModule hp;
        FieldInfo hpField, armourField;
        float lastHp = -1, lastArmour = -1, hitAt = -100, watchFrom;

        public override void OnStart(StartState state)
        {
            if (!HighLogic.LoadedSceneIsFlight) return;
            Bda.Init();
            Type t = Bda.FindType("BDArmory.Damage.HitpointTracker");
            if (t != null)
                foreach (PartModule m in part.Modules)
                    if (t.IsInstanceOfType(m)) { hp = m; break; }
            hpField = t?.GetField("Hitpoints", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            armourField = t?.GetField("Armor", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            part.OnJustAboutToBeDestroyed += Destroyed;
            watchFrom = Time.time + 3;      // (BDArmory settles hitpoints and armour after loading: not hits)
            Refresh();
        }

        [KSPEvent(guiActive = true, guiActiveUnfocused = true, externalToEVAOnly = true, unfocusedRange = 4, guiName = "Self-destruct")]
        public void Press() => SelfDestructRun.Start(this, true, "B.U.T.T.O.N. pressed");

        [KSPEvent(guiActive = true, guiActiveUnfocused = true, externalToEVAOnly = true, unfocusedRange = 4, guiName = "Cancel self-destruct", active = false)]
        public void Cancel() => SelfDestructRun.Cancel(this);

        [KSPAction("Self-destruct")] public void PressAction(KSPActionParam p) => Press();
        [KSPAction("Cancel self-destruct")] public void CancelAction(KSPActionParam p) => Cancel();
        [KSPAction("Toggle self-destruct")]
        public void ToggleAction(KSPActionParam p) { if (SelfDestructRun.Of(this) != null) Cancel(); else Press(); }

        public override string GetInfo() =>
            $"<b>Self-destruct:</b> {countdown:0} s countdown (it can be cancelled), then the whole ship goes up, part by part outwards from the button. " +
            "Press it from the PAW, an action group, or on EVA. Shooting the button starts the countdown; shooting it to pieces means it can't be stopped.";

        internal void Refresh()
        {
            bool on = SelfDestructRun.Of(this) != null;
            Events[nameof(Press)].active = !on;
            Events[nameof(Cancel)].active = on;
        }

        public void FixedUpdate()
        {
            if (!HighLogic.LoadedSceneIsFlight) return;
            SelfDestructRun run = SelfDestructRun.Of(this);
            status = run != null ? $"in {Mathf.Max(0, run.Left):0.0} s" : "ready";
            // Shot: its hitpoints or armour went down.
            if (hp == null || vessel == null || vessel.packed) return;
            if (Time.time < watchFrom) { lastHp = lastArmour = -1; return; }
            float h = Read(hpField), a = Read(armourField);
            bool hit = (lastHp >= 0 && h < lastHp - 0.01f) || (lastArmour >= 0 && a < lastArmour - 0.01f);
            lastHp = h; lastArmour = a;
            if (!hit) return;
            hitAt = Time.time;
            if (run == null) SelfDestructRun.Start(this, true, "B.U.T.T.O.N. hit");
        }

        float Read(FieldInfo f)
        {
            if (f == null || hp == null) return -1;
            object v = f.GetValue(hp);
            return v is float x ? x : v is double d ? (float)d : -1;
        }

        /// <summary>Destroyed: if it was counting down, nothing can stop it now; if it was shot to pieces, it starts.</summary>
        void Destroyed()
        {
            if (FieldManager.SceneChanging || !HighLogic.LoadedSceneIsFlight || SelfDestructRun.Dooms(part)) return;
            SelfDestructRun run = SelfDestructRun.Of(this);
            if (run != null) { run.Orphan(); return; }
            bool shot = Time.time - hitAt < 1.5f || (hp != null && Read(hpField) <= 0);
            if (shot) SelfDestructRun.Start(this, false, "B.U.T.T.O.N. destroyed")?.Orphan();
        }

        void OnDestroy()
        {
            if (part != null) part.OnJustAboutToBeDestroyed -= Destroyed;
        }
    }

    /// <summary>One self-destruct: the countdown (beeps, the flashing timer) and then the explosions spreading out.</summary>
    internal sealed class SelfDestructRun : MonoBehaviour
    {
        static readonly List<SelfDestructRun> runs = new List<SelfDestructRun>();
        static AudioClip beep;

        ModuleFFWSelfDestruct button;
        Part from;                         // where the explosions start (the button; the part it was on if it's gone)
        Vessel vessel;
        string shipName;
        readonly List<Part> ship = new List<Part>();
        float end, spread;
        bool cancellable = true, blowing;
        int beeps;
        AudioSource audio;
        readonly List<(Part part, float at)> queue = new List<(Part, float)>();
        GUIStyle style, shadow;

        public float Left => end - Time.time;

        /// <summary>The part is going up in a self-destruct already under way.</summary>
        public static bool Dooms(Part p)
        {
            foreach (SelfDestructRun r in runs) if (r != null && r.blowing && r.ship.Contains(p)) return true;
            return false;
        }

        public static SelfDestructRun Of(ModuleFFWSelfDestruct b)
        {
            foreach (SelfDestructRun r in runs) if (r != null && r.button == b && !r.blowing) return r;
            return null;
        }

        public static SelfDestructRun Start(ModuleFFWSelfDestruct b, bool cancellable, string why)
        {
            if (b == null || b.vessel == null) return null;
            SelfDestructRun r = Of(b);
            if (r != null) return r;
            var go = new GameObject("FFW self-destruct");
            r = go.AddComponent<SelfDestructRun>();
            r.button = b; r.from = b.part; r.vessel = b.vessel; r.shipName = b.vessel.vesselName;
            r.ship.AddRange(b.vessel.parts);
            r.end = Time.time + b.countdown; r.spread = Mathf.Max(0.01f, b.spread); r.cancellable = cancellable;
            r.beeps = int.MaxValue;
            go.transform.position = b.part.transform.position;
            r.audio = go.AddComponent<AudioSource>();
            r.audio.spatialBlend = 0.7f; r.audio.rolloffMode = AudioRolloffMode.Linear; r.audio.minDistance = 20; r.audio.maxDistance = 1500;
            r.audio.dopplerLevel = 0; r.audio.playOnAwake = false;
            runs.Add(r);
            b.Refresh();
            Log.Info($"{r.shipName}: self-destruct in {b.countdown:0} s ({why}).");
            if (FlightGlobals.ActiveVessel == b.vessel)
                ScreenMessages.PostScreenMessage($"{why}: self-destruct in {b.countdown:0} s.", 3, ScreenMessageStyle.UPPER_CENTER);
            return r;
        }

        public static void Cancel(ModuleFFWSelfDestruct b)
        {
            SelfDestructRun r = Of(b);
            if (r == null) return;
            if (!r.cancellable) { ScreenMessages.PostScreenMessage("Self-destruct can't be cancelled.", 3, ScreenMessageStyle.UPPER_CENTER); return; }
            Log.Info($"{r.shipName}: self-destruct cancelled.");
            if (FlightGlobals.ActiveVessel == b.vessel) ScreenMessages.PostScreenMessage("Self-destruct cancelled.", 3, ScreenMessageStyle.UPPER_CENTER);
            Destroy(r.gameObject);
            r.button = null;
            b.Refresh();
        }

        /// <summary>The button's gone: the countdown carries on and can't be stopped; the explosions start from the part it was on.</summary>
        public void Orphan()
        {
            cancellable = false;
            Part p = from;
            if (p != null) from = p.parent != null ? p.parent : p.children.Count > 0 ? p.children[0] : null;
            button = null;
        }

        static AudioClip Beep()
        {
            if (beep != null) return beep;
            const int rate = 44100;
            var s = new float[(int)(rate * 0.13f)];
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)rate, env = Mathf.Min(1, t / 0.005f) * Mathf.Min(1, (0.13f - t) / 0.03f);
                s[i] = 0.5f * env * (Mathf.Sin(2 * Mathf.PI * 1250 * t) + 0.3f * Mathf.Sin(2 * Mathf.PI * 2500 * t));
            }
            beep = AudioClip.Create("FFW beep", s.Length, 1, rate, false);
            beep.SetData(s, 0);
            beep.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return beep;
        }

        void Update()
        {
            if (from != null) transform.position = from.transform.position;
            if (blowing) return;
            float left = Left;
            // A beep each second, and four a second in the last (counting down: each new count is a beep).
            int due = left > 1 ? Mathf.CeilToInt(left) + 3 : Mathf.CeilToInt(left * 4);
            if (due < beeps)
            {
                beeps = due;
                if (audio != null) { audio.volume = GameSettings.SHIP_VOLUME; audio.PlayOneShot(Beep(), left <= 1 ? 1.2f : 1); }
            }
            if (left <= 0) Blow();
        }

        /// <summary>Time's up: queue every part of the ship, link by link outwards from where it starts.</summary>
        void Blow()
        {
            blowing = true;
            if (button != null) button.Refresh();
            var depth = new Dictionary<Part, int>();
            var alive = new List<Part>();
            foreach (Part p in ship) if (p != null && p.State != PartStates.DEAD) alive.Add(p);
            Part start = from != null ? from : alive.Count > 0 ? alive[0] : null;
            int deepest = -1;
            while (start != null)
            {
                // Out through the joints from here...
                var open = new Queue<Part>();
                depth[start] = deepest + 1; open.Enqueue(start);
                while (open.Count > 0)
                {
                    Part p = open.Dequeue();
                    int d = depth[p];
                    deepest = Mathf.Max(deepest, d);
                    queue.Add((p, Time.time + d * spread));
                    foreach (Part n in Neighbours(p))
                        if (n != null && !depth.ContainsKey(n) && n.State != PartStates.DEAD) { depth[n] = d + 1; open.Enqueue(n); }
                }
                // ...then on from the nearest piece already broken off (it's still the same ship).
                start = null;
                float best = float.MaxValue;
                foreach (Part p in alive)
                {
                    if (p == null || depth.ContainsKey(p)) continue;
                    float dist = from != null ? (p.transform.position - transform.position).sqrMagnitude : 0;
                    if (dist < best) { best = dist; start = p; }
                }
            }
            Log.Info($"{shipName}: self-destruct ({queue.Count} parts).");
        }

        static IEnumerable<Part> Neighbours(Part p)
        {
            if (p.parent != null) yield return p.parent;
            foreach (Part c in p.children) yield return c;
        }

        void FixedUpdate()
        {
            if (!blowing) return;
            float now = Time.time;
            for (int i = queue.Count - 1; i >= 0; i--)
            {
                var (p, at) = queue[i];
                if (now < at) continue;
                queue.RemoveAt(i);
                if (p == null || p.State == PartStates.DEAD) continue;
                Vector3 pos = p.transform.position;
                Visuals.Sparkle(pos, 14, new Color(1, 0.55f, 0.15f), 0.35f, 9);
                p.explode();
            }
            if (queue.Count == 0) Destroy(gameObject);
        }

        void OnGUI()
        {
            if (blowing || Event.current.type != EventType.Repaint) return;
            Vessel active = FlightGlobals.ActiveVessel;
            if (active == null) return;
            bool ours = active == vessel || (button != null && active == button.vessel);
            if (!ours && Vector3.Distance(active.CoM, transform.position) > 3000) return;
            float left = Mathf.Max(0, Left);
            // Flashing: on for the first part of each second (each quarter in the last).
            float phase = left > 1 ? left % 1 : (left * 4) % 1;
            if (phase < 0.45f) return;
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = Mathf.RoundToInt(Screen.height * 0.06f) };
                style.normal.textColor = new Color(1, 0.12f, 0.08f);
                shadow = new GUIStyle(style); shadow.normal.textColor = new Color(0, 0, 0, 0.8f);
            }
            string text = (ours ? "SELF-DESTRUCT" : shipName.ToUpperInvariant() + ": SELF-DESTRUCT") + $"\n{Mathf.CeilToInt(left)}";
            var r = new Rect(0, Screen.height * 0.18f, Screen.width, Screen.height * 0.2f);
            GUI.Label(new Rect(r.x + 3, r.y + 3, r.width, r.height), text, shadow);
            GUI.Label(r, text, style);
        }

        void OnDestroy() => runs.Remove(this);
    }
}
