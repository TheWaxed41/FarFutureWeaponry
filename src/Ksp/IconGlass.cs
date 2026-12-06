using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// See-through glass in the part list icons. KSP makes each part's icon by swapping every material for one of its
    /// "ScreenSpaceMask" icon shaders (PartLoader.SetPartIconMaterials), and only "KSP/Bumped Specular (Transparent)"
    /// gets a transparent one: our glass (KSP/Alpha/Translucent*) came out opaque. Once at the main menu, every FFW
    /// part's icon material whose part material (matched by name) is translucent gets the transparent icon shader, with
    /// the part material's colour and alpha.
    /// </summary>
    internal static class IconGlass
    {
        const string IconShader = "KSP/ScreenSpaceMaskBumpedSpecular(Transparent)";
        static readonly int ColorId = Shader.PropertyToID("_Color"), BumpId = Shader.PropertyToID("_BumpMap");

        public static void Fix()
        {
            Shader icon = Shader.Find(IconShader);
            if (icon == null) { Log.Warn($"No {IconShader} shader: glass stays opaque in part icons."); return; }
            int fixedCount = 0;
            foreach (AvailablePart ap in PartLoader.LoadedPartsList)
            {
                if (ap?.partPrefab == null || ap.iconPrefab == null || ap.partUrl == null || !ap.partUrl.StartsWith("FarFutureWeaponry/")) continue;
                foreach (Renderer pr in ap.partPrefab.GetComponentsInChildren<Renderer>(true))
                    foreach (Material pm in pr.sharedMaterials)
                    {
                        if (pm == null || pm.shader == null || !pm.shader.name.Contains("Alpha/Translucent")) continue;
                        foreach (Renderer ir in ap.iconPrefab.GetComponentsInChildren<Renderer>(true))
                        {
                            Material[] ms = ir.sharedMaterials;
                            bool changed = false;
                            for (int i = 0; i < ms.Length; i++)
                            {
                                if (ms[i] == null || ms[i].name != pm.name || ms[i].shader == icon) continue;
                                ms[i].shader = icon;
                                if (pm.HasProperty(ColorId)) ms[i].SetColor(ColorId, pm.GetColor(ColorId));
                                if (ms[i].HasProperty(BumpId) && ms[i].GetTexture(BumpId) == null) ms[i].SetTexture(BumpId, Texture2D.normalTexture);
                                changed = true; fixedCount++;
                            }
                            if (changed) ir.sharedMaterials = ms;
                        }
                    }
            }
            if (fixedCount > 0) Log.Info($"Part icons: {fixedCount} glass material(s) made see-through.");
        }
    }
}
