using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using FarFutureWeaponry.Core;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// What's left of Kerbin after the superlaser: a fragment, about a tenth of it, round the KSC (<see cref="ChunkField"/>).
    /// <para>Its terrain is reshaped by a terrain mod (<see cref="PQSMod_FFWChunk"/>, run last of all of Kerbin's), and
    /// drawn grey and black with glowing cracks (the FFW chunk shader, in place of Kerbin's own, Parallax's included). In
    /// scaled space (from far off and on the map) it's a mesh of the same shape with the same shader. The look of its KSC
    /// face is a map of the field's craters and cracks, drawn per pixel by both, so they match (made once, in the
    /// background, from the moment Kerbin's hit, and kept in PluginData).</para>
    /// <para>Its centre, for KSP (gravity, orbits, spin, latitude and altitude), is its own middle, not Kerbin's
    /// (<see cref="Recentre"/>); its ground and the KSC don't move. Its KSC face is Kerbin's ground, kept as a map of heights
    /// (<see cref="Gather"/>), so none of Kerbin's own terrain mods run while it's a fragment.</para>
    /// <para>Its water, air, clouds and other places to land go: every site but the KSC, stock ones and other mods'.</para>
    /// <para><see cref="Apply"/> on the explosion and on every load of a save where it happened; <see cref="Restore"/>
    /// on reverting to before (or loading another save).</para>
    /// </summary>
    internal static class KerbinChunk
    {
        internal static ChunkField Field;           // (while Kerbin is a chunk)
        static CelestialBody body;
        static PQSMod_FFWChunk mod;
        static Material terrainMat, looseMat, ownSurface;
        internal static readonly string Name = ChunkPiece.NameOf("Kerbin", 1);      // (on the map, and its files)
        static string ownName, ownAdjective;

        // what we change, to put back
        static readonly List<KeyValuePair<GameObject, bool>> hidden = new List<KeyValuePair<GameObject, bool>>();
        static readonly List<PQSMod> modsOff = new List<PQSMod>();
        static PQSLandControl landControl; static bool landScatter;
        static Mesh scaledMesh, ownMesh; static Material scaledMat; static Material[] ownScaledMats;

        public static bool Active => Field != null;

        internal const double ClearRadians = 0.03;      // sites further than this from the KSC go (about 18 km)

        /// <summary>The KSC's direction from Kerbin's centre in its terrain's frame.</summary>
        internal static Vector3d KscDirection(CelestialBody b)
        {
            if (Active && b == body) return axis;
            if (b.pqsController != null)
                foreach (PQSCity c in b.pqsController.GetComponentsInChildren<PQSCity>(true))
                    if (c != null && c.name == "KSC" && c.repositionRadial.sqrMagnitude > 1e-6) return ((Vector3d)c.repositionRadial).normalized;
            return b.GetRelSurfaceNVector(-0.0972, -74.5577).normalized;
        }

        internal static ChunkField FieldFor(CelestialBody b)
        {
            if (Active && b == body) return Field;
            if (prepared != null && preparedFor == KeyOf(b)) return prepared;
            Vector3d d = KscDirection(b);
            double r = b.pqsController != null ? b.pqsController.radius : b.Radius;
            return new ChunkField(r, d.x, d.y, d.z);
        }

        /// <summary>Whether this world position is over the chunk's KSC face (not off its broken sides or past them).</summary>
        internal static bool OverCap(CelestialBody b, ChunkField f, Vector3d world)
        {
            Vector3d rel = b.GetRelSurfaceNVector(b.GetLatitude(world), b.GetLongitude(world));
            return f.OnCap(rel.x, rel.y, rel.z);
        }

        // ---- Applying it ----

        internal static void Apply(CelestialBody b)
        {
            if (b == null) return;
            if (Active) { if (body == b) Refresh(); return; }
            Prepare(b);
            // (while its terrain and sites are still Kerbin's)
            Vector3d ksc = KscDirection(b);
            GatherRest(b);
            axis = ksc; body = b;
            Field = prepared;
            Field.Ground = ground;
            try { Sites(b); } catch (Exception e) { Log.Warn($"superlaser: Kerbin's sites: {e}"); }
            OtherMods.SitesOff(b);      // (by where they are from Kerbin's centre)
            try { Recentre(b); } catch (Exception e) { Log.Warn($"superlaser: moving Kerbin's centre: {e}"); }
            try { Terrain(b); } catch (Exception e) { Log.Warn($"superlaser: Kerbin's terrain: {e}"); }
            try { WaterAndAir(b); } catch (Exception e) { Log.Warn($"superlaser: Kerbin's water and air: {e}"); }
            try { OtherMods.Off(b); } catch (Exception e) { Log.Warn($"superlaser: other mods on Kerbin: {e}"); }
            try { Scaled(b); } catch (Exception e) { Log.Warn($"superlaser: Kerbin's scaled body: {e}"); }
            Rebuild(b.pqsController, true);
            SpawnPoints(b);
            ownName = b.bodyDisplayName; ownAdjective = b.bodyAdjectiveDisplayName;
            b.bodyDisplayName = Name + "^N"; b.bodyAdjectiveDisplayName = Name;
            Update();       // (its scaled body at once, if it's ready)
            strayUntil = Time.frameCount + 4; nextMarkers = 0;
            Log.Info($"superlaser: Kerbin is now a fragment round the KSC, its centre {Field.Base / 1000:0} km under it");
        }

        /// <summary>After a scene change: what other mods (and KSP) set up again.</summary>
        internal static void Refresh()
        {
            if (!Active || body == null) return;
            if (asleep) Rebuild(body.pqsController);
            try { WaterAndAir(body); } catch (Exception e) { Log.Warn($"superlaser: Kerbin's water and air: {e}"); }
            try { OtherMods.Off(body); } catch (Exception e) { Log.Warn($"superlaser: other mods on Kerbin: {e}"); }
            try { LaunchSitesOff(); } catch (Exception e) { Log.Warn($"superlaser: Kerbin's launch sites: {e}"); }
            if (ScaledReady != null) Swap();
        }

        // ---- Kerbin's own ground ----
        // Its heights round the KSC, asked of its terrain a few at a time (it's slow, and only KSP's main thread can):
        // before the shot, while a superlaser's about; the rest when it breaks. Kept in PluginData for the next time.

        static GroundMap ground; static string groundKey; static Func<Vector3d, bool, double> groundAt; static int groundBad;

        static void StartGround(CelestialBody b)
        {
            if (ground != null || b.pqsController == null || Active) return;
            // (KSP's own way of asking that counts flattened ground)
            var how = typeof(PQS).GetMethod("GetSurfaceHeight", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic, null, new[] { typeof(Vector3d), typeof(bool) }, null);
            PQS pqs = b.pqsController;
            groundAt = how != null ? (Func<Vector3d, bool, double>)Delegate.CreateDelegate(typeof(Func<Vector3d, bool, double>), pqs, how) : (d, _) => pqs.GetSurfaceHeight(d);
            ground = new GroundMap(); groundBad = 0;
            // (its name: the shape of the ground at a few places, so another terrain isn't taken for this one)
            ChunkField f = FieldFor(b);
            var key = new System.Text.StringBuilder(f.Radius.ToString("R"));
            for (int i = 0; i < 24; i++)
            {
                double r = 0.02 + 0.02 * i, a = i * 2.4;
                f.FromMap(r * Math.Cos(a), r * Math.Sin(a), out double x, out double y, out double z);
                key.Append(' ').Append(groundAt(new Vector3d(x, y, z), true).ToString("0"));
            }
            groundKey = Stable(key.ToString()).ToString("X8");
            // (3.22 called them Kerbinx01...: the same maps)
            try
            {
                if (Directory.Exists(Files))
                    foreach (string old in Directory.GetFiles(Files, "Kerbinx0*.bin"))
                    {
                        string to = Path.Combine(Files, Path.GetFileName(old).Replace("Kerbinx0", "Kerbin-0"));
                        if (File.Exists(to)) File.Delete(old); else File.Move(old, to);
                    }
            }
            catch (Exception e) { Log.Warn($"superlaser: renaming the pieces' maps: {e.Message}"); }
            ReadGround(ground, Name);
        }

        internal static string Files => Path.Combine(KSPUtil.ApplicationRootPath, "GameData/FarFutureWeaponry/PluginData");
        static string GroundPath(string piece) => Path.Combine(Files, $"{piece}-ground-1-{groundKey}.bin");

        /// <summary>A piece's ground, if it's been kept from this same Kerbin.</summary>
        internal static void ReadGround(GroundMap into, string piece)
        {
            if (groundKey == null) return;
            try { if (File.Exists(GroundPath(piece))) FillFrom(into, GroundPath(piece)); }
            catch (Exception e) { Log.Warn($"superlaser: {piece}'s ground, kept: {e.Message}"); }
        }

        static bool FillFrom(GroundMap into, string path)
        {
            byte[] raw = File.ReadAllBytes(path);
            if (raw.Length != into.Count * 4) return false;
            var h = new float[into.Count]; Buffer.BlockCopy(raw, 0, h, 0, raw.Length);
            into.Fill(h);
            return true;
        }

        /// <summary>A piece's ground from the last time any was kept (Kerbin's terrain never started this session).</summary>
        internal static bool KeptGround(GroundMap into, string piece)
        {
            try
            {
                string kept = null;
                if (Directory.Exists(Files)) foreach (string f in Directory.GetFiles(Files, piece + "-ground-1-*.bin")) if (kept == null || File.GetLastWriteTimeUtc(f) > File.GetLastWriteTimeUtc(kept)) kept = f;
                if (kept == null || !FillFrom(into, kept)) return false;
                Log.Info($"superlaser: {piece}'s ground from {Path.GetFileName(kept)}");
                return true;
            }
            catch (Exception e) { Log.Warn($"superlaser: {piece}'s ground, kept: {e.Message}"); return false; }
        }

        /// <summary>Goes on with the map of Kerbin's ground for this long (ms).</summary>
        internal static void Gather(CelestialBody b, double ms)
        {
            if (Active || b == null || b.pqsController == null || !HasMods(b.pqsController)) return;
            if (ground == null) StartGround(b);
            if (ground == null || ground.Ready) return;
            GatherInto(ground, prepared ?? (gatherField ?? (gatherField = FieldFor(b))), b, ms, Name);
        }

        /// <summary>Goes on asking Kerbin's terrain for a piece's ground, for this long (ms); keeps it once it's all there.</summary>
        internal static void GatherInto(GroundMap ground, ChunkField f, CelestialBody b, double ms, string piece)
        {
            if (Active || ground.Ready || ms <= 0 || groundAt == null || b.pqsController == null || !HasMods(b.pqsController)) return;
            double r = b.pqsController.radius;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            while (!ground.Ready && sw.Elapsed.TotalMilliseconds < ms)
                for (int i = 0; i < 40 && !ground.Ready; i++)
                {
                    if (!ground.Next(out double a, out double c)) continue;
                    f.FromMap(a, c, out double x, out double y, out double z);
                    double h = groundAt(new Vector3d(x, y, z), true) - r;
                    if (double.IsNaN(h) || Math.Abs(h) > 20000) { h = 0; groundBad++; }
                    ground.Put(h);
                }
            if (!ground.Ready) return;
            Log.Info($"superlaser: {piece}'s ground mapped ({ground.Count} points{(groundBad > 0 ? $", {groundBad} unreadable" : "")})");
            if (groundBad > 0) return;
            float[] all = ground.H; string path = GroundPath(piece);
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    var raw = new byte[all.Length * 4]; Buffer.BlockCopy(all, 0, raw, 0, raw.Length);
                    Directory.CreateDirectory(Path.GetDirectoryName(path)); File.WriteAllBytes(path, raw);
                }
                catch (Exception e) { Log.Warn($"superlaser: keeping {piece}'s ground: {e.Message}"); }
            });
        }
        /// <summary>Which Kerbin this is, for its ground's files, if its terrain can say.</summary>
        internal static void KnowGround(CelestialBody b) { if (ground == null && !Active && b.pqsController != null && HasMods(b.pqsController)) StartGround(b); }
        internal static bool GroundReady => ground != null && ground.Ready;
        static ChunkField gatherField;
        // (its terrain mods found: else it'd answer with a bare sphere)
        static readonly System.Reflection.FieldInfo pqsMods = typeof(PQS).GetField("mods", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
        static bool HasMods(PQS pqs) => pqsMods == null ? pqs.isStarted : pqsMods.GetValue(pqs) is Array a && a.Length > 0;

        static void GatherRest(CelestialBody b)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            try { Gather(b, 60000); } catch (Exception e) { Log.Warn($"superlaser: Kerbin's ground: {e}"); }
            if (sw.ElapsedMilliseconds > 100) Log.Info($"superlaser: the rest of Kerbin's ground took {sw.ElapsedMilliseconds} ms");
            if (ground != null && ground.Ready) return;
            ground = new GroundMap();
            if (KeptGround(ground, Name)) return;
            ground = null;
            Log.Warn("superlaser: Kerbin's ground couldn't be read: the fragment is at sea level");
        }

        // ---- Its centre ----

        static Vector3d axis = Vector3d.up;     // the KSC's direction (the terrain's frame), the same from either centre

        /// <summary>From Kerbin's old centre to the fragment's (world axes, m).</summary>
        internal static Vector3d ShiftOf(CelestialBody b)
        {
            Vector3d d = KscDirection(b) * FieldFor(b).Shift;
            return b.pqsController != null ? (QuaternionD)b.pqsController.transform.rotation * d : (QuaternionD)b.transform.rotation * d;
        }

        /// <summary>How high (m) the fragment's ground is here, over the KSC's sea level.</summary>
        internal static double GroundAltitude(CelestialBody b, double lat, double lon)
        {
            if (!Active || b != body) return b.TerrainAltitude(lat, lon, true);
            Vector3d d = b.GetRelSurfaceNVector(lat, lon);
            return Field.At(d.x, d.y, d.z).Height - Field.Base;
        }

        /// <summary>The direction (the terrain's frame) from Kerbin's old centre to this place (world).</summary>
        internal static Vector3d OldDirection(CelestialBody b, Vector3d world)
        {
            Vector3d d = b.GetRelSurfaceNVector(b.GetLatitude(world), b.GetLongitude(world));
            if (!Active || b != body || sizes == null) return d;
            return (d * (world - b.position).magnitude + axis * Field.Shift).normalized;
        }

        sealed class Placed
        {
            public PQSCity City; public PQSCity2 City2; public Vector3 At, Radial; public Quaternion Turn;
            public double Offset, Lat, Lon, Alt; public bool ToSphere, ToGround, Upright, Snap;
        }
        static readonly List<Placed> placed = new List<Placed>();

        sealed class Sizes
        {
            public double Radius, PqsRadius, MapMax, Off, OffHigh; public float Rotating; public PQSMod_CelestialBodyTransform Link;
            public ScaledSpaceFader Fader; public float Start, End, StartHigh, EndHigh;
        }
        static Sizes sizes;
        const float TerrainFrom = 250000, ScaledFrom = 240000;      // m over the KSC's level (its corners rise to about 190 km)

        // KSP takes a body for a sphere round its centre: made smaller, down to the KSC's level from the new centre. What's
        // on the ground is put back where it was. (PlanetKill moves the body itself, and sets its pull.)
        static void Recentre(CelestialBody b)
        {
            PQS pqs = b.pqsController;
            var s = sizes = new Sizes { Radius = b.Radius, Rotating = b.inverseRotThresholdAltitude };
            Vector3d shift = axis * Field.Shift;
            if (pqs != null)
            {
                double High(Vector3d d) => groundAt != null ? groundAt(d, true) : pqs.GetSurfaceHeight(d);
                s.PqsRadius = pqs.radius; s.MapMax = pqs.mapMaxHeight;
                // the KSC and what's by it: where each was, from the new centre
                foreach (PQSCity c in pqs.GetComponentsInChildren<PQSCity>(true))
                {
                    if (c == null || !c.modEnabled || c.transform.parent != pqs.transform) continue;
                    Vector3d dir = ((Vector3d)c.repositionRadial).normalized, was = c.transform.localPosition;
                    if (dir.sqrMagnitude > 0.5)
                    {
                        if (c.repositionToSphereSurface) was = dir * (High(dir) + (c.repositionToSphereSurfaceAddHeight ? c.repositionRadiusOffset : 0));
                        else if (c.repositionToSphere) was = dir * (pqs.radius + c.repositionRadiusOffset);
                    }
                    if (was.magnitude < pqs.radius * 0.5) continue;
                    placed.Add(new Placed { City = c, At = c.transform.localPosition, Turn = c.transform.localRotation, Radial = c.repositionRadial, Offset = c.repositionRadiusOffset, ToSphere = c.repositionToSphere, ToGround = c.repositionToSphereSurface, Upright = c.reorientToSphere });
                    if (c.reorientToSphere) c.transform.localRotation = Quaternion.FromToRotation(c.reorientInitialUp, (Vector3)was.normalized) * Quaternion.AngleAxis(c.reorientFinalAngle, Vector3.up);
                    Vector3d now = was - shift;
                    c.transform.localPosition = now;
                    c.repositionRadial = (Vector3)now; c.repositionRadiusOffset = now.magnitude - Field.Base;
                    c.repositionToSphere = true; c.repositionToSphereSurface = false; c.reorientToSphere = false;
                }
                foreach (PQSCity2 c in pqs.GetComponentsInChildren<PQSCity2>(true))
                {
                    if (c == null || !c.modEnabled || c.transform.parent != pqs.transform) continue;
                    Vector3d dir = b.GetRelSurfaceNVector(c.lat, c.lon);
                    Vector3d now = dir * (c.snapToSurface ? High(dir) + c.snapHeightOffset : pqs.radius + c.alt) - shift;
                    placed.Add(new Placed { City2 = c, At = c.transform.localPosition, Turn = c.transform.localRotation, Lat = c.lat, Lon = c.lon, Alt = c.alt, Snap = c.snapToSurface });
                    Vector3d n = now.normalized;
                    c.lat = Math.Asin(n.y) * 180 / Math.PI; c.lon = Math.Atan2(n.z, n.x) * 180 / Math.PI; c.alt = now.magnitude - Field.Base; c.snapToSurface = false;
                    c.transform.localPosition = now;
                }
                Field.Extent(out double low, out double high);
                pqs.radius = Field.Base; pqs.mapMaxHeight = high - Field.Base;
                // its terrain is drawn from further up: its corners are high
                s.Link = pqs.GetComponentInChildren<PQSMod_CelestialBodyTransform>(true);
                if (s.Link != null)
                {
                    s.Off = s.Link.deactivateAltitude; s.OffHigh = s.Link.highQualityShaderDeactivateAltitude;
                    s.Link.deactivateAltitude = TerrainFrom; if (s.OffHigh > 0) s.Link.highQualityShaderDeactivateAltitude = TerrainFrom;
                }
            }
            s.Fader = b.scaledBody != null ? b.scaledBody.GetComponent<ScaledSpaceFader>() : null;
            if (s.Fader != null)
            {
                s.Start = s.Fader.fadeStart; s.End = s.Fader.fadeEnd; s.StartHigh = s.Fader.highQualityShaderFadeStart; s.EndHigh = s.Fader.highQualityShaderFadeEnd;
                s.Fader.fadeStart = ScaledFrom; s.Fader.fadeEnd = TerrainFrom;
                if (s.StartHigh > 0) s.Fader.highQualityShaderFadeStart = ScaledFrom;
                if (s.EndHigh > 0) s.Fader.highQualityShaderFadeEnd = TerrainFrom;
            }
            b.Radius = Field.Base;
            b.inverseRotThresholdAltitude = TerrainFrom;     // (it stands still under a ship low over any of it)
        }

        static void CentreBack(CelestialBody b)
        {
            Sizes s = sizes; sizes = null;
            if (s == null) return;
            b.Radius = s.Radius; b.inverseRotThresholdAltitude = s.Rotating;
            if (b.pqsController != null) { b.pqsController.radius = s.PqsRadius; b.pqsController.mapMaxHeight = s.MapMax; }
            if (s.Link != null) { s.Link.deactivateAltitude = s.Off; s.Link.highQualityShaderDeactivateAltitude = s.OffHigh; }
            if (s.Fader != null) { s.Fader.fadeStart = s.Start; s.Fader.fadeEnd = s.End; s.Fader.highQualityShaderFadeStart = s.StartHigh; s.Fader.highQualityShaderFadeEnd = s.EndHigh; }
            foreach (Placed p in placed)
            {
                if (p.City != null)
                {
                    PQSCity c = p.City;
                    c.repositionRadial = p.Radial; c.repositionRadiusOffset = p.Offset; c.repositionToSphere = p.ToSphere; c.repositionToSphereSurface = p.ToGround; c.reorientToSphere = p.Upright;
                    c.transform.localPosition = p.At; c.transform.localRotation = p.Turn;
                }
                else if (p.City2 != null)
                {
                    PQSCity2 c = p.City2;
                    c.lat = p.Lat; c.lon = p.Lon; c.alt = p.Alt; c.snapToSurface = p.Snap;
                    c.transform.localPosition = p.At; c.transform.localRotation = p.Turn;
                }
            }
            placed.Clear();
        }

        /// <summary>KSP's notes of where craft are launched from, and where the KSC is, made again (as latitudes and so on).</summary>
        static void SpawnPoints(CelestialBody b)
        {
            try
            {
                PSystemSetup ps = PSystemSetup.Instance;
                if (ps != null)
                {
                    if (ps.SpaceCenterFacilities != null) foreach (PSystemSetup.SpaceCenterFacility f in ps.SpaceCenterFacilities) if (f != null && f.facilityTransform != null) f.SetSpawnPointsLatLonAlt();
                    if (ps.LaunchSites != null) foreach (LaunchSite l in ps.LaunchSites) if (l != null && l.Body == b && l.launchSiteTransform != null) l.SetSpawnPointsLatLonAlt();
                }
                if (SpaceCenter.Instance != null && SpaceCenter.Instance.cb == b) SpaceCenter.Instance.Start();
            }
            catch (Exception e) { Log.Warn($"superlaser: the KSC's launch points: {e.Message}"); }
        }

        // Kerbin's own terrain mods that shape or colour its ground: not needed (the fragment's sets both), and slow.
        static void GroundModsOff(PQS pqs)
        {
            int n = 0;
            foreach (PQSMod m in pqs.GetComponentsInChildren<PQSMod>(true))
            {
                if (m == null || !m.modEnabled || m is PQSMod_FFWChunk || m is PQSSurfaceObject || m is PQSMod_CelestialBodyTransform) continue;
                if (m.GetComponentInParent<PQS>() != pqs) continue;      // (the sea's)
                string name = m.GetType().Name;
                bool shapes = m.GetType().GetMethod("OnVertexBuildHeight", new[] { typeof(PQS.VertexBuildData) })?.DeclaringType != typeof(PQSMod);
                if (!shapes && name.IndexOf("Color", StringComparison.OrdinalIgnoreCase) < 0 && name.IndexOf("LandControl", StringComparison.OrdinalIgnoreCase) < 0) continue;
                m.modEnabled = false; modsOff.Add(m); n++;
            }
            Log.Info($"superlaser: {n} of Kerbin's terrain mods off (its ground is a map now)");
        }

        static void Terrain(CelestialBody b)
        {
            PQS pqs = b.pqsController;
            if (pqs == null) return;
            var go = new GameObject("FFW chunk");
            go.transform.SetParent(pqs.transform, false);
            go.layer = pqs.gameObject.layer;
            mod = go.AddComponent<PQSMod_FFWChunk>();
            mod.sphere = pqs; mod.field = Field; mod.order = int.MaxValue - 10; mod.modEnabled = true;
            if (FfwShaders.ChunkTerrain != null)
            {
                terrainMat = new Material(FfwShaders.ChunkTerrain);
                terrainMat.SetFloat("_PlanetOpacity", 1);
                Dress(terrainMat, Field, 0);
                // (rocks: vertex colours alone)
                looseMat = new Material(terrainMat); looseMat.SetFloat("_HasMap", 0); looseMat.SetFloat("_Loose", 1);
                mod.material = terrainMat;
                // (new quads get it from the start; and Parallax reads it)
                ownSurface = pqs.surfaceMaterial; pqs.surfaceMaterial = terrainMat;
            }
            else Log.Warn("superlaser: no chunk terrain shader (the shader bundle): Kerbin's own terrain look, greyed");
            mod.ours = terrainMat != null;
            // no trees or rocks
            landControl = pqs.GetComponentInChildren<PQSLandControl>(true);
            if (landControl != null) { landScatter = landControl.createScatter; landControl.createScatter = false; }
            GroundModsOff(pqs);
        }

        // The terrain made again (with its mods as they are now); if it isn't running, it'll pick them up when it starts.
        // (later: with no ship near enough to see it, only once one is. It takes a tenth of a second or more, just as Kerbin blows)
        static bool asleep;
        static bool NearTerrain(PQS pqs)
        {
            if (!HighLogic.LoadedSceneIsFlight || FlightGlobals.ActiveVessel == null) return true;
            return (FlightGlobals.ActiveVessel.GetWorldPos3D() - (Vector3d)pqs.transform.position).magnitude < pqs.radius + 3.0 * TerrainFrom;
        }

        static void Rebuild(PQS pqs, bool later = false)
        {
            if (pqs == null) return;
            try
            {
                asleep = pqs.gameObject.activeInHierarchy && Active && later && !NearTerrain(pqs);
                if (asleep) Log.Info("superlaser: the fragment's terrain is made when a ship comes near");
                if (asleep && pqs.isActive) pqs.DeactivateSphere();
                if (pqs.gameObject.activeInHierarchy && !asleep) pqs.RebuildSphere();
                else
                {
                    // (asleep: its list of terrain mods made again too, else KSP goes on asking Kerbin's old ones how high the ground is)
                    pqs.ResetSphere();
                    typeof(PQS).GetMethod("SetupMods", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic, null, Type.EmptyTypes, null)?.Invoke(pqs, null);
                }
            }
            catch (Exception e) { Log.Warn($"superlaser: rebuilding Kerbin's terrain: {e}"); }
        }

        static void WaterAndAir(CelestialBody b)
        {
            b.atmosphere = false; b.ocean = false;
            b.atmosphereDepth = 0;      // (Firefly tries to start its effects every frame below it)
            if (b.afg != null) Hide(b.afg.gameObject);
            if (b.pqsController != null)
                foreach (PQS child in b.pqsController.ChildSpheres)
                    if (child != null) Hide(child.gameObject);
        }

        internal static void Hide(GameObject go)
        {
            if (go == null) return;
            if (!hidden.Exists(kv => kv.Key == go)) hidden.Add(new KeyValuePair<GameObject, bool>(go, go.activeSelf));
            if (go.activeSelf) go.SetActive(false);
        }

        /// <summary>Everything that isn't the KSC: towns, airfields, monuments, launch sites (stock and Making History's),
        /// and their flattened ground.</summary>
        static void Sites(CelestialBody b)
        {
            PQS pqs = b.pqsController;
            if (pqs == null) return;
            Vector3d ksc = KscDirection(b);
            bool Far(Vector3d d) => d.sqrMagnitude > 1e-9 && Vector3d.Angle(ksc, d) * Math.PI / 180 > ClearRadians;
            foreach (PQSCity c in pqs.GetComponentsInChildren<PQSCity>(true))
            {
                if (c == null || c.name == "KSC" || !Far(c.repositionRadial)) continue;
                Off(c);
            }
            foreach (PQSCity2 c in pqs.GetComponentsInChildren<PQSCity2>(true))
            {
                if (c == null) continue;
                if (!Far(b.GetRelSurfaceNVector(c.lat, c.lon))) continue;
                Off(c);
            }
            foreach (PQSMod_MapDecal d in pqs.GetComponentsInChildren<PQSMod_MapDecal>(true))
                if (d != null && d.modEnabled && Far(d.position)) { d.modEnabled = false; modsOff.Add(d); }
            foreach (PQSMod_MapDecalTangent d in pqs.GetComponentsInChildren<PQSMod_MapDecalTangent>(true))
                if (d != null && d.modEnabled && Far(d.position)) { d.modEnabled = false; modsOff.Add(d); }
            LaunchSitesOff();
        }

        static void Off(PQSMod m)
        {
            Log.Info($"superlaser: {m.name} on Kerbin is gone");
            if (m.modEnabled) { m.modEnabled = false; modsOff.Add(m); }
            Hide(m.gameObject);
        }

        // ---- Launch sites ----

        static readonly List<LaunchSite> sitesOff = new List<LaunchSite>();

        /// <summary>Takes every launch site but the KSC's (the runway and the pad) out of KSP's list.</summary>
        static void LaunchSitesOff()
        {
            if (PSystemSetup.Instance == null || body == null) return;
            List<LaunchSite> list = PSystemSetup.Instance.LaunchSites;
            if (list == null) return;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                LaunchSite s = list[i];
                if (s == null || s.Body != body) continue;
                if (s.name == "LaunchPad" || s.name == "Runway") continue;
                Log.Info($"superlaser: the {s.name} launch site is gone");
                sitesOff.Add(s); list.RemoveAt(i);
            }
            OtherMods.LaunchSitesOff();
            MarkersOff();
        }

        /// <summary>The launch sites' marks on the map, made as the map was: KSP leaves them there when a site goes.</summary>
        static void MarkersOff()
        {
            if (MapView.fetch == null || MapView.fetch.siteNodes == null) return;
            List<SiteNode> nodes = MapView.fetch.siteNodes;
            for (int i = nodes.Count - 1; i >= 0; i--)
            {
                if (nodes[i] == null || !(nodes[i].siteObject is LaunchSite s) || s.name == "LaunchPad" || s.name == "Runway") continue;
                if (s.Body != body && !sitesOff.Contains(s)) continue;
                Log.Info($"superlaser: {s.name}'s mark on the map is gone");
                SiteNode n = nodes[i]; nodes.RemoveAt(i);
                // (its waypoint and that one's mark go with it)
                n.enabled = false;
                UnityEngine.Object.Destroy(n.gameObject);
            }
        }
        static float nextMarkers;

        // ---- The map of its KSC face ----

        const string CacheVersion = "4";
        internal sealed class MapData { public int N; public byte[] Px; }
        static ChunkField prepared; static string preparedFor;
        static volatile MapData mapReady;
        static Texture2D map;

        internal static string KeyOf(CelestialBody b) => b.bodyName + KscDirection(b).ToString("R");

        /// <summary>Starts making what the fragment needs, in the background: as soon as Kerbin's hit, so it's ready when
        /// it breaks.</summary>
        internal static void Prepare(CelestialBody b)
        {
            if (Active) return;
            string key = KeyOf(b);
            if (prepared != null && preparedFor == key) return;
            ChunkField f = prepared = FieldFor(b); preparedFor = key;
            mapReady = null;
            if (map != null) { UnityEngine.Object.Destroy(map); map = null; }
            if (FfwShaders.ChunkTerrain == null) return;
            StartMap(f, Name, key, d => { if (prepared == f) mapReady = d; });
        }

        /// <summary>Makes a piece's map in the background (or reads the one kept), then hands it over (on that thread).</summary>
        internal static void StartMap(ChunkField f, string piece, string key, Action<MapData> done)
        {
            int n = SystemInfo.graphicsMemorySize >= 5000 && SystemInfo.maxTextureSize >= 4096 ? 4096 : 2048;
            string dir = Files, kind = $"{piece}-map-{CacheVersion}-", path = Path.Combine(dir, $"{kind}{Stable(f.Radius.ToString("R") + key):X8}-{n}.bin");
            new Thread(() =>
            {
                try
                {
                    byte[] px = null;
                    try { if (File.Exists(path)) px = File.ReadAllBytes(path); } catch (Exception) { }
                    if (px == null || px.Length != n * n * 4)
                    {
                        px = f.Bake(n, Math.Max(1, Math.Min(6, Environment.ProcessorCount - 2)));
                        try
                        {
                            Directory.CreateDirectory(dir);
                            foreach (string old in Directory.GetFiles(dir, piece + "-map-*.bin")) if (!Path.GetFileName(old).StartsWith(kind)) File.Delete(old);
                            foreach (string old in Directory.GetFiles(dir, "KerbinChunk-*.bin")) File.Delete(old);      // (before 3.22)
                            File.WriteAllBytes(path, px);
                        }
                        catch (Exception e) { Log.Warn($"superlaser: keeping {piece}'s map: {e.Message}"); }
                    }
                    done(new MapData { N = n, Px = px });
                }
                catch (Exception e) { Log.Warn($"superlaser: making {piece}'s map: {e}"); }
            }) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal }.Start();
        }

        static uint Stable(string s) { unchecked { uint h = 2166136261; foreach (char c in s) h = (h ^ c) * 16777619; return h; } }

        // The shader's settings for this fragment (slope 1: its slopes from the map at any distance, for the scaled body).
        static void Dress(Material m, ChunkField f, float slope) => Dress(m, f, slope, map);
        internal static void Dress(Material m, ChunkField f, float slope, Texture2D map)
        {
            var u = new double[3]; var v = new double[3]; var c = new double[3];
            f.Axes(u, v, c);
            Vector4 V(double[] a) => new Vector4((float)a[0], (float)a[1], (float)a[2], 0);
            m.SetVector("_MapU", V(u)); m.SetVector("_MapV", V(v)); m.SetVector("_MapC", V(c));
            m.SetFloat("_MapScale", (float)(0.5 / f.MapReach)); m.SetFloat("_MapWide", f.Wide ? 1 : 0); m.SetFloat("_Slope", slope); m.SetFloat("_CrackSpan", (float)ChunkField.CrackSpan);
            m.SetFloat("_HasMap", map != null ? 1 : 0);
            if (map != null) m.SetTexture("_Map", map);
        }

        static void MapIn()
        {
            MapData d = mapReady;
            if (d == null || map != null) return;
            mapReady = null;
            map = Upload(d, Name + " map");
            if (terrainMat != null) Dress(terrainMat, Field, 0);
            if (scaledMat != null) Dress(scaledMat, Field, 1);
            Log.Info($"superlaser: the fragment's map is in ({d.N} x {d.N})");
        }
        internal static Texture2D Upload(MapData d, string name)
        {
            var t = new Texture2D(d.N, d.N, TextureFormat.RGBA32, true, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 8, name = name };
            var all = new byte[MipBytes(d.N)];
            Buffer.BlockCopy(d.Px, 0, all, 0, d.Px.Length);
            t.LoadRawTextureData(all);
            t.Apply(true, true);
            return t;
        }
        static int MipBytes(int n) { int s = 0; for (; ; n /= 2) { s += n * n * 4; if (n <= 1) return s; } }

        /// <summary>Just before each camera draws: where the planet's own frame is, for the shader.</summary>
        // For the first few frames, anything else drawn with the fragment's material isn't: Kerbin's old smooth ball was, once,
        // as it broke. Whatever it was is said in the log.
        static int strayUntil, strayFrame = -1; static readonly List<MeshRenderer> strays = new List<MeshRenderer>();
        internal static void Strays()
        {
            if (strayUntil == 0 || strayFrame == Time.frameCount) return;
            strayFrame = Time.frameCount;
            if (Time.frameCount >= strayUntil || !Active)
            {
                strayUntil = 0;
                foreach (MeshRenderer r in strays) if (r != null) r.forceRenderingOff = false;
                Log.Info($"superlaser: {strays.Count} thing(s) kept from being drawn as Kerbin broke");
                strays.Clear();
                return;
            }
            if (FfwShaders.ChunkTerrain == null) return;
            var own = new HashSet<Mesh>(rockMeshes); if (scaledMesh != null) own.Add(scaledMesh);
            ChunkBodies.Meshes(own);
            // (near enough for its terrain to be drawn: that's meant to be there)
            bool near = FlightGlobals.currentMainBody == body && FlightGlobals.ship_altitude < TerrainFrom;
            foreach (MeshRenderer r in UnityEngine.Object.FindObjectsOfType<MeshRenderer>())
            {
                if (r.forceRenderingOff || !r.enabled) continue;
                Material m = r.sharedMaterial;
                if (m == null || m.shader != FfwShaders.ChunkTerrain) continue;
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null || own.Contains(mf.sharedMesh)) continue;
                if (near && r.GetComponentInParent<PQS>() != null) continue;
                r.forceRenderingOff = true; strays.Add(r);
                if (strays.Count <= 6) Log.Info($"superlaser: not drawn as Kerbin breaks: {r.name} (mesh {mf.sharedMesh.name}, under {(r.transform.parent != null ? r.transform.parent.name : "nothing")}, layer {r.gameObject.layer})");
            }
        }

        internal static void BeforeDraw()
        {
            if (!Active || body == null || terrainMat == null) return;
            if (body.pqsController != null) terrainMat.SetMatrix("_ToPlanet", FromOldCentre(Field) * body.pqsController.transform.worldToLocalMatrix);
            if (scaledMat != null && body.scaledBody != null)
                scaledMat.SetMatrix("_ToPlanet", FromOldCentre(Field) * Matrix4x4.TRS(Vector3.zero, Quaternion.Inverse(scaledTurn), Vector3.one * (float)(Field.Radius / scaledRadius)) * body.scaledBody.transform.worldToLocalMatrix);
            if (looseMat != null) looseMat.SetMatrix("_ToPlanet", terrainMat.GetMatrix("_ToPlanet"));
        }

        // (the shader works from Kerbin's old centre: its map does, and its rock lies in layers round it)
        internal static Matrix4x4 FromOldCentre(ChunkField f)
        {
            var u = new double[3]; var v = new double[3]; var c = new double[3]; f.Axes(u, v, c);
            return Matrix4x4.Translate(new Vector3((float)(c[0] * f.Shift), (float)(c[1] * f.Shift), (float)(c[2] * f.Shift)));
        }

        // ---- Scaled space ----

        const int FaceVerts = 257;
        static float scaledRadius = 1000; static Quaternion scaledTurn = Quaternion.identity;
        static volatile ScaledData ScaledReady;
        static Thread worker;

        internal sealed class ScaledData
        {
            public Vector3[] Verts, Normals; public Color32[] Cols; public int[] Tris;
        }

        static ChunkField scaledFor;

        // The mesh, made in the background: as soon as its ground's known once Kerbin's hit, so it's there when it breaks.
        /// <summary>The next thing it can have ready before it breaks (each takes a while, so one at a time): true if it did
        /// one, false if there's none to do now.</summary>
        internal static bool Ahead()
        {
            if (Active) return false;
            if (mapReady != null && map == null) { MapIn(); return true; }
            if (ScaledReady != null && scaledMesh == null && scaledFor == prepared) { scaledMesh = MeshOf(ScaledReady, Name); return true; }
            return false;
        }

        /// <summary>Its scaled body: the transform, its shape, and how that's turned and how big Kerbin's radius is in it.</summary>
        internal static bool FarFrame(out Transform far, out ChunkField f, out Quaternion turn, out float unit)
        {
            f = Field; turn = scaledTurn; unit = scaledRadius;
            far = Active && scaledMesh != null && scaledMat != null && body.scaledBody != null ? body.scaledBody.transform : null;
            return far != null;
        }

        /// <summary>How hot its broken sides still are (0-1), seen from afar.</summary>
        internal static void Heat(float h) { if (scaledMat != null) scaledMat.SetFloat("_Heat", h); }

        internal static void PreScale(CelestialBody b)
        {
            if (Active || prepared == null || !GroundReady || scaledFor == prepared || b.scaledBody == null || b.pqsController == null) return;
            prepared.Ground = ground;
            StartScaled(b, prepared);
        }

        static void StartScaled(CelestialBody b, ChunkField f)
        {
            MeshFilter mf = b.scaledBody.GetComponent<MeshFilter>();
            if (mf == null) return;
            scaledFor = f; ScaledReady = null;
            if (scaledMesh != null) { UnityEngine.Object.Destroy(scaledMesh); scaledMesh = null; }
            // the mesh's radius in its own units (stock: 1000)
            float meshR = 1000;
            if (ownMesh == null) ownMesh = mf.sharedMesh;
            if (ownMesh != null && ownMesh.vertexCount > 0) { Vector3[] v = ownMesh.vertices; double s = 0; int n = Math.Min(v.Length, 400); for (int i = 0; i < n; i++) s += v[i * v.Length / n].magnitude; meshR = (float)(s / n); }
            // its frame: the body's (ScaledMovement turns it as the body); the terrain's within that
            Quaternion toScaled = Quaternion.Inverse(b.transform.rotation) * b.pqsController.transform.rotation;
            scaledRadius = meshR; scaledTurn = toScaled;
            worker = new Thread(() =>
            {
                try { f.Extent(out _, out _); ScaledData d = Build(f, meshR, toScaled); if (scaledFor == f) ScaledReady = d; }
                catch (Exception e) { Log.Warn($"superlaser: making Kerbin's scaled body: {e}"); }
            }) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal };
            worker.Start();
        }

        static void Scaled(CelestialBody b)
        {
            if (b.scaledBody == null) return;
            MeshFilter mf = b.scaledBody.GetComponent<MeshFilter>();
            MeshRenderer mr = b.scaledBody.GetComponent<MeshRenderer>();
            if (mf == null || mr == null) return;
            if (ownMesh == null) ownMesh = mf.sharedMesh;
            if (ownScaledMats == null) ownScaledMats = mr.sharedMaterials;
            if (scaledFor != Field) StartScaled(b, Field);
            rockMat = looseMat != null ? looseMat : new Material(FfwShaders.ChunkTerrain ?? Shader.Find("KSP/Diffuse"));
            try { RocksRound(b, Field, rockMat, looseMat != null, 7351, scaledRadius, scaledTurn, rocks, rockMeshes); } catch (Exception e) { Log.Warn($"superlaser: the rocks round Kerbin's fragment: {e}"); }
        }

        // ---- Rocks round it ----
        // Pieces broken off with it, drifting round it (for now part of its look: no gravity of their own, nothing to touch).
        // Each drawn twice: in scaled space (far off, the map) and in the local scene (close up, over the terrain).

        const int RockCount = 46;
        static readonly List<GameObject> rocks = new List<GameObject>();
        static readonly List<Mesh> rockMeshes = new List<Mesh>();
        static Material rockMat;

        internal static void RocksRound(CelestialBody b, ChunkField f, Material rockMat, bool ours, int seed, float meshR, Quaternion toScaled, List<GameObject> rocks, List<Mesh> rockMeshes)
        {
            var rnd = new System.Random(seed);
            double R = f.Radius;
            int made = 0;
            for (int tries = 0; made < RockCount && tries < RockCount * 40; tries++)
            {
                // a direction away from the KSC's face (round the broken sides and the end), a distance off the rock
                double z = rnd.NextDouble() * 2 - 1, a = rnd.NextDouble() * Math.PI * 2, s = Math.Sqrt(1 - z * z);
                double x = s * Math.Cos(a), y = s * Math.Sin(a);
                if (f.Angle(x, y, z) < Math.Max(1.35, f.Width + 0.2)) continue;
                double size = R * Math.Exp(Math.Log(0.002) + (Math.Log(0.035) - Math.Log(0.002)) * Math.Pow(rnd.NextDouble(), 2.2));
                double r = R * (0.4 + 0.9 * rnd.NextDouble());
                if (r < f.At(x, y, z).Height + size * 2.5) continue;
                Mesh m = RockMesh(f, rnd, new Vector3d(-x, -y, -z), ours);
                rockMeshes.Add(m);
                Vector3 at = new Vector3((float)(x * r), (float)(y * r), (float)(z * r));
                void Out(GameObject g) { rocksAt[g.transform] = g.transform.localPosition; }
                Quaternion turn = Quaternion.Euler((float)(rnd.NextDouble() * 360), (float)(rnd.NextDouble() * 360), (float)(rnd.NextDouble() * 360));
                Vector3 shape = new Vector3(1, (float)(0.55 + 0.45 * rnd.NextDouble()), (float)(0.45 + 0.4 * rnd.NextDouble())) * (float)size;
                // close up
                if (b.pqsController != null)
                {
                    var g = new GameObject("FFW rock " + made) { layer = 15 };
                    g.transform.SetParent(b.pqsController.transform, false);
                    g.transform.localPosition = at; g.transform.localRotation = turn; g.transform.localScale = shape;
                    g.AddComponent<MeshFilter>().sharedMesh = m;
                    var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = rockMat;
                    rocks.Add(g); Out(g);
                }
                // far off
                if (b.scaledBody != null)
                {
                    var g = new GameObject("FFW rock " + made + " (far)") { layer = 10 };
                    g.transform.SetParent(b.scaledBody.transform, false);
                    g.transform.localPosition = toScaled * (at * (float)(meshR / R));
                    g.transform.localRotation = toScaled * turn; g.transform.localScale = shape * (float)(meshR / R);
                    g.AddComponent<MeshFilter>().sharedMesh = m;
                    var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = rockMat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    rocks.Add(g); Out(g);
                }
                made++;
            }
            Log.Info($"superlaser: {made} rocks round {b.bodyDisplayName.Replace("^N", "")}");
        }

        // Where each rock is in the end: as a planet breaks they come out from behind its pieces.
        static readonly Dictionary<Transform, Vector3> rocksAt = new Dictionary<Transform, Vector3>();
        internal static void RocksOut(float share)
        {
            List<Transform> gone = null;
            foreach (var kv in rocksAt)
                if (kv.Key != null) kv.Key.localPosition = kv.Value * share;
                else (gone ?? (gone = new List<Transform>())).Add(kv.Key);
            if (gone != null) foreach (Transform g in gone) rocksAt.Remove(g);
        }

        // A lumpy, broken rock (unit size): an icosphere pushed in and out, in blocks; grey, glowing molten on the side
        // that faced the core.
        static Mesh RockMesh(ChunkField f, System.Random rnd, Vector3d inward, bool ours)
        {
            var verts = new List<Vector3>(); var tris = new List<int>();
            float p = (1 + Mathf.Sqrt(5)) / 2;
            foreach (Vector3 v in new[] { new Vector3(-1, p, 0), new Vector3(1, p, 0), new Vector3(-1, -p, 0), new Vector3(1, -p, 0), new Vector3(0, -1, p), new Vector3(0, 1, p),
                                          new Vector3(0, -1, -p), new Vector3(0, 1, -p), new Vector3(p, 0, -1), new Vector3(p, 0, 1), new Vector3(-p, 0, -1), new Vector3(-p, 0, 1) })
                verts.Add(v.normalized);
            tris.AddRange(new[] { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                                  3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 });
            for (int level = 0; level < 2; level++)
            {
                var mid = new Dictionary<long, int>(); var nt = new List<int>();
                int Mid(int i, int j)
                {
                    long k = i < j ? ((long)i << 32) | (uint)j : ((long)j << 32) | (uint)i;
                    if (mid.TryGetValue(k, out int at)) return at;
                    verts.Add(((verts[i] + verts[j]) * 0.5f).normalized); mid[k] = verts.Count - 1; return verts.Count - 1;
                }
                for (int i = 0; i < tris.Count; i += 3)
                {
                    int a = tris[i], b = tris[i + 1], c = tris[i + 2], ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                    nt.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                tris = nt;
            }
            double o = rnd.NextDouble() * 100;
            var cols = new Color[verts.Count];
            Vector3 inw = ((Vector3)inward).normalized;
            for (int i = 0; i < verts.Count; i++)
            {
                Vector3 v = verts[i];
                double bump = 0.35 * (f.Fbm(v.x * 1.8 + o, v.y * 1.8, v.z * 1.8, 3, 40) - 0.5) + 0.25 * (f.Block(v.x * 2.2 + o, v.y * 2.2, v.z * 2.2, 41) - 0.5);
                verts[i] = v * (float)(1 + bump);
                float g = 0.17f + 0.12f * (float)f.Fbm(v.x * 6 + o, v.y * 6, v.z * 6, 2, 42);
                float molten = Mathf.Clamp01((Vector3.Dot(v, inw) - 0.35f) / 0.65f) * (float)(0.5 + 0.5 * f.Fbm(v.x * 5 + o, v.y * 5, v.z * 5, 2, 43));
                cols[i] = ours ? new Color(g, 0, 0, molten) : new Color(g, g * 0.98f, g * 0.95f, 1);
            }
            // (unshared corners for a faceted, broken look)
            var fv = new Vector3[tris.Count]; var fc = new Color[tris.Count]; var ft = new int[tris.Count];
            for (int i = 0; i < tris.Count; i++) { fv[i] = verts[tris[i]]; fc[i] = cols[tris[i]]; ft[i] = i; }
            for (int i = 0; i < ft.Length; i += 3)
            {
                // outward winding (Unity: the face points along Cross(b - a, c - a))
                Vector3 n = Vector3.Cross(fv[i + 1] - fv[i], fv[i + 2] - fv[i]);
                if (Vector3.Dot(n, fv[i] + fv[i + 1] + fv[i + 2]) < 0) { ft[i + 1] = i + 2; ft[i + 2] = i + 1; }
            }
            var m = new Mesh { name = "FFW rock" };
            m.vertices = fv; m.colors = fc; m.triangles = ft;
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        static void DropRocks()
        {
            foreach (GameObject g in rocks) if (g != null) UnityEngine.Object.Destroy(g);
            rocks.Clear();
            foreach (Mesh m in rockMeshes) if (m != null) UnityEngine.Object.Destroy(m);
            rockMeshes.Clear();
            if (rockMat != null && rockMat != looseMat) UnityEngine.Object.Destroy(rockMat);
            rockMat = null;
        }

        /// <summary>Every frame while Kerbin's a chunk: puts the scaled body in place when it's made.</summary>
        internal static void Update()
        {
            if (!Active || body == null) return;
            OtherMods.Tick();
            if (asleep && body.pqsController != null && NearTerrain(body.pqsController)) Rebuild(body.pqsController);
            // (KSP and Kerbal Konstructs make them again now and then)
            if (Time.time >= nextMarkers) { nextMarkers = Time.time + 2; try { MarkersOff(); } catch (Exception e) { nextMarkers = float.MaxValue; Log.Warn($"superlaser: marks on the map: {e.Message}"); } }
            MapIn();
            if (ScaledReady != null && body.scaledBody != null && (scaledMesh == null || !Swapped())) Swap();
        }

        // (Scatterer puts Kerbin's own mesh back when it unloads, and adds a material when it loads)
        static bool Swapped()
        {
            MeshFilter mf = body.scaledBody.GetComponent<MeshFilter>();
            MeshRenderer mr = body.scaledBody.GetComponent<MeshRenderer>();
            if (mf == null || mr == null) return true;
            if (mf.sharedMesh != scaledMesh) return false;
            swapMats.Clear(); mr.GetSharedMaterials(swapMats);
            return swapMats.Count == 1 && swapMats[0] == scaledMat;
        }
        static bool saidSwapped;
        static readonly List<Material> swapMats = new List<Material>();

        static void Swap()
        {
            ScaledData d = ScaledReady;
            if (d == null || body == null || body.scaledBody == null) return;
            MeshFilter mf = body.scaledBody.GetComponent<MeshFilter>();
            MeshRenderer mr = body.scaledBody.GetComponent<MeshRenderer>();
            if (mf == null || mr == null) return;
            if (scaledMesh == null) scaledMesh = MeshOf(d, Name);
            if (scaledMat == null)
            {
                if (FfwShaders.ChunkTerrain != null) { scaledMat = new Material(FfwShaders.ChunkTerrain); Dress(scaledMat, Field, 1); }
                else scaledMat = new Material(Shader.Find("KSP/Diffuse") ?? Shader.Find("Diffuse")) { color = new Color(0.3f, 0.3f, 0.29f) };
                scaledMat = Own(mr, scaledMat);
                BeforeDraw();
            }
            if (mf.sharedMesh != scaledMesh) mf.sharedMesh = scaledMesh;
            // (all of them: Scatterer adds one of its own)
            mr.sharedMaterials = new[] { scaledMat };
            if (!saidSwapped) { saidSwapped = true; Log.Info("superlaser: Kerbin's scaled body is now the fragment"); }
        }

        internal static Mesh MeshOf(ScaledData d, string name)
        {
            var m = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.vertices = d.Verts; m.normals = d.Normals; m.colors32 = d.Cols; m.triangles = d.Tris;
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Gives it this material as its own. KSP's fader asks for "its" material every frame, and Unity makes a
        /// copy the first time: with ours put back after it, that was a new copy a frame.</summary>
        internal static Material Own(MeshRenderer mr, Material m)
        {
            mr.sharedMaterials = new[] { m };
            Material own = mr.material;
            if (own != m) UnityEngine.Object.Destroy(m);
            return own;
        }

        // (in the background) the scaled mesh: a cube puffed into a sphere, every vertex from the field
        internal static ScaledData Build(ChunkField f, float meshR, Quaternion toScaled)
        {
            var d = new ScaledData();
            int vn = FaceVerts * FaceVerts * 6;
            d.Verts = new Vector3[vn]; d.Normals = new Vector3[vn]; d.Cols = new Color32[vn];
            d.Tris = new int[(FaceVerts - 1) * (FaceVerts - 1) * 6 * 6];
            var how = new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Math.Min(6, Environment.ProcessorCount - 2)) };
            System.Threading.Tasks.Parallel.For(0, 6 * FaceVerts, how, row =>
            {
                int face = row / FaceVerts, j = row % FaceVerts;
                for (int i = 0; i < FaceVerts; i++)
                {
                    int k = row * FaceVerts + i;
                    double a = -1 + 2.0 * i / (FaceVerts - 1), c = -1 + 2.0 * j / (FaceVerts - 1);
                    Dir(face, a, c, out double x, out double y, out double z);
                    ChunkField.Sample s = f.At(x, y, z);
                    double h = s.Height / f.Radius;
                    d.Verts[k] = toScaled * (new Vector3((float)(x * h), (float)(y * h), (float)(z * h)) * meshR);
                    d.Normals[k] = toScaled * Normal(f, x, y, z);
                    d.Cols[k] = Paint(s);
                }
            });
            // the triangles (clockwise seen from outside, Unity's front faces)
            int t = 0;
            for (int face = 0; face < 6; face++)
                for (int j = 0; j < FaceVerts - 1; j++)
                    for (int i = 0; i < FaceVerts - 1; i++)
                    {
                        int k = face * FaceVerts * FaceVerts + j * FaceVerts + i;
                        int a = k, b = k + 1, c = k + FaceVerts, e = k + FaceVerts + 1;
                        // (Unity: a triangle faces the way Cross(b - a, c - a) points; outwards here)
                        Vector3 n = Vector3.Cross(d.Verts[b] - d.Verts[a], d.Verts[c] - d.Verts[a]);
                        bool flip = Vector3.Dot(n, d.Verts[a]) < 0;
                        if (!flip) { d.Tris[t++] = a; d.Tris[t++] = b; d.Tris[t++] = c; d.Tris[t++] = b; d.Tris[t++] = e; d.Tris[t++] = c; }
                        else { d.Tris[t++] = a; d.Tris[t++] = c; d.Tris[t++] = b; d.Tris[t++] = b; d.Tris[t++] = c; d.Tris[t++] = e; }
                    }
            return d;
        }

        /// <summary>A vertex's colour for the shader: brightness, on the KSC face, once a sea bed, molten.</summary>
        internal static Color32 Paint(ChunkField.Sample s)
        {
            byte B(double v) => (byte)Math.Max(0, Math.Min(255, v * 255 + 0.5));
            return new Color32(B(s.Grey), (byte)(s.OnCap ? 255 : 0), B(s.Sea), B(s.Glow));
        }

        // A point on a cube face (a, c in -1..1) to a direction on the sphere.
        static void Dir(int face, double a, double c, out double x, out double y, out double z)
        {
            switch (face)
            {
                case 0: x = 1; y = c; z = -a; break;
                case 1: x = -1; y = c; z = a; break;
                case 2: x = a; y = 1; z = -c; break;
                case 3: x = a; y = -1; z = c; break;
                case 4: x = a; y = c; z = 1; break;
                default: x = -a; y = c; z = -1; break;
            }
            double l = Math.Sqrt(x * x + y * y + z * z); x /= l; y /= l; z /= l;
        }

        static Vector3 Normal(ChunkField f, double x, double y, double z)
        {
            double ax = Math.Abs(y) < 0.9 ? 0 : 1, ay = Math.Abs(y) < 0.9 ? 1 : 0;
            double t1x = ay * z, t1y = -ax * z, t1z = ax * y - ay * x;
            double l = Math.Sqrt(t1x * t1x + t1y * t1y + t1z * t1z); t1x /= l; t1y /= l; t1z /= l;
            double t2x = y * t1z - z * t1y, t2y = z * t1x - x * t1z, t2z = x * t1y - y * t1x;
            const double e = 0.004;
            Vector3d P(double px, double py, double pz) { double q = Math.Sqrt(px * px + py * py + pz * pz); px /= q; py /= q; pz /= q; double h = f.At(px, py, pz).Height; return new Vector3d(px * h, py * h, pz * h); }
            Vector3d p1 = P(x + t1x * e, y + t1y * e, z + t1z * e) - P(x - t1x * e, y - t1y * e, z - t1z * e);
            Vector3d p2 = P(x + t2x * e, y + t2y * e, z + t2z * e) - P(x - t2x * e, y - t2y * e, z - t2z * e);
            Vector3d n = Vector3d.Cross(p1, p2).normalized;
            if (n.x * x + n.y * y + n.z * z < 0) n = -n;
            return (Vector3)n;
        }

        // ---- Putting it back ----

        internal static void Restore(CelestialBody b)
        {
            if (!Active) return;
            Log.Info("superlaser: Kerbin restored from a fragment");
            try
            {
                DropRocks();
                if (mod != null) { mod.modEnabled = false; UnityEngine.Object.Destroy(mod.gameObject); }
                mod = null;
                if (terrainMat != null) UnityEngine.Object.Destroy(terrainMat);
                if (looseMat != null) UnityEngine.Object.Destroy(looseMat);
                terrainMat = looseMat = null;
                if (landControl != null) landControl.createScatter = landScatter;
                landControl = null;
                CentreBack(b);
                foreach (PQSMod m in modsOff) if (m != null) m.modEnabled = true;
                modsOff.Clear();
                foreach (var kv in hidden) if (kv.Key != null) kv.Key.SetActive(kv.Value);
                hidden.Clear();
                if (PSystemSetup.Instance != null && PSystemSetup.Instance.LaunchSites != null)
                    foreach (LaunchSite s in sitesOff) if (s != null && !PSystemSetup.Instance.LaunchSites.Contains(s)) PSystemSetup.Instance.LaunchSites.Add(s);
                sitesOff.Clear();
                OtherMods.On();
                if (b.scaledBody != null)
                {
                    MeshFilter mf = b.scaledBody.GetComponent<MeshFilter>();
                    MeshRenderer mr = b.scaledBody.GetComponent<MeshRenderer>();
                    if (mf != null && ownMesh != null) mf.sharedMesh = ownMesh;
                    if (mr != null && ownScaledMats != null) mr.sharedMaterials = ownScaledMats;
                }
                if (scaledMesh != null) UnityEngine.Object.Destroy(scaledMesh);
                if (scaledMat != null) UnityEngine.Object.Destroy(scaledMat);
                scaledMesh = null; scaledMat = null; ownMesh = null; ownScaledMats = null; ScaledReady = null;
                if (ownName != null) { b.bodyDisplayName = ownName; b.bodyAdjectiveDisplayName = ownAdjective; ownName = null; }
                Field = null; body = null; scaledFor = null;
                if (b.pqsController != null && ownSurface != null) b.pqsController.surfaceMaterial = ownSurface;
                ownSurface = null;
                Rebuild(b.pqsController);
                SpawnPoints(b);
            }
            catch (Exception e) { Log.Warn($"superlaser: restoring Kerbin: {e}"); Field = null; body = null; }
        }
    }

    /// <summary>The terrain mod that makes Kerbin's terrain the fragment (last of all its terrain mods).</summary>
    public class PQSMod_FFWChunk : PQSMod
    {
        internal ChunkField field;
        internal Material material;
        internal bool ours;       // (our shader draws it)
        double lx = 2, ly, lz; ChunkField.Sample last;

        public override void OnSetup()
        {
            requirements = PQS.ModiferRequirements.Default;
        }

        ChunkField.Sample Sample(PQS.VertexBuildData data)
        {
            Vector3d d = data.directionFromCenter;
            if (d.x == lx && d.y == ly && d.z == lz) return last;
            last = field.At(d.x, d.y, d.z);
            lx = d.x; ly = d.y; lz = d.z;
            return last;
        }

        public override void OnVertexBuildHeight(PQS.VertexBuildData data)
        {
            if (field == null) return;
            lx = 2;     // (a new vertex: its height before ours is new too)
            data.vertHeight = Sample(data).Height;
        }

        public override void OnVertexBuild(PQS.VertexBuildData data)
        {
            if (field == null) return;
            ChunkField.Sample s = Sample(data);
            float g = (float)s.Grey;
            data.vertColor = ours ? (Color)KerbinChunk.Paint(s) : new Color(g, g * 0.98f, g * 0.95f, 1f);
        }

        double low, high;
        void Extent() { if (high == 0 && field != null) field.Extent(out low, out high); }
        public override double GetVertexMinHeight() { Extent(); return field != null ? low - field.Base : 0; }
        public override double GetVertexMaxHeight() { Extent(); return field != null ? high - field.Base : 0; }

        // KSP works out how far it is to the horizon as if the lowest ground there is could be anywhere: here that's far
        // down the broken sides, so all of the fragment counted as in view from anywhere, and all of its terrain was drawn
        // all the time. Over the KSC's face the sides can't be seen, and the horizon is as far as it was on Kerbin.
        double deepChord; bool narrowed;
        public override void OnPreUpdate()
        {
            if (field == null || sphere == null || sphere.target == null) return;
            if (!narrowed) deepChord = sphere.halfChord;
            bool over = true; double up = 0, far = 0;
            for (int i = 0; i < 2 && over; i++)
            {
                Transform eye = i == 0 ? sphere.target : sphere.secondaryTarget;
                if (eye == null) continue;
                Vector3d at = sphere.transform.InverseTransformPoint(eye.position);
                over = field.OverFace(at.x, at.y, at.z);
                far = Math.Max(far, at.magnitude);
                up = Math.Max(up, field.FromKerbin(at.x, at.y, at.z, 1, out _, out _, out _) - field.Radius);
            }
            if (over && up > -4000)
            {
                double low0 = field.Radius - 6000, top = field.Radius + 7000, r = field.Radius + Math.Max(up, 0);
                double see = 1.3 * (Math.Sqrt(r * r - low0 * low0) + Math.Sqrt(top * top - low0 * low0));
                // (KSP adds its own share for the height: made up to this in all)
                sphere.halfChord = see - Math.Sqrt(Math.Max(0, far * far - sphere.radiusMin * sphere.radiusMin)); narrowed = true;
            }
            else if (narrowed) { sphere.halfChord = deepChord; narrowed = false; }
        }

        public override void OnQuadCreate(PQ quad) { Paint(quad); }
        public override void OnQuadBuilt(PQ quad) { Paint(quad); }

        void Paint(PQ quad)
        {
            if (material != null && quad != null && quad.meshRenderer != null && quad.meshRenderer.sharedMaterial != material)
                quad.meshRenderer.sharedMaterial = material;
        }
    }
}
