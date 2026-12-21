using System;
using System.Collections.Generic;
using FarFutureWeaponry.Core;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// The targets picked in the CommNet and consciousness views (1.3.0), per craft and tracker kind, and Kerbals bailing
    /// out: a Kerbal leaving a craft that a consciousness lock is on takes the lock (a loose Kerbal's mind is louder than a
    /// crew behind a hull). Cleared with the flight scene.
    /// </summary>
    public static class TrackerLocks
    {
        static readonly Dictionary<(Vessel, TrackerKind), Vessel> locks = new Dictionary<(Vessel, TrackerKind), Vessel>();
        static readonly Dictionary<Vessel, (Vessel kerbal, float at)> bailed = new Dictionary<Vessel, (Vessel, float)>();

        public static string ViewName(TrackerKind k) => k == TrackerKind.CommNet ? "CommNet Signal Map" : "Consciousness Readout";

        public static Vessel Get(Vessel source, TrackerKind kind)
        {
            if (source == null || !locks.TryGetValue((source, kind), out Vessel t)) return null;
            if (t == null || t.state == Vessel.State.DEAD) { locks.Remove((source, kind)); return null; }
            return t;
        }

        public static void Set(Vessel source, TrackerKind kind, Vessel target)
        {
            if (source == null) return;
            if (target == null || target == source) locks.Remove((source, kind));
            else
            {
                locks[(source, kind)] = target;
                Log.Info($"{source.vesselName}: {Tracking.Name(kind)} target {target.vesselName}.");
            }
        }

        /// <summary>The Kerbal who last bailed out of <paramref name="from"/> after <paramref name="since"/>, if still out.</summary>
        public static Vessel BailedOut(Vessel from, float since)
        {
            if (from == null || !bailed.TryGetValue(from, out var b) || b.at <= since) return null;
            return b.kerbal != null && b.kerbal.loaded && b.kerbal.state != Vessel.State.DEAD ? b.kerbal : null;
        }

        internal static void OnEva(GameEvents.FromToAction<Part, Part> a)
        {
            Vessel from = a.from != null ? a.from.vessel : null, kerbal = a.to != null ? a.to.vessel : null;
            if (from == null || kerbal == null || from == kerbal) return;
            bailed[from] = (kerbal, Time.time);
            foreach (var k in new List<(Vessel, TrackerKind)>(locks.Keys))
                if (k.Item2 == TrackerKind.Consciousness && locks[k] == from)
                {
                    locks[k] = kerbal;
                    Log.Info($"{k.Item1.vesselName}: {kerbal.vesselName} bailed out of {from.vesselName}: the consciousness lock follows them.");
                    if (k.Item1.isActiveVessel)
                        ScreenMessages.PostScreenMessage($"Consciousness lock: {kerbal.vesselName} bailed out. Following them.", 4, ScreenMessageStyle.UPPER_CENTER);
                }
        }

        public static void Clear() { locks.Clear(); bailed.Clear(); }
    }

    /// <summary>
    /// The CommNet Signal Map and the Consciousness Readout, opened from the weapon manager's Modules tab (the
    /// FarFutureWeaponry.BDArmory bridge puts each sensor there) for the active craft.
    /// - Signal map: top-down, heading up, our craft in the middle; a heat haze with a red hot spot on every craft on the
    ///   CommNet within range (1 to 500 km, logarithmic slider). Each has a small marker, its height above or below us
    ///   beside it; clicking the marker picks it.
    /// - Readout: one EEG-like trace across the sensor's 120 degree field of view (straight up out of the jar), left to
    ///   right; always restless, much busier at the bearing of each crewed craft (a Kerbal on EVA: a huge spike).
    ///   Clicking a busy spot picks that craft. Our own craft is ignored.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class TrackerViews : MonoBehaviour
    {
        static readonly HashSet<(Vessel, TrackerKind)> open = new HashSet<(Vessel, TrackerKind)>();
        static bool hidden;

        const int MapId = 0x46465701, EegId = 0x46465702;
        const int MapW = 300, MapSize = 280, MapRes = 112;
        const int EegW = 460, PlotW = 440, PlotH = 120;
        static Rect mapRect = new Rect(-1, 120, MapW, 380), eegRect = new Rect(-1, 520, EegW, 210);
        static double mapSlider = TrackerDisplay.SliderOf(50000);

        Texture2D mapTex, plotTex, ring, ringHot, ringOn, chevron, white;
        Color32[] mapPx, plotPx;
        float nextMap, nextPlot;

        struct MapContact { public Vessel V; public double U, Vv, Alt, Dist; }
        struct MindContact { public Vessel V; public double Bearing, Strength, Dist; }
        readonly List<MapContact> mapContacts = new List<MapContact>();
        readonly List<MindContact> minds = new List<MindContact>();
        readonly List<HeatBlob> blobs = new List<HeatBlob>();
        readonly List<EegContact> eeg = new List<EegContact>();
        bool inputLocked;
        const string LockId = "FFWTrackerViews";

        // ---- Opening from the weapon manager ----

        public static bool IsOpen(Part p)
        {
            var s = p != null ? p.FindModuleImplementing<ModuleFFWSensor>() : null;
            return s != null && open.Contains((p.vessel, s.Kind));
        }

        public static void Toggle(Part p)
        {
            var s = p != null ? p.FindModuleImplementing<ModuleFFWSensor>() : null;
            if (s == null || p.vessel == null) return;
            var key = (p.vessel, s.Kind);
            if (!open.Remove(key)) open.Add(key);
        }

        public static string Title(Part p)
        {
            var s = p != null ? p.FindModuleImplementing<ModuleFFWSensor>() : null;
            return s == null ? "" : TrackerLocks.ViewName(s.Kind);
        }

        // ---- Lifetime ----

        void Start()
        {
            mapTex = new Texture2D(MapRes, MapRes, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            plotTex = new Texture2D(PlotW, PlotH, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            mapPx = new Color32[MapRes * MapRes];
            plotPx = new Color32[PlotW * PlotH];
            ring = Ring(new Color(0.9f, 0.9f, 0.9f)); ringHot = Ring(Style.Title); ringOn = Ring(Style.Accent);
            chevron = Chevron(); white = Solid(Color.white);
            // (Instance methods only: KSP's GameEvents throw on a static handler, which here stopped Start before.)
            try
            {
                GameEvents.onCrewOnEva.Add(OnEva);
                GameEvents.onHideUI.Add(OnHide);
                GameEvents.onShowUI.Add(OnShow);
            }
            catch (Exception e) { Log.Warn("Tracker views: couldn't hook game events: " + e); }
        }

        void OnEva(GameEvents.FromToAction<Part, Part> a) => TrackerLocks.OnEva(a);

        void OnDestroy()
        {
            GameEvents.onCrewOnEva.Remove(OnEva);
            GameEvents.onHideUI.Remove(OnHide);
            GameEvents.onShowUI.Remove(OnShow);
            open.Clear();
            TrackerLocks.Clear();
            SetInputLock(false);
            foreach (var t in new[] { mapTex, plotTex, ring, ringHot, ringOn, chevron, white }) if (t != null) Destroy(t);
        }

        void OnHide() => hidden = true;
        void OnShow() => hidden = false;

        static ModuleFFWSensor OpenSensor(TrackerKind kind)
        {
            Vessel v = FlightGlobals.ActiveVessel;
            if (v == null || !open.Contains((v, kind))) return null;
            var s = ModuleFFWSensor.Find(v, kind);
            if (s == null) open.Remove((v, kind));      // (the sensor was lost)
            return s;
        }

        // ---- Readings (Update: the textures are drawn here, not in OnGUI, which runs several times a frame) ----

        bool updateFailed;

        void Update()
        {
            try { UpdateViews(); }
            catch (Exception e)
            {
                if (!updateFailed) Log.Warn("Tracker views: " + e);       // (once: Update runs every frame)
                updateFailed = true;
            }
        }

        void UpdateViews()
        {
            if (mapTex == null) return;
            var map = OpenSensor(TrackerKind.CommNet);
            if (map != null && Time.time >= nextMap) { nextMap = Time.time + 0.1f; ReadMap(map); DrawMap(map.Powered); }
            var mind = OpenSensor(TrackerKind.Consciousness);
            if (mind != null && Time.time >= nextPlot) { nextPlot = Time.time + 1 / 30f; ReadMinds(mind); DrawPlot(mind.Powered); }
        }

        /// <summary>Our heading on the map (up): the nose over the ground; straight up or down, the top of the craft; else north.</summary>
        static void MapFrame(Vessel v, out Vector3 up, out Vector3 fwd, out Vector3 right)
        {
            up = (v.CoM - v.mainBody.position).normalized;
            Transform rt = v.ReferenceTransform != null ? v.ReferenceTransform : v.transform;
            fwd = Vector3.ProjectOnPlane(rt.up, up);
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.ProjectOnPlane(-rt.forward, up);
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.ProjectOnPlane(v.mainBody.transform.up, up);
            fwd.Normalize();
            right = Vector3.Cross(up, fwd);
        }

        void ReadMap(ModuleFFWSensor s)
        {
            mapContacts.Clear(); blobs.Clear();
            if (!s.Powered) return;
            Vessel me = s.vessel;
            double range = TrackerDisplay.RangeAt(mapSlider);
            MapFrame(me, out Vector3 up, out Vector3 fwd, out Vector3 right);
            Vector3 from = s.part.transform.position;
            foreach (Vessel v in FlightGlobals.Vessels)
            {
                if (v == null || v == me || v.state == Vessel.State.DEAD || v.mainBody != me.mainBody && !v.loaded) continue;
                Vector3 d = Targets.Position(v) - from;
                if (d.magnitude > range || !Targets.CanSee(TrackerKind.CommNet, from, v)) continue;
                if (!TrackerDisplay.MapPoint(Vector3.Dot(d, right), Vector3.Dot(d, fwd), range, out double u, out double w)) continue;
                mapContacts.Add(new MapContact { V = v, U = u, Vv = w, Alt = v.altitude - me.altitude, Dist = d.magnitude });
                blobs.Add(new HeatBlob(u, w, 1));
            }
        }

        void DrawMap(bool powered)
        {
            float t = Time.time;
            for (int y = 0; y < MapRes; y++)
                for (int x = 0; x < MapRes; x++)
                {
                    double u = (x + 0.5) / MapRes * 2 - 1, v = (y + 0.5) / MapRes * 2 - 1, r = Math.Sqrt(u * u + v * v);
                    double edge = Math.Max(0, Math.Min(1, (1 - r) * MapRes / 2 + 0.5));     // (anti-aliased rim)
                    if (edge <= 0) { mapPx[y * MapRes + x] = new Color32(0, 0, 0, 0); continue; }
                    double h = powered ? TrackerDisplay.Heat(u, v, blobs, t) : 0.02;
                    TrackerDisplay.HeatColour(h, out double cr, out double cg, out double cb);
                    // Faint range rings at half and full range, and a faint cross.
                    double px = 2.0 / MapRes;
                    double line = Math.Max(Math.Max(0, 1 - Math.Abs(r - 0.5) / px), Math.Max(0, 1 - Math.Abs(r - 1 + px) / px));
                    line = Math.Max(line, 0.5 * Math.Max(Math.Max(0, 1 - Math.Abs(u) / px), Math.Max(0, 1 - Math.Abs(v) / px)));
                    cr += 0.07 * line; cg += 0.08 * line; cb += 0.09 * line;
                    mapPx[y * MapRes + x] = new Color32(B(cr), B(cg), B(cb), (byte)(255 * edge));
                }
            mapTex.SetPixels32(mapPx);
            mapTex.Apply(false);
        }

        void ReadMinds(ModuleFFWSensor s)
        {
            minds.Clear(); eeg.Clear();
            if (!s.Powered) return;
            Vessel me = s.vessel;
            Vector3 from = s.part.transform.position, axis = s.part.transform.up;
            Vector3 bodyUp = (from - me.mainBody.position).normalized;
            Vector3 yawUp = Vector3.ProjectOnPlane(bodyUp, axis);
            if (yawUp.sqrMagnitude < 0.01f) yawUp = Vector3.ProjectOnPlane(s.part.transform.forward, axis);
            yawUp.Normalize();
            Vector3 right = Vector3.Cross(yawUp, axis);
            foreach (Vessel v in FlightGlobals.Vessels)
            {
                if (v == null || v == me || !v.loaded || v.state == Vessel.State.DEAD) continue;
                int crew = v.GetCrewCount();
                if (crew <= 0) continue;
                Vector3 d = v.CoM - from;
                float dist = d.magnitude;
                if (dist > Tracking.ConsciousnessRange || dist < 1 || Vector3.Angle(axis, d) > TrackerDisplay.HalfFov) continue;
                double bearing = Math.Atan2(Vector3.Dot(d, right), Vector3.Dot(d, axis)) * 180 / Math.PI;
                double strength = TrackerDisplay.ContactStrength(crew, dist, Tracking.ConsciousnessRange, v.isEVA);
                minds.Add(new MindContact { V = v, Bearing = bearing, Strength = strength, Dist = dist });
                eeg.Add(new EegContact(bearing, strength));
            }
        }

        void DrawPlot(bool powered)
        {
            var bg = (Color32)Style.Field; var grid = (Color32)Style.Panel; var mid = (Color32)Style.PanelBorder;
            var trace = (Color32)Style.Title; var band = (Color32)Color.Lerp(Style.Field, Style.Accent, 0.28f);
            Vessel me = FlightGlobals.ActiveVessel;
            Vessel locked = TrackerLocks.Get(me, TrackerKind.Consciousness);
            double lockedBearing = double.NaN;
            foreach (var m in minds) if (m.V == locked) lockedBearing = m.Bearing;
            for (int x = 0; x < PlotW; x++)
            {
                double b = BearingAt(x);
                bool isGrid = false;
                for (int g = -60; g <= 60; g += 30) if (Math.Abs(b - g) < 60.0 / PlotW) isGrid = true;
                bool inBand = !double.IsNaN(lockedBearing) && Math.Abs(b - lockedBearing) < 5;
                Color32 col = inBand ? band : isGrid ? grid : bg;
                for (int y = 0; y < PlotH; y++) plotPx[y * PlotW + x] = y == PlotH / 2 ? mid : col;
            }
            if (powered)
            {
                float t = Time.time;
                int prev = -1;
                for (int x = 0; x < PlotW; x++)
                {
                    double val = TrackerDisplay.Trace(BearingAt(x), t, eeg);
                    int y = Mathf.Clamp(PlotH / 2 + (int)Math.Round(val * PlotH * 0.4), 1, PlotH - 2);
                    int lo = prev < 0 ? y : Math.Min(prev, y), hi = prev < 0 ? y : Math.Max(prev, y);
                    for (int yy = lo; yy <= hi; yy++)
                    {
                        plotPx[yy * PlotW + x] = trace;
                        if (yy + 1 < PlotH) plotPx[(yy + 1) * PlotW + x] = trace;        // (two pixels thick)
                    }
                    prev = y;
                }
            }
            plotTex.SetPixels32(plotPx);
            plotTex.Apply(false);
        }

        static double BearingAt(float x) => -TrackerDisplay.HalfFov + 2 * TrackerDisplay.HalfFov * x / (PlotW - 1);
        static double BearingAt(int x) => BearingAt((float)x);
        static byte B(double c) => (byte)Mathf.Clamp((float)(c * 255), 0, 255);

        // ---- Windows ----

        void OnGUI()
        {
            // (no window open: nothing to draw; let go of the input lock if it was held)
            if (open.Count == 0) { if (Event.current.type == EventType.Repaint) SetInputLock(false); return; }
            bool any = false;
            if (!hidden && FlightGlobals.ActiveVessel != null)
            {
                Style.Build();
                float s = Bda.UiScale;      // (scaled round each window's corner, as BDArmory does its own)
                if (OpenSensor(TrackerKind.CommNet) != null)
                {
                    if (mapRect.x < 0) mapRect.x = Screen.width - MapW * s - 260;
                    mapRect = ScaledWindow(MapId, mapRect, MapWindow, TrackerKind.CommNet, s);
                    any |= Over(mapRect, s);
                }
                if (OpenSensor(TrackerKind.Consciousness) != null)
                {
                    if (eegRect.x < 0) eegRect.x = Screen.width - EegW * s - 260;
                    eegRect = ScaledWindow(EegId, eegRect, EegWindow, TrackerKind.Consciousness, s);
                    any |= Over(eegRect, s);
                }
            }
            if (Event.current.type == EventType.Repaint) SetInputLock(any);
        }

        static Rect ScaledWindow(int id, Rect r, GUI.WindowFunction f, TrackerKind kind, float s)
        {
            // Keep it on screen at this scale.
            r.x = Mathf.Clamp(r.x, 0, Mathf.Max(0, Screen.width - r.width * s));
            r.y = Mathf.Clamp(r.y, 0, Mathf.Max(0, Screen.height - r.height * s));
            Matrix4x4 m = GUI.matrix;
            if (s != 1) GUIUtility.ScaleAroundPivot(s * Vector2.one, r.position);
            r = GUI.Window(id, r, f, TrackerLocks.ViewName(kind), Style.Window);
            GUI.matrix = m;
            return r;
        }

        static bool Over(Rect r, float s) =>
            new Rect(r.position, r.size * s).Contains(new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y));

        void SetInputLock(bool on)
        {
            if (on == inputLocked) return;
            inputLocked = on;
            if (on) InputLockManager.SetControlLock(ControlTypes.CAMERACONTROLS, LockId);
            else InputLockManager.RemoveControlLock(LockId);
        }

        bool CloseButton(float width, TrackerKind kind)
        {
            if (!GUI.Button(new Rect(width - 24, 3, 20, 18), "x", Style.Button)) return false;
            open.Remove((FlightGlobals.ActiveVessel, kind));
            return true;
        }

        void MapWindow(int id)
        {
            Vessel me = FlightGlobals.ActiveVessel;
            if (CloseButton(MapW, TrackerKind.CommNet)) return;
            var s = ModuleFFWSensor.Find(me, TrackerKind.CommNet);
            Rect area = new Rect((MapW - MapSize) / 2f, 28, MapSize, MapSize);
            GUI.DrawTexture(area, mapTex, ScaleMode.StretchToFill, true);
            Vector2 c = area.center;
            float rad = MapSize / 2f;
            GUI.DrawTexture(new Rect(c.x - 6, c.y - 7, 12, 14), chevron);
            Vessel locked = TrackerLocks.Get(me, TrackerKind.CommNet);
            double range = TrackerDisplay.RangeAt(mapSlider);
            if (s == null || !s.Powered)
                GUI.Label(area, "NO POWER", Style.Centre);
            else
            {
                Vector2 mouse = Event.current.mousePosition;
                foreach (var m in mapContacts)
                {
                    if (m.V == null) continue;
                    var p = new Vector2(c.x + (float)m.U * rad, c.y - (float)m.Vv * rad);
                    var icon = new Rect(p.x - 7, p.y - 7, 14, 14);
                    bool hover = icon.Contains(mouse), isLocked = m.V == locked;
                    GUI.DrawTexture(icon, isLocked ? ringOn : hover ? ringHot : ring);
                    if (GUI.Button(icon, GUIContent.none, GUIStyle.none)) TrackerLocks.Set(me, TrackerKind.CommNet, isLocked ? null : m.V);
                    GUI.Label(new Rect(p.x + 9, p.y - 9, 90, 18), Height(m.Alt), Style.Small);
                    if (hover || isLocked)
                        GUI.Label(new Rect(p.x - 80, p.y + 8, 160, 18), $"{m.V.vesselName}, {Km(m.Dist)}", Style.SmallCentre);
                }
            }
            float y = area.yMax + 6;
            GUI.Label(new Rect(10, y, 90, 20), "Range", Style.Dim);
            GUI.Label(new Rect(MapW - 100, y, 90, 20), Km(range), Style.Right);
            mapSlider = GUI.HorizontalSlider(new Rect(10, y + 20, MapW - 20, 14), (float)mapSlider, 0, 1);
            Footer(new Rect(10, y + 40, MapW - 20, 20), me, TrackerKind.CommNet, locked, locked != null ? Vector3.Distance(Targets.Position(locked), Targets.Position(me)) : 0);
            GUI.DragWindow(new Rect(0, 0, MapW - 28, 24));
        }

        void EegWindow(int id)
        {
            Vessel me = FlightGlobals.ActiveVessel;
            if (CloseButton(EegW, TrackerKind.Consciousness)) return;
            var s = ModuleFFWSensor.Find(me, TrackerKind.Consciousness);
            Rect plot = new Rect((EegW - PlotW) / 2f, 28, PlotW, PlotH);
            GUI.DrawTexture(plot, plotTex);
            Vessel locked = TrackerLocks.Get(me, TrackerKind.Consciousness);
            if (s == null || !s.Powered) GUI.Label(plot, "NO POWER", Style.Centre);
            else
            {
                Vector2 mouse = Event.current.mousePosition;
                if (plot.Contains(mouse))
                {
                    double b = BearingAt(mouse.x - plot.x);
                    var list = new List<EegContact>(); foreach (var m in minds) list.Add(new EegContact(m.Bearing, m.Strength));
                    int i = TrackerDisplay.Pick(b, list);
                    GUI.DrawTexture(new Rect(mouse.x, plot.y, 1, plot.height), white, ScaleMode.StretchToFill, true, 0, new Color(1, 1, 1, 0.25f), 0, 0);
                    if (i >= 0)
                        GUI.Label(new Rect(Mathf.Clamp(mouse.x - 90, plot.x, plot.xMax - 180), plot.y + 2, 180, 18), $"{minds[i].V.vesselName}, {Km(minds[i].Dist)}", Style.SmallCentre);
                    if (Event.current.type == EventType.MouseDown && Event.current.button == 0)
                    {
                        if (i >= 0) TrackerLocks.Set(me, TrackerKind.Consciousness, minds[i].V == locked ? null : minds[i].V);
                        Event.current.Use();
                    }
                }
            }
            float y = plot.yMax + 2;
            GUI.Label(new Rect(plot.x - 2, y, 60, 18), "60° L", Style.Small);
            GUI.Label(new Rect(plot.center.x - 30, y, 60, 18), "0°", Style.SmallCentre);
            GUI.Label(new Rect(plot.xMax - 58, y, 60, 18), "60° R", Style.SmallRight);
            float dist = 0;
            if (locked != null && locked.loaded) dist = Vector3.Distance(locked.CoM, me.CoM);
            Footer(new Rect(10, y + 24, EegW - 20, 20), me, TrackerKind.Consciousness, locked, dist);
            GUI.DragWindow(new Rect(0, 0, EegW - 28, 24));
        }

        static void Footer(Rect r, Vessel me, TrackerKind kind, Vessel locked, float dist)
        {
            bool guard = Bda.GuardMode(me);
            string text = locked != null ? $"Target: {locked.vesselName}, {Km(dist)}"
                : kind == TrackerKind.CommNet ? "No target. Click a signal's marker." : "No target. Click where the trace is busy.";
            GUI.Label(new Rect(r.x, r.y, r.width - 60, r.height), text, locked != null ? Style.Label : Style.Dim);
            if (locked != null && GUI.Button(new Rect(r.xMax - 56, r.y, 56, r.height), "Clear", Style.Button))
                TrackerLocks.Set(me, kind, null);
            if (guard) GUI.Label(new Rect(r.x, r.y + 20, r.width, r.height), "Guard mode: the AI picks the target.", Style.Dim);
        }

        static string Km(double m) => m >= 100000 ? $"{m / 1000:0} km" : m >= 1000 ? $"{m / 1000:0.0} km" : $"{m:0} m";
        static string Height(double m) => (m >= 0 ? "+" : "-") + (Math.Abs(m) >= 1000 ? $"{Math.Abs(m) / 1000:0.0} km" : $"{Math.Abs(m):0} m");

        // ---- Little textures ----

        static Texture2D Solid(Color c)
        {
            var t = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            t.SetPixel(0, 0, c); t.Apply(); return t;
        }

        static Texture2D Ring(Color c)
        {
            const int n = 28;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = x + 0.5f - n / 2f, dy = y + 0.5f - n / 2f, r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1 - Mathf.Abs(r - 10.5f) / 2f) + Mathf.Clamp01(3 - r);   // ring and centre dot
                    t.SetPixel(x, y, new Color(c.r, c.g, c.b, Mathf.Clamp01(a)));
                }
            t.Apply(); return t;
        }

        static Texture2D Chevron()
        {
            const int w = 24, h = 28;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    // A filled arrowhead pointing up (texture y up), with a notch in the tail.
                    float u = Mathf.Abs(x + 0.5f - w / 2f) / (w / 2f), v = (y + 0.5f) / h;
                    bool inside = v < 1 - u && v > 0.35f * u;
                    t.SetPixel(x, y, inside ? Color.white : new Color(1, 1, 1, 0));
                }
            t.Apply(); return t;
        }

        /// <summary>BDArmory Lite's look (BDAStyle's colours), so the views sit with the weapon manager.</summary>
        static class Style
        {
            public static readonly Color WindowBg = Hex(0x1B1C1F, 0.97f), WindowBorder = Hex(0x34363B), Panel = Hex(0x25272B),
                PanelBorder = Hex(0x2F3236), ButtonC = Hex(0x34373C), ButtonHover = Hex(0x40444A), Accent = Hex(0x2F7FD3),
                Title = Hex(0xF0A33C), Text = Hex(0xE6E6E6), TextDim = Hex(0x9AA0A6), Field = Hex(0x131417);
            public static GUIStyle Window, Button, Label, Dim, Small, SmallCentre, SmallRight, Right, Centre;

            static Color Hex(int rgb, float a = 1) => new Color((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f, a);

            static Texture2D Box(Color fill, Color border)
            {
                const int n = 8;
                // (kept through scene changes: KSP unloads unused assets then, and a texture only a GUIStyle holds counts as unused)
                var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, hideFlags = HideFlags.HideAndDontSave };
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                        t.SetPixel(x, y, x == 0 || y == 0 || x == n - 1 || y == n - 1 ? border : fill);
                t.Apply(); return t;
            }

            public static void Build()
            {
                if (Window != null && Window.normal.background != null && Button.normal.background != null) return;
                GUISkin skin = HighLogic.Skin;
                Window = new GUIStyle(skin.window) { fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperCenter, border = new RectOffset(2, 2, 2, 2) };
                var wb = Box(WindowBg, WindowBorder);
                Window.normal.background = Window.onNormal.background = Window.focused.background = Window.onFocused.background = Window.active.background = Window.onActive.background = wb;
                Window.normal.textColor = Window.onNormal.textColor = Window.focused.textColor = Window.onFocused.textColor = Title;
                Button = new GUIStyle(skin.button) { border = new RectOffset(2, 2, 2, 2), alignment = TextAnchor.MiddleCenter, padding = new RectOffset(2, 2, 1, 1) };
                Button.normal.background = Box(ButtonC, ButtonC); Button.hover.background = Box(ButtonHover, ButtonHover); Button.active.background = Box(Accent, Accent);
                Button.normal.textColor = Button.hover.textColor = Text; Button.active.textColor = Color.white;
                Label = new GUIStyle(skin.label) { wordWrap = false, alignment = TextAnchor.MiddleLeft };
                Label.normal.textColor = Text;
                Dim = new GUIStyle(Label); Dim.normal.textColor = TextDim;
                Right = new GUIStyle(Label) { alignment = TextAnchor.MiddleRight };
                Small = new GUIStyle(Label) { fontSize = 11 }; Small.normal.textColor = TextDim;
                SmallCentre = new GUIStyle(Small) { alignment = TextAnchor.MiddleCenter }; SmallCentre.normal.textColor = Text;
                SmallRight = new GUIStyle(Small) { alignment = TextAnchor.MiddleRight };
                Centre = new GUIStyle(Label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold }; Centre.normal.textColor = TextDim;
            }
        }
    }
}
