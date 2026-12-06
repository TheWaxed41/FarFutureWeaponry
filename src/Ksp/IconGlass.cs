using System.Collections.Generic;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// See-through glass in the part list icons. KSP makes each part's icon by swapping every material for one of its
    /// "ScreenSpaceMask" icon shaders (PartLoader.SetPartIconMaterials), and our glass (KSP/Alpha/Translucent*) gets an
    /// opaque one. Giving it the transparent icon shader didn't work (0.32.0): the editor rewrites every icon
    /// material's colour, alpha included, when it tints the icons (EditorPartIcon.SetPartColor), so the glass flipped
    /// between solid and black. So once at the main menu, the glass is left out of FFW parts' icons: each icon renderer
    /// whose materials are all glass (matched by name with the part's translucent materials) is switched off, and
    /// what's inside shows. Icons are cloned from the icon prefab, so the change carries over.
    /// </summary>
    internal static class IconGlass
    {
        public static void Fix()
        {
            int hidden = 0;
            var glass = new HashSet<string>();
            foreach (AvailablePart ap in PartLoader.LoadedPartsList)
            {
                if (ap?.partPrefab == null || ap.iconPrefab == null || ap.partUrl == null || !ap.partUrl.StartsWith("FarFutureWeaponry/")) continue;
                glass.Clear();
                foreach (Renderer pr in ap.partPrefab.GetComponentsInChildren<Renderer>(true))
                    foreach (Material pm in pr.sharedMaterials)
                        if (pm != null && pm.shader != null && pm.shader.name.Contains("Alpha/Translucent")) glass.Add(pm.name);
                if (glass.Count == 0) continue;
                foreach (Renderer ir in ap.iconPrefab.GetComponentsInChildren<Renderer>(true))
                {
                    Material[] ms = ir.sharedMaterials;
                    bool all = ms.Length > 0;
                    foreach (Material m in ms) if (m == null || !glass.Contains(m.name)) { all = false; break; }
                    if (!all || !ir.enabled) continue;
                    ir.enabled = false;
                    hidden++;
                }
            }
            if (hidden > 0) Log.Info($"Part icons: {hidden} glass renderer(s) left out (see-through).");
        }
    }
}
