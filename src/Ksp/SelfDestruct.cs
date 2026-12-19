using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using Random = UnityEngine.Random;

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
    public class ModuleFFWSelfDestruct : PartModule, IFFWActivity
    {
        /// <summary>For the button's glow (<see cref="ModuleFFWStateGlow"/>): 1 while it counts down, and each beep is
        /// an event (a flash).</summary>
        public float Activity => SelfDestructRun.Of(this) != null ? 1 : 0;
        public float LastEvent { get { SelfDestructRun r = SelfDestructRun.Of(this); return r != null && r.LastBeep > 0 ? r.LastBeep : -1; } }

        [KSPField] public float countdown = 5;
        [KSPField] public float spread = 0.075f;      // s per link from part to part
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
        float end, total, spread;
        bool cancellable = true, blowing;
        float lastBeep = -10, nextBeep, beatLength = 1;
        AudioSource audio;
        readonly List<(Part part, float at)> queue = new List<(Part, float)>();
        GUIStyle style, shadow;

        public float Left => end - Time.time;
        public float LastBeep => lastBeep;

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
            r.total = Mathf.Max(0.1f, b.countdown);
            r.nextBeep = Time.time;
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

        internal static AudioClip Beep()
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
            // Beeps that come faster and faster: a second apart at the start, a tenth of a second at the end.
            if (left > 0 && Time.time >= nextBeep)
            {
                beatLength = BeepInterval(left / total);
                lastBeep = Time.time;
                nextBeep = Time.time + beatLength;
                if (audio != null) { audio.volume = GameSettings.SHIP_VOLUME; audio.PlayOneShot(Beep(), Mathf.Lerp(1.25f, 1, left / total)); }
            }
            if (left <= 0) Blow();
        }

        /// <summary>Seconds to the next beep, for the share of the countdown left (1 at the start, 0 at the end).</summary>
        static float BeepInterval(float share) => Mathf.Lerp(0.1f, 1, Mathf.Pow(Mathf.Clamp01(share), 1.4f));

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
                Firecracker.Bang(p.transform.position, Mathf.Clamp(p.GetPartRendererBound().extents.magnitude, 0.4f, 2.5f));
                p.explode();
            }
            if (queue.Count == 0) Destroy(gameObject);
        }

        static Texture2D black;

        /// <summary>
        /// The warning: a dark box at the bottom right, just left of the Kerbal portraits, with the count in red that
        /// flares brighter on each beep.
        /// </summary>
        void OnGUI()
        {
            if (blowing || Event.current.type != EventType.Repaint) return;
            Vessel active = FlightGlobals.ActiveVessel;
            if (active == null) return;
            bool ours = active == vessel || (button != null && active == button.vessel);
            if (!ours && Vector3.Distance(active.CoM, transform.position) > 3000) return;
            float left = Mathf.Max(0, Left);
            float phase = Mathf.Clamp01((Time.time - lastBeep) / Mathf.Max(0.05f, beatLength));   // 0 at each beep, rising to 1
            float flare = left <= 0 ? 1 : Mathf.Clamp01(1 - phase / 0.35f);
            float ui = Mathf.Max(0.5f, GameSettings.UI_SCALE);
            if (style == null || black == null)
            {
                style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, fontStyle = FontStyle.Bold, wordWrap = false };
                shadow = new GUIStyle(style) { alignment = TextAnchor.LowerCenter };
                black = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave }; black.SetPixel(0, 0, Color.white); black.Apply();
            }
            style.fontSize = Mathf.RoundToInt(24 * ui);
            shadow.fontSize = Mathf.RoundToInt(52 * ui);
            float w = 340 * ui, h = 124 * ui, pad = 16 * ui;
            float right = PortraitsLeft() - 8 * ui;
            var box = new Rect(right - w, Screen.height - h - 8 * ui, w, h);
            Color was = GUI.color;
            GUI.color = new Color(0, 0, 0, 0.55f);
            GUI.DrawTexture(box, black);
            // a thin red edge, brighter on the beat
            GUI.color = new Color(1, 0.15f, 0.1f, 0.35f + 0.65f * flare);
            float e = Mathf.Max(1, 3 * ui);
            GUI.DrawTexture(new Rect(box.x, box.y, box.width, e), black);
            GUI.DrawTexture(new Rect(box.x, box.yMax - e, box.width, e), black);
            GUI.DrawTexture(new Rect(box.x, box.y, e, box.height), black);
            GUI.DrawTexture(new Rect(box.xMax - e, box.y, e, box.height), black);
            GUI.color = was;
            Color dim = new Color(0.7f, 0.1f, 0.07f), bright = new Color(1, 0.55f, 0.45f);
            style.normal.textColor = shadow.normal.textColor = Color.Lerp(dim, bright, flare);
            string title = ours ? "SELF-DESTRUCT" : shipName.ToUpperInvariant() + ": SELF-DESTRUCT";
            var inner = new Rect(box.x + pad * 0.5f, box.y + pad * 0.6f, box.width - pad, box.height - pad * 1.1f);
            GUI.Label(inner, title, style);
            GUI.Label(inner, $"{left:0.0}", shadow);
        }

        /// <summary>The screen x of the left edge of the Kerbal portraits (the right edge of the screen without them).</summary>
        static float PortraitsLeft()
        {
            var g = KSP.UI.Screens.Flight.KerbalPortraitGallery.Instance;
            Camera cam = KSP.UI.UIMasterController.Instance != null ? KSP.UI.UIMasterController.Instance.uiCamera : null;
            if (g != null && g.isActiveAndEnabled && cam != null && g.transform is RectTransform rt && g.ActiveCrewItems != null && g.ActiveCrewItems.Count > 0)
            {
                var c = new Vector3[4];
                rt.GetWorldCorners(c);
                float x = RectTransformUtility.WorldToScreenPoint(cam, c[0]).x;
                if (x > Screen.width * 0.3f && x < Screen.width) return x;
            }
            return Screen.width;
        }

        void OnDestroy() => runs.Remove(this);
    }

    /// <summary>
    /// A small, sharp bang: a white-hot flash and light, a spray of sparks, a crack and a little grey smoke. The
    /// B.U.T.T.O.N.'s explosions, one per part.
    /// </summary>
    internal sealed class Firecracker : MonoBehaviour
    {
        static AudioClip crack;
        static Mesh quad;
        static Material flashMat, smokeMat;
        const float Life = 1.6f;

        Vector3d where;
        float start, size;
        Transform flash;
        Light light;
        Material flashInst;
        readonly List<(Transform t, Material m, Vector3 drift, float grow)> puffs = new List<(Transform, Material, Vector3, float)>();

        public static void Bang(Vector3 at, float size)
        {
            var go = new GameObject("FFW firecracker");
            var f = go.AddComponent<Firecracker>();
            f.where = Visuals.ToFrame(at); f.start = Time.time; f.size = size;
            go.transform.position = at;
            if (quad == null) quad = Visuals.Quad();
            if (flashMat == null) flashMat = Visuals.Additive(Visuals.Glow, new Color(1, 0.85f, 0.6f, 1));
            if (smokeMat == null) smokeMat = Visuals.AlphaBlended(Visuals.Glow, new Color(0.25f, 0.24f, 0.23f, 0.5f));

            f.flash = Piece(go.transform, flashMat, out f.flashInst);
            f.light = go.AddComponent<Light>();
            f.light.type = LightType.Point; f.light.color = new Color(1, 0.75f, 0.45f); f.light.range = 12 + size * 8; f.light.intensity = 6;
            for (int i = 0; i < 3; i++)
            {
                Transform t = Piece(go.transform, smokeMat, out Material m);
                f.puffs.Add((t, m, Random.insideUnitSphere * 0.8f + Vector3.up * 0.3f, Random.Range(1.2f, 2.2f)));
            }
            Visuals.Sparkle(at, 18, new Color(1, 0.7f, 0.3f), 0.12f * size + 0.05f, 10 + 6 * size);
            Visuals.Sparkle(at, 6, Color.white, 0.2f * size, 4);

            var a = go.AddComponent<AudioSource>();
            a.spatialBlend = 1; a.rolloffMode = AudioRolloffMode.Logarithmic; a.minDistance = 8; a.maxDistance = 2000;
            a.dopplerLevel = 0; a.playOnAwake = false; a.pitch = Random.Range(0.85f, 1.2f);
            a.volume = GameSettings.SHIP_VOLUME;
            a.PlayOneShot(Crack());
        }

        static Transform Piece(Transform parent, Material shared, out Material inst)
        {
            var g = new GameObject("quad");
            g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = quad;
            var r = g.AddComponent<MeshRenderer>();
            inst = new Material(shared);
            r.sharedMaterial = inst;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            return g.transform;
        }

        static AudioClip Crack()
        {
            if (crack != null) return crack;
            const int rate = 44100;
            var s = new float[(int)(rate * 0.35f)];
            var rng = new System.Random(7);
            float lp = 0;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)rate;
                float n = (float)(rng.NextDouble() * 2 - 1);
                lp += (n - lp) * Mathf.Lerp(0.9f, 0.08f, Mathf.Clamp01(t / 0.12f));     // bright crack, then a dull tail
                float env = Mathf.Min(1, t / 0.0008f) * Mathf.Exp(-t / 0.045f);
                s[i] = Mathf.Clamp(lp * env * 1.6f, -1, 1);
            }
            crack = AudioClip.Create("FFW crack", s.Length, 1, rate, false);
            crack.SetData(s, 0);
            crack.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return crack;
        }

        void LateUpdate()
        {
            float t = Time.time - start;
            if (t > Life) { Destroy(gameObject); return; }
            transform.position = Visuals.FromFrame(where);
            Camera cam = Visuals.Camera;
            Quaternion face = cam != null ? cam.transform.rotation : Quaternion.identity;
            float k = Mathf.Clamp01(t / 0.18f);
            flash.rotation = face;
            flash.localScale = Vector3.one * size * Mathf.Lerp(2.6f, 3.4f, k);
            flashInst.SetColor("_TintColor", new Color(1, 0.85f, 0.6f, 1) * (1 - k) * (1 - k));
            light.intensity = 6 * (1 - Mathf.Clamp01(t / 0.25f));
            foreach (var p in puffs)
            {
                float s = Mathf.Clamp01((t - 0.05f) / (Life - 0.05f));
                p.t.rotation = face;
                p.t.localPosition = p.drift * size * s * 2;
                p.t.localScale = Vector3.one * size * (0.6f + p.grow * s * 1.6f);
                float a = t < 0.05f ? 0 : Mathf.Sin(Mathf.PI * Mathf.Sqrt(s)) * 0.45f;
                p.m.SetColor("_TintColor", new Color(0.25f, 0.24f, 0.23f, a));
            }
        }

        void OnDestroy()
        {
            if (flashInst != null) Destroy(flashInst);
            foreach (var p in puffs) if (p.m != null) Destroy(p.m);
        }
    }
}
