using System;
using System.Globalization;
using System.IO;
using FarFutureWeaponry.Core;
using KSP.UI.Screens;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>FFW's own settings (its toolbar button): for every save, kept in PluginData/Settings.cfg, since some are
    /// needed while KSP is still loading.</summary>
    public static class FfwOptions
    {
        /// <summary>Kerbin's two bigger pieces: made as KSP loads (only if this is on then), brought out when it breaks.</summary>
        public static bool Pieces = true;
        /// <summary>Class I asteroids round a body when it's destroyed.</summary>
        public static bool Asteroids = true;
        /// <summary>The last warning about planets that was shown (not again till it changes).</summary>
        internal static string Warned = "";

        static bool loaded;
        static string FilePath => Path.Combine(KSPUtil.ApplicationRootPath, "GameData/FarFutureWeaponry/PluginData/Settings.cfg");

        public static void Load()
        {
            if (loaded) return;
            loaded = true;
            try
            {
                if (!File.Exists(FilePath)) return;
                ConfigNode n = ConfigNode.Load(FilePath);
                if (n == null) return;
                bool B(string k, bool d) => bool.TryParse(n.GetValue(k), out bool v) ? v : d;
                double D(string k, double d) => double.TryParse(n.GetValue(k), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) && v > 0 && !double.IsInfinity(v) ? v : d;
                Pieces = B("extraPieces", true); Asteroids = B("spawnAsteroids", true); Warned = n.GetValue("warned") ?? "";
                Superlaser.DestroyMin = D("destroyPowerMin", Superlaser.MinDestroyPower);
                Superlaser.DestroyMax = Math.Max(Superlaser.DestroyMin, D("destroyPowerMax", Superlaser.MaxDestroyPower));
                Superlaser.DestroyRate = D("destroyPowerRate", 1);
            }
            catch (Exception e) { Log.Warn($"FFW's settings: {e.Message}"); }
        }

        public static void Save()
        {
            try
            {
                var n = new ConfigNode("FFW");
                n.AddValue("extraPieces", Pieces); n.AddValue("spawnAsteroids", Asteroids); if (!string.IsNullOrEmpty(Warned)) n.AddValue("warned", Warned);
                n.AddValue("destroyPowerMin", Superlaser.DestroyMin.ToString("R", CultureInfo.InvariantCulture));
                n.AddValue("destroyPowerMax", Superlaser.DestroyMax.ToString("R", CultureInfo.InvariantCulture));
                n.AddValue("destroyPowerRate", Superlaser.DestroyRate.ToString("R", CultureInfo.InvariantCulture));
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                n.Save(FilePath);
            }
            catch (Exception e) { Log.Warn($"keeping FFW's settings: {e.Message}"); }
        }
    }

    /// <summary>The toolbar button, and the settings window it opens.</summary>
    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    public class FfwOptionsWindow : MonoBehaviour
    {
        const string Lock = "FFWSettings";
        ApplicationLauncherButton button; Texture2D icon;
        bool open, changed, locked;
        Rect rect = new Rect(-1, 0, 400, 100);

        void Start()
        {
            DontDestroyOnLoad(this);
            FfwOptions.Load();
            GameEvents.onGUIApplicationLauncherReady.Add(AddButton);
            GameEvents.onGameSceneLoadRequested.Add(SceneChange);
            if (ApplicationLauncher.Ready) AddButton();
        }

        void OnDestroy()
        {
            GameEvents.onGUIApplicationLauncherReady.Remove(AddButton);
            GameEvents.onGameSceneLoadRequested.Remove(SceneChange);
            Close();
        }

        void AddButton()
        {
            if (button != null || ApplicationLauncher.Instance == null) return;
            if (icon == null) icon = Icon();
            button = ApplicationLauncher.Instance.AddModApplication(() => open = true, Close, null, null, null, null,
                ApplicationLauncher.AppScenes.SPACECENTER | ApplicationLauncher.AppScenes.FLIGHT | ApplicationLauncher.AppScenes.MAPVIEW | ApplicationLauncher.AppScenes.VAB |
                ApplicationLauncher.AppScenes.SPH | ApplicationLauncher.AppScenes.TRACKSTATION, icon);
        }

        void SceneChange(GameScenes _) { if (button != null) button.SetFalse(false); Close(); }

        void Close()
        {
            open = false; sure = null; Light(new Part[0]); stats = null; nextStats = 0;
            if (changed) { changed = false; FfwOptions.Save(); }
            if (locked) { locked = false; InputLockManager.RemoveControlLock(Lock); }
        }

        // a planet, struck by a green beam
        static Texture2D Icon()
        {
            const int N = 38;
            var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "FFW toolbar" };
            var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = x - 14f, dy = y - 14f, d = Mathf.Sqrt(dx * dx + dy * dy);
                    Color c = Color.clear;
                    if (d < 11.5f)
                    {
                        float lit = Mathf.Clamp01(0.45f + 0.05f * (dx + dy) * 0.7f);
                        c = new Color(0.45f, 0.5f, 0.55f) * lit; c.a = Mathf.Clamp01(11.5f - d);
                        // a crack from the strike
                        float along = (dx + dy) * 0.707f, off = (dx - dy) * 0.707f + 1.6f * Mathf.Sin(along * 1.1f);
                        if (along > -6 && Mathf.Abs(off) < 1.1f) c = new Color(1, 0.5f, 0.1f, c.a);
                    }
                    float s = (dx + dy) * 0.707f, side = Mathf.Abs((dx - dy) * 0.707f);
                    if (s > 10.5f)
                    {
                        float beam = Mathf.Clamp01(2.6f - side);
                        c = Color.Lerp(c, new Color(0.55f + 0.45f * Mathf.Clamp01(1.4f - side), 1, 0.55f + 0.4f * Mathf.Clamp01(1.4f - side), 1), beam);
                    }
                    float flash = Mathf.Clamp01(1 - Mathf.Sqrt((s - 11) * (s - 11) + side * side) / 5.5f);
                    if (flash > 0) { Color w = new Color(0.9f, 1, 0.85f, 1); c = Color.Lerp(c, w, flash); }
                    px[y * N + x] = c;
                }
            t.SetPixels(px); t.Apply(false);
            return t;
        }

        void OnGUI()
        {
            if (!open || Visuals.UiHidden) { if (locked) { locked = false; InputLockManager.RemoveControlLock(Lock); } return; }
            GUI.skin = HighLogic.Skin;
            // (as big as KSP's own UI is set to)
            float scale = Mathf.Max(0.5f, GameSettings.UI_SCALE), wide = Screen.width / scale, high = Screen.height / scale;
            Matrix4x4 keep = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            if (rect.x < 0) rect = new Rect(wide - 460, 60, 400, 100);
            // (in the editor: the superlaser being built, not the settings)
            bool build = HighLogic.LoadedSceneIsEditor;
            if (build != built) { built = build; BuildGuideView.Reset(); rect = new Rect(wide - (build ? 340 : 460), 60, build ? 280 : 400, 100); }
            rect = GUILayout.Window(0x46465753, rect, build ? (GUI.WindowFunction)Stats : Draw, build ? "Superlaser" : "Far Future Weaponry");
            rect.x = Mathf.Clamp(rect.x, 0, Mathf.Max(0, wide - rect.width)); rect.y = Mathf.Clamp(rect.y, 0, Mathf.Max(0, high - rect.height));
            bool over = rect.Contains(Event.current.mousePosition);
            if (build) over |= BuildGuideView.Draw(rect, wide, high);
            GUI.matrix = keep;
            if (over != locked)
            {
                locked = over;
                if (over) InputLockManager.SetControlLock(ControlTypes.ALLBUTCAMERAS, Lock); else InputLockManager.RemoveControlLock(Lock);
            }
        }

        bool built; LaserStats stats; float nextStats; Part[] lit = new Part[0];

        void Stats(int id)
        {
            if (right == null) { right = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleRight }; wrap = new GUIStyle(GUI.skin.label) { wordWrap = true }; wrap.normal.textColor = new Color(1, 0.7f, 0.25f); }
            // (worked out between layouts, not between a layout and its drawing)
            if (Event.current.type == EventType.Layout && Time.unscaledTime >= nextStats)
            {
                nextStats = Time.unscaledTime + 0.3f;
                stats = LaserStats.Of(EditorLogic.fetch != null && EditorLogic.fetch.ship != null ? EditorLogic.fetch.ship.parts : null);
            }
            LaserStats s = stats; Part[] over = new Part[0];
            if (s == null || s.Rows.Count == 0) GUILayout.Label(s?.Issue ?? "No beam generator", s?.Issue != null ? wrap : GUI.skin.label);
            else
            {
                foreach (LaserStats.Row r in s.Rows)
                {
                    Line(r.Name, r.Power.ToString("N0"));
                    if (Event.current.type == EventType.Repaint && GUILayoutUtility.GetLastRect().Contains(Event.current.mousePosition)) over = new[] { r.Source, r.Out };
                }
                if (s.Rows.Count > 1) Line("Total", s.Total.ToString("N0"));
                GUILayout.Space(6);
                Line("Dampening", $"{s.Have:N0} / {s.Need:N0}", s.Have < s.Need * (1 - 1e-9));
                if (s.Seconds > 0) Line("Firing time", s.Seconds < 10 ? $"{s.Seconds:0.0} s" : $"{s.Seconds:N0} s");
                if (s.Energy > 0) Line("Firing energy", ModuleFFWAccumulator.Amount(s.Energy));
                if (s.HeatMW > 0) Line("Heat", $"{s.HeatMW:N1} MW");
                if (s.Issue != null) { GUILayout.Space(6); GUILayout.Label(s.Issue, wrap); }
            }
            GUILayout.Space(6);
            if (GUILayout.Button(BuildGuideView.Open ? "Close guide" : "Guide")) { BuildGuideView.Open = !BuildGuideView.Open; BuildGuideView.Reset(); }
            if (Event.current.type == EventType.Repaint) Light(over);
            GUI.DragWindow();
        }

        // The tributary under the mouse lit up on the ship: where it starts, and where it leaves.
        void Light(Part[] now)
        {
            foreach (Part p in lit) if (p != null && Array.IndexOf(now, p) < 0) p.SetHighlight(false, false);
            foreach (Part p in now) if (p != null) p.SetHighlight(true, false);
            lit = now;
        }

        static void Line(string what, string much, bool bad = false)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(what); GUILayout.FlexibleSpace();
            Color was = GUI.color; if (bad) GUI.color = new Color(1, 0.45f, 0.35f);
            GUILayout.Label(much, right);
            GUI.color = was;
            GUILayout.EndHorizontal();
        }
        static GUIStyle right, wrap;

        GUIStyle head, note;
        static readonly string[] Shown = { "Gilly", "Mun", "Kerbin", "Jool" };

        void Draw(int id)
        {
            if (head == null)
            {
                head = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
                note = new GUIStyle(GUI.skin.label) { fontSize = 11, wordWrap = true }; note.normal.textColor = new Color(0.7f, 0.74f, 0.74f);
            }
            if (Planets.Warning is string bad) { GUILayout.Label(bad, note); GUILayout.Space(6); }
            GUILayout.Label("When a planet is destroyed", head);
            Toggle(ref FfwOptions.Pieces, "Planets and moons break into pieces");
            GUILayout.Label(!FfwOptions.Pieces ? "Off: nothing's left of them but the KSC's piece of Kerbin. The pieces aren't loaded the next time KSP starts" + (ChunkBodies.Loaded ? "; craft at them then are put in orbit where they would be." : ".")
                : ChunkBodies.Loaded ? "On: small ones into 2, medium ones (300 km and up) into 3, Eve into 4. Each piece is a body to fly to and land on." : "Restart KSP to load them: they're made as it starts.", note);
            Toggle(ref FfwOptions.Asteroids, "Spawn asteroids");
            GUILayout.Label($"Class I asteroids left round it, more for a bigger body: {DebrisAsteroids.Count(200000)} for the Mun, {DebrisAsteroids.Count(600000)} for Kerbin, at most {DebrisAsteroids.Most}.", note);
            GUILayout.Space(6);
            GUILayout.Label("Beam power to destroy a planet", head);
            double least = Slide("Least", Superlaser.DestroyMin, 1e4, 1e8, v => v.ToString("N0"));
            double most = Slide("Most", Superlaser.DestroyMax, 1e4, 1e9, v => v.ToString("N0"));
            // (whichever was moved pushes the other)
            if (least != Superlaser.DestroyMin) { Superlaser.DestroyMin = least; Superlaser.DestroyMax = Math.Max(most, least); }
            else if (most != Superlaser.DestroyMax) { Superlaser.DestroyMax = most; Superlaser.DestroyMin = Math.Min(least, most); }
            Superlaser.DestroyRate = Slide("Scaling with mass", Superlaser.DestroyRate, 0.01, 100, v => v.ToString(v < 1 ? "0.00" : "0.0") + "×");
            string s = "";
            foreach (string n in Shown)
            {
                CelestialBody b = FlightGlobals.fetch != null ? FlightGlobals.GetBodyByName(n) : null;
                if (b != null && !PlanetKill.IsDestroyed(b)) s += (s.Length > 0 ? ",  " : "") + $"{n} {Superlaser.PowerToDestroy(b.Mass):N0}";
            }
            GUILayout.Label(s, note);
            PutBack();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Default power"))
            { Superlaser.DestroyMin = Superlaser.MinDestroyPower; Superlaser.DestroyMax = Superlaser.MaxDestroyPower; Superlaser.DestroyRate = 1; changed = true; }
            if (GUILayout.Button("Close")) { if (button != null) button.SetFalse(false); Close(); }
            GUILayout.EndHorizontal();
            GUI.DragWindow();
        }

        // Destroyed or cratered planets, each with a button to put it back (asked twice if that loads the game again).
        string sure, reset; Vector2 at;
        void PutBack()
        {
            var list = HighLogic.CurrentGame != null ? Resets.List() : null;
            if (list == null || list.Count == 0) { sure = null; return; }
            GUILayout.Space(6);
            GUILayout.Label("Destroyed and cratered planets", head);
            string not = Resets.Not();
            if (list.Count > 6) at = GUILayout.BeginScrollView(at, GUILayout.Height(190));
            foreach (var kv in list)
            {
                int marks = Resets.Marks(kv.Key);
                GUILayout.BeginHorizontal();
                GUILayout.Label(kv.Key, GUILayout.Width(110));
                GUILayout.Label(kv.Value ? "destroyed" : marks == 1 ? "1 crater" : marks + " craters", GUILayout.Width(110));
                GUI.enabled = not == null;
                if (GUILayout.Button(sure == kv.Key ? "Yes, reset it" : "Reset"))
                {
                    if (!kv.Value || sure == kv.Key) { reset = kv.Key; sure = null; } else sure = kv.Key;
                }
                GUI.enabled = true;
                GUILayout.EndHorizontal();
            }
            if (list.Count > 6) GUILayout.EndScrollView();
            if (not != null) GUILayout.Label(not, note);
            else if (sure != null) GUILayout.Label($"This puts {sure} back as it was, without its craters, and loads the scene again. Craft at its pieces are put in orbit round it"
                + (sure == PlanetKill.Home ? "; those landed on the KSC's piece stay there" : "") + $". The game as it is now is kept as the save \"{Resets.Before}\".", note);
            else GUILayout.Label("Reset puts one back and clears its craters.", note);
            GUILayout.Space(6);
        }

        void Update() { if (reset == null) return; string r = reset; reset = null; Resets.Do(r); }

        void Toggle(ref bool v, string text) { bool now = GUILayout.Toggle(v, " " + text); if (now != v) { v = now; changed = true; } }

        // (each step of the slider the same factor; two digits, so the numbers are round ones)
        double Slide(string text, double v, double lo, double hi, Func<double, string> show)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(text, GUILayout.Width(120));
            float at = Mathf.Clamp((float)Math.Log10(v), (float)Math.Log10(lo), (float)Math.Log10(hi));
            float now = GUILayout.HorizontalSlider(at, (float)Math.Log10(lo), (float)Math.Log10(hi), GUILayout.Width(140));
            GUILayout.Label(show(v), GUILayout.Width(100));
            GUILayout.EndHorizontal();
            if (Mathf.Abs(now - at) < 1e-4f) return v;
            changed = true;
            double r = Math.Pow(10, now), unit = Math.Pow(10, Math.Floor(Math.Log10(r)) - 1);
            return Math.Max(lo, Math.Min(hi, Math.Round(r / unit) * unit));
        }
    }
}
