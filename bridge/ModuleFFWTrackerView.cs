using BDArmory.UI;

[assembly: KSPAssembly("FarFutureWeaponry.BDArmory", 1, 0)]
[assembly: KSPAssemblyDependency("BDArmory", 1, 0)]
[assembly: KSPAssemblyDependency("FarFutureWeaponry", 1, 3)]

namespace FarFutureWeaponry.BDA
{
    /// <summary>
    /// Puts a tracker sensor's view (CommNet Signal Map, Consciousness Readout) in BDArmory's weapon manager, Modules tab,
    /// where its radars and cameras are; clicking it opens or closes the view (TrackerViews). This is the only class built
    /// against BDArmory (FarFutureWeaponry.BDArmory.dll; see tools/build.py), so the main plugin still loads without it.
    /// </summary>
    public class ModuleFFWTrackerView : PartModule, IBDWMModule
    {
        public string Name => TrackerViews.Title(part);
        public bool Enabled => TrackerViews.IsOpen(part);
        public void Toggle() => TrackerViews.Toggle(part);
    }
}
