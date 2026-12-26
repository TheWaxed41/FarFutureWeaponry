using FarFutureWeaponry.Core;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>The guide's window, beside the superlaser's stats in the editor (<see cref="BuildGuide"/>).</summary>
    internal static class BuildGuideView
    {
        const int Id = 0x46465754; const float Wide = 360, RowH = 24, Gap = 9;
        static Rect rect = new Rect(-1, 0, Wide, 100); static int tab;
        static GUIStyle step, box, note;
        internal static bool Open;

        /// <summary>Drawn at the UI's scale (the screen this wide and high in it); beside this window. True if the mouse is on it.</summary>
        internal static bool Draw(Rect beside, float wide, float high)
        {
            if (!Open) return false;
            if (rect.x < 0) rect = new Rect(Mathf.Max(0, beside.x - Wide - 8), beside.y, Wide, 100);
            rect = GUILayout.Window(Id, rect, Window, "Guide");
            rect.x = Mathf.Clamp(rect.x, 0, Mathf.Max(0, wide - rect.width)); rect.y = Mathf.Clamp(rect.y, 0, Mathf.Max(0, high - rect.height));
            return rect.Contains(Event.current.mousePosition);
        }
        /// <summary>Beside the stats again, the next time it's opened.</summary>
        internal static void Reset() { rect = new Rect(-1, 0, Wide, 100); }

        static void Window(int id)
        {
            if (step == null)
            {
                step = new GUIStyle(GUI.skin.label) { wordWrap = true, fontSize = 13 };
                box = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 12, wordWrap = false, padding = new RectOffset(2, 2, 0, 0), margin = new RectOffset() };
                box.normal.textColor = Color.white;
                note = new GUIStyle(step); note.normal.textColor = new Color(1, 0.7f, 0.25f);
            }
            GUILayout.BeginHorizontal();
            for (int i = 0; i < BuildGuide.All.Length; i++)
                if (GUILayout.Toggle(tab == i, BuildGuide.All[i].Name, GUI.skin.button) && tab != i) { tab = i; rect.height = 100; }
            GUILayout.EndHorizontal();
            BuildGuide g = BuildGuide.All[tab];
            GUILayout.Space(4);
            Picture(g, GUILayoutUtility.GetRect(Wide - 30, g.Stack.Length * (RowH + Gap)));
            for (int i = 0; i < g.Steps.Length; i++)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label($"{i + 1}.", step, GUILayout.Width(18)); GUILayout.Label(g.Steps[i], step);
                GUILayout.EndHorizontal();
            }
            string need = Need(g == BuildGuide.Bomb);
            if (need != null) { GUILayout.Space(4); GUILayout.Label(need, note); }
            GUI.DragWindow();
        }

        // What it takes to destroy the home planet, as it's set now.
        static string Need(bool bomb)
        {
            CelestialBody b = FlightGlobals.fetch != null ? FlightGlobals.GetHomeBody() : null;
            if (b == null) return null;
            double mass = PlanetKill.originals.TryGetValue(b.bodyName, out PlanetKill.Original o) ? o.Mass : b.Mass, power = Superlaser.PowerToDestroy(mass);
            return bomb ? $"{b.bodyName} takes {ModuleFFWAccumulator.Amount(BombBurst.Needs(power))} stored, set off within 1 km of the ground. Keep the electricity on: without it, it goes off by itself."
                        : $"{b.bodyName} takes {power:N0} power in all.";
        }

        static readonly Color plain = new Color(0.95f, 0.97f, 1), green = new Color(0.35f, 1, 0.45f), steel = new Color(0.24f, 0.28f, 0.33f), cable = new Color(1, 0.62f, 0.2f);

        // The parts stacked as they're built, numbered by their steps, with the beam going up through them.
        static void Picture(BuildGuide g, Rect r)
        {
            if (Event.current.type != EventType.Repaint) return;
            const float W = 178, SideW = 118; float x = r.xMax - W - 4, y = r.y;
            for (int i = 0; i < g.Stack.Length; i++)
            {
                BuildGuide.Block b = g.Stack[i]; var at = new Rect(x, y, W, RowH);
                if (b.Beam > 0) Fill(new Rect(at.center.x - (b.Beam > 1 ? 4 : 2.5f), y - Gap, b.Beam > 1 ? 8 : 5, Gap), b.Beam > 1 ? green : plain);
                if (b.Kind == BeamPartKind.Generator)
                {
                    var side = new Rect(r.x + 4, y, SideW, RowH);
                    Fill(new Rect(side.xMax, side.center.y - 2, at.x - side.xMax, 4), cable);
                    Block(side, $"{g.SideStep}  {g.Side}");
                }
                Block(at, $"{b.Step}  {b.Text}");
                y += RowH + Gap;
            }
        }
        static void Block(Rect r, string text) { Fill(r, new Color(0.55f, 0.6f, 0.66f)); Fill(new Rect(r.x + 1, r.y + 1, r.width - 2, r.height - 2), steel); box.Draw(r, text, false, false, false, false); }
        static void Fill(Rect r, Color c) { Color was = GUI.color; GUI.color = c; GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = was; }
    }
}
