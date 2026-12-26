using System.Collections.Generic;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// The K.R.A.K.E.N. missile's hit: a Kraken attack on a whole craft, strongest near where it hit.
    /// <para>For <see cref="glitchSeconds"/> every part glitches: its model jerks and spins about on its own while the
    /// craft is held together, unbreakable and immune to damage (joints can't break, crashes and BDArmory damage do
    /// nothing). Then a random share of the parts (<see cref="detachShare"/>) come off and fly away, and every other part
    /// snaps to a new angle (up to <c>maxAngle</c> degrees about each axis) and place (up to <c>maxShift</c> m along each)
    /// about its attachment, scaled by how near the hit it is.</para>
    /// <para>The new shape is made by moving the parts there outright, then building fresh joints where they now are
    /// (KSP's attach joints and autostruts rebuilt; any other mod's joints, e.g. joint reinforcement, re-anchored and
    /// told the craft changed), so nothing is left straining to pull back. They stay unbreakable for a moment to settle,
    /// and the shape is kept in the craft's saved part positions.</para>
    /// <para>From the hit until it settles, the whole craft wears the missile's own chromatic aberration (the
    /// KrakenGlitch shader as a PartOverlay on every part: red and cyan ghosts jumping and tearing), strongest near the
    /// hit; without the shader bundle FieldManager sends the red contour wave instead.</para>
    /// </summary>
    internal sealed class KrakenGlitch : MonoBehaviour
    {
        static readonly HashSet<Part> invincible = new HashSet<Part>();
        static bool patched;

        /// <summary>A part being glitched: no damage reaches it (Chrono's BDArmory damage prefix asks).</summary>
        public static bool Invincible(Part p) => p != null && invincible.Count > 0 && invincible.Contains(p);

        sealed class Item
        {
            public Part P; public float S;                // the part; how hard it's hit (1 at the hit, less further off)
            public float[] BreakF, BreakT; public float Crash;
            public Vector3 Push; public float NextKick;
            public Transform Model; public Vector3 ModelPos; public Quaternion ModelRot;
            public Vector3 JitPos, JitRot, JitPosTo, JitRotTo;
            public PartOverlay Ghost; public float Size;
            public float R = -1;                          // (its size, worked out once)
        }

        static readonly int GlitchId = Shader.PropertyToID("_Glitch");
        float seed;

        readonly List<Item> items = new List<Item>();
        Vessel vessel;
        float start, delay, glitchSeconds, detachShare, maxAngle, maxShift;
        int stage;          // 0 waiting for the wave, 1 glitching, 2 settling, 3 done
        float settleUntil;
        const float SettleSeconds = 2;

        /// <summary>How the parts shake while it glitches (the defaults are the K.R.A.K.E.N. missile's).</summary>
        public sealed class Shaking
        {
            public float Angle = 45;            // degrees, at most (the missile's: on each axis)
            public float Shift = 0.6f;          // m, at most ...
            public float ShiftShare = 0.25f;    // ... and at most this share of the part's size
            public float KickMin = 0.05f, KickMax = 0.2f;   // s between new poses
            public float Follow = 0.5f;         // how far towards its new pose each step goes
            public float Push = 1;              // the shoves on the craft
            public bool Ghosts = true;          // the red and cyan copies
            public bool Screen = true;          // the screen glitch
            public bool CapAngle;               // Angle is the most it turns in all (not on each axis)
            public bool EveryFrame;             // new poses each drawn frame, not each physics step (faster)
        }

        Shaking shaking = new Shaking();
        // (parts in a glitch already: a second would take what the first has done to them as how they were, for good)
        static readonly HashSet<Part> taken = new HashSet<Part>();

        public static void Start(Vessel v, Vector3 at, float delay, float seconds, float share, float angle, float shift, Shaking how = null)
        {
            if (v == null || v.packed) return;
            if (!patched)
            {
                patched = true;
                Chrono.InstallDamagePatches(Bda.FindType("BDArmory.Damage.HitpointTracker"));
            }
            var go = new GameObject("FFW K.R.A.K.E.N.");
            var k = go.AddComponent<KrakenGlitch>();
            k.vessel = v; k.start = Time.time; k.delay = delay; k.glitchSeconds = seconds;
            k.detachShare = share; k.maxAngle = angle; k.maxShift = shift;
            if (how != null) k.shaking = how;
            float far = 1;
            foreach (Part p in v.parts) if (p != null) far = Mathf.Max(far, Vector3.Distance(p.transform.position, at));
            foreach (Part p in v.parts)
            {
                if (p == null || !taken.Add(p)) continue;
                float d = Vector3.Distance(p.transform.position, at);
                var it = new Item { P = p, S = Mathf.Lerp(1, 0.35f, d / far) };
                if (FfwShaders.Glitch != null && k.shaking.Ghosts)
                {
                    it.Ghost = new PartOverlay(p, FfwShaders.Glitch, "FFW kraken ghosts");
                    if (it.Ghost.Empty) { it.Ghost.Destroy(); it.Ghost = null; }
                    it.Size = Mathf.Clamp(p.GetPartRendererBound().extents.magnitude * 0.12f, 0.05f, 0.4f);
                }
                k.items.Add(it);
            }
            if (k.items.Count == 0) { Destroy(go); return; }
            k.seed = Random.value * 100;
            Log.Info($"{v.vesselName}: K.R.A.K.E.N. ({k.items.Count} parts).");
        }

        void Protect()
        {
            foreach (Item it in items)
            {
                Part p = it.P;
                if (p == null) continue;
                invincible.Add(p);
                it.Crash = p.crashTolerance; p.crashTolerance = 1e9f;
                var js = p.attachJoint != null ? p.attachJoint.joints : null;
                if (js != null)
                {
                    it.BreakF = new float[js.Count]; it.BreakT = new float[js.Count];
                    for (int i = 0; i < js.Count; i++)
                        if (js[i] != null) { it.BreakF[i] = js[i].breakForce; it.BreakT[i] = js[i].breakTorque; js[i].breakForce = js[i].breakTorque = float.PositiveInfinity; }
                }
                p.ReleaseAutoStruts();       // (rebuilt at the new shape)
                it.Model = p.partTransform != null ? p.partTransform.Find("model") : null;
                if (it.Model != null) { it.ModelPos = it.Model.localPosition; it.ModelRot = it.Model.localRotation; }
            }
            if (vessel == FlightGlobals.ActiveVessel && shaking.Screen) ScreenGlitch.Play(glitchSeconds, 0.7f, true);
        }

        void FixedUpdate()
        {
            float t = Time.time - start;
            if (stage == 0)
            {
                if (t < delay) return;
                stage = 1; Protect();
            }
            if (stage == 1)
            {
                if (t < delay + glitchSeconds) { Shake(); return; }
                Twist();
                stage = 2; settleUntil = Time.time + SettleSeconds;
                return;
            }
            if (stage == 2 && Time.time >= settleUntil) { Release(); stage = 3; Destroy(gameObject); }
        }

        /// <summary>
        /// Each part jerked about on its own: its model (not its physics) thrown to a new offset and twist every few
        /// frames, and the whole craft shoved about a little.
        /// </summary>
        void Shake()
        {
            if (!shaking.EveryFrame) Jitter(false);
            foreach (Item it in items)
                if (it.P != null && it.P.rb != null) it.P.rb.AddForce(it.Push, ForceMode.Acceleration);
        }

        void Jitter(bool frame)
        {
            float now = Time.time;
            foreach (Item it in items)
            {
                Part p = it.P;
                if (p == null) continue;
                if (now >= it.NextKick)
                {
                    Shaking h = shaking;
                    it.NextKick = now + Random.Range(h.KickMin, h.KickMax);
                    if (it.R < 0) it.R = Mathf.Max(0.3f, p.GetPartRendererBound().extents.magnitude);
                    float r = it.R;
                    it.JitPosTo = Random.insideUnitSphere * Mathf.Min(h.Shift, h.ShiftShare * r) * it.S;
                    it.JitRotTo = Random.insideUnitSphere * h.Angle * it.S;
                    it.Push = Random.onUnitSphere * Random.Range(2f, 6f) * it.S * h.Push;
                }
                it.JitPos = Vector3.Lerp(it.JitPos, it.JitPosTo, shaking.Follow);
                it.JitRot = Vector3.Lerp(it.JitRot, it.JitRotTo, shaking.Follow);
                if (it.Model != null)
                {
                    it.Model.localPosition = it.ModelPos + it.JitPos;
                    // (capped: a turn of |JitRot| degrees about its direction, so never more than Angle in all)
                    Quaternion q = shaking.CapAngle ? Quaternion.AngleAxis(it.JitRot.magnitude, it.JitRot.sqrMagnitude > 1e-8f ? it.JitRot.normalized : Vector3.up)
                                                    : Quaternion.Euler(it.JitRot);
                    it.Model.localRotation = q * it.ModelRot;
                }
            }
        }

        void Unshake()
        {
            foreach (Item it in items)
                if (it.Model != null) { it.Model.localPosition = it.ModelPos; it.Model.localRotation = it.ModelRot; }
        }

        /// <summary>The end of the glitch: some parts fly off, the rest are bent into a new shape.</summary>
        void Twist()
        {
            var candidates = new List<Item>();
            foreach (Item it in items) if (it.P != null && it.P.parent != null) candidates.Add(it);
            int leave = Mathf.RoundToInt(items.Count * detachShare);
            var leaving = new HashSet<Item>();
            for (int n = 0; n < leave && candidates.Count > 0; n++)
            {
                int i = Random.Range(0, candidates.Count);
                leaving.Add(candidates[i]); candidates.RemoveAt(i);
            }
            Unshake();
            Vector3 centre = vessel != null ? vessel.CoM : Vector3.zero;
            foreach (Item it in leaving)
            {
                Part p = it.P;
                if (p == null || p.parent == null) continue;
                p.decouple(0);
                if (p.Rigidbody == null) continue;
                Vector3 away = (p.transform.position - centre).normalized;
                p.Rigidbody.AddForce((away + Random.insideUnitSphere * 0.7f).normalized * Random.Range(15f, 45f), ForceMode.VelocityChange);
                p.Rigidbody.AddTorque(Random.onUnitSphere * Random.Range(2f, 6f), ForceMode.VelocityChange);
            }
            int bent = Reshape(candidates);
            Log.Info($"K.R.A.K.E.N.: {leaving.Count} part(s) torn off, {bent} bent out of shape.");
        }

        /// <summary>
        /// The parts still on moved straight to their new poses (top down from the root, each turned about where it's
        /// attached and carried along by everything above it), then joined afresh where they are.
        /// </summary>
        int Reshape(List<Item> bend)
        {
            var twist = new Dictionary<Part, Item>();
            foreach (Item it in bend) if (it.P != null) twist[it.P] = it;
            var touched = new HashSet<Vessel>();
            foreach (Item it in bend) if (it.P != null && it.P.vessel != null) touched.Add(it.P.vessel);
            int count = 0;
            foreach (Vessel v in touched)
            {
                if (v == null || v.rootPart == null) continue;
                // Old poses, and the point each part turns about (its joint's anchor).
                var order = new List<Part>();
                var open = new Queue<Part>(); open.Enqueue(v.rootPart);
                while (open.Count > 0) { Part p = open.Dequeue(); if (p == null) continue; order.Add(p); foreach (Part c in p.children) if (c != null && c.vessel == v) open.Enqueue(c); }
                var oldPos = new Dictionary<Part, Vector3>(); var oldRot = new Dictionary<Part, Quaternion>();
                var pivot = new Dictionary<Part, Vector3>();
                var newPos = new Dictionary<Part, Vector3>(); var newRot = new Dictionary<Part, Quaternion>();
                foreach (Part p in order)
                {
                    oldPos[p] = p.transform.position; oldRot[p] = p.transform.rotation;
                    ConfigurableJoint j = p.attachJoint != null ? p.attachJoint.Joint : null;
                    pivot[p] = j != null ? j.transform.TransformPoint(j.anchor) : p.transform.position;
                }
                Vector3 vel = v.rootPart.Rigidbody != null ? v.rootPart.Rigidbody.velocity : Vector3.zero;
                foreach (Part p in order)
                {
                    Part up = p.parent;
                    if (up == null || !newPos.ContainsKey(up)) { newPos[p] = oldPos[p]; newRot[p] = oldRot[p]; continue; }
                    Quaternion carry = newRot[up] * Quaternion.Inverse(oldRot[up]);
                    Vector3 pos = newPos[up] + carry * (oldPos[p] - oldPos[up]);
                    Quaternion rot = carry * oldRot[p];
                    Vector3 piv = newPos[up] + carry * (pivot[p] - oldPos[up]);
                    if (twist.TryGetValue(p, out Item it) && !Docked(p))
                    {
                        float a = maxAngle * it.S, sh = maxShift * it.S;
                        Quaternion t = Quaternion.Euler(Random.Range(-a, a), Random.Range(-a, a), Random.Range(-a, a));
                        pos = piv + t * (pos - piv) + new Vector3(Random.Range(-sh, sh), Random.Range(-sh, sh), Random.Range(-sh, sh));
                        rot = t * rot;
                        count++;
                    }
                    newPos[p] = pos; newRot[p] = rot;
                }
                // Move them (in order, so each lands where it should whatever its transform parent did).
                foreach (Part p in order)
                {
                    p.transform.SetPositionAndRotation(newPos[p], newRot[p]);
                    if (p.rb != null)        // (Part.Rigidbody: its parent's, on a part with none)
                    {
                        p.rb.position = newPos[p]; p.rb.rotation = newRot[p];
                        p.rb.velocity = vel; p.rb.angularVelocity = Vector3.zero;
                    }
                }
                Physics.SyncTransforms();
                Rejoin(v, order);
            }
            return count;
        }

        static bool Docked(Part p) =>
            p.FindModuleImplementing<ModuleDockingNode>() != null || (p.parent != null && p.parent.FindModuleImplementing<ModuleDockingNode>() != null);

        /// <summary>
        /// Fresh joints at the parts' present poses: KSP's attach joints rebuilt (unbreakable for now), autostruts
        /// rebuilt, and any other joint between the craft's parts (another mod's) re-anchored where it is.
        /// </summary>
        void Rejoin(Vessel v, List<Part> order)
        {
            var own = new HashSet<Joint>();
            foreach (Part p in order)
            {
                if (p == null || p.parent == null || p.attachJoint == null) continue;
                if (Docked(p)) { foreach (ConfigurableJoint j in p.attachJoint.joints) if (j != null) own.Add(j); continue; }
                PartJoint old = p.attachJoint;
                foreach (ConfigurableJoint j in old.joints) if (j != null) DestroyImmediate(j);     // (no break event: not a decoupling)
                DestroyImmediate(old);
                p.attachJoint = null;
                p.CreateAttachJoint(p.attachMode);
                if (p.attachJoint == null) continue;
                foreach (ConfigurableJoint j in p.attachJoint.joints)
                    if (j != null) { j.breakForce = j.breakTorque = float.PositiveInfinity; own.Add(j); }
            }
            foreach (Part p in order) if (p != null && p.attachJoint != null) foreach (ConfigurableJoint j in p.attachJoint.joints) if (j != null) own.Add(j);
            // Everything else joining two of the craft's parts: anchored again where it is now.
            var parts = new HashSet<Rigidbody>();
            foreach (Part p in order) if (p != null && p.Rigidbody != null) parts.Add(p.Rigidbody);
            foreach (Part p in order)
            {
                if (p == null) continue;
                foreach (Joint j in p.GetComponents<Joint>())
                {
                    if (j == null || own.Contains(j) || j.connectedBody == null || !parts.Contains(j.connectedBody)) continue;
                    Rigidbody other = j.connectedBody;
                    if (!j.autoConfigureConnectedAnchor) j.connectedAnchor = other.transform.InverseTransformPoint(j.transform.TransformPoint(j.anchor));
                    j.connectedBody = null; j.connectedBody = other;      // (re-captures its starting pose)
                    if (j is ConfigurableJoint cj) { cj.targetRotation = Quaternion.identity; cj.targetPosition = Vector3.zero; }
                }
            }
            v.CycleAllAutoStrut();
            GameEvents.onVesselWasModified.Fire(v);      // (joint mods such as KJR rebuild theirs)
        }

        /// <summary>Settled: breakable again (KSP's own break forces for the new joints), and the new shape kept in the craft's part positions.</summary>
        void Release()
        {
            Unshake();
            var vessels = new HashSet<Vessel>();
            foreach (Item it in items)
            {
                Part p = it.P;
                invincible.Remove(p);
                if (p == null) continue;
                p.crashTolerance = it.Crash;
                if (stage >= 2 && p.attachJoint != null && !Docked(p))
                    p.attachJoint.SetUnbreakable(CheatOptions.UnbreakableJoints, p.rigidAttachment);    // (stage 2: rebuilt joints, nothing re-posed by drive targets)
                else
                {
                    var js = p.attachJoint != null ? p.attachJoint.joints : null;
                    if (js != null && it.BreakF != null)
                        for (int i = 0; i < js.Count && i < it.BreakF.Length; i++)
                            if (js[i] != null) { js[i].breakForce = it.BreakF[i]; js[i].breakTorque = it.BreakT[i]; }
                }
                if (p.vessel != null) vessels.Add(p.vessel);
            }
            foreach (Vessel v in vessels)
            {
                if (v == null || v.rootPart == null) continue;
                foreach (Part p in v.parts) if (p != null) p.UpdateOrgPosAndRot(v.rootPart);
                v.CycleAllAutoStrut();
            }
        }

        /// <summary>The colour ghosts: rising from the hit over the delay, full while it glitches, fading as it settles.</summary>
        void Update()
        {
            if (stage == 1 && shaking.EveryFrame) Jitter(true);
            float t = Time.time - start;
            float k = stage == 0 ? Mathf.Clamp01(t / Mathf.Max(0.1f, delay)) * 0.6f
                    : stage == 1 ? 1
                    : stage == 2 ? Mathf.Clamp01((settleUntil - Time.time) / SettleSeconds) : 0;
            foreach (Item it in items)
            {
                if (it.Ghost == null) continue;
                if (it.Ghost.Destroyed) { it.Ghost = null; continue; }
                it.Ghost.Block.SetVector(GlitchId, new Vector4(k * (0.5f + 0.5f * it.S), seed + it.Size * 37, it.Size, 9));
                it.Ghost.Apply();
            }
        }

        void OnDestroy()
        {
            if (stage == 1 || stage == 2) Release();      // (cut short: don't leave parts unbreakable)
            foreach (Item it in items) { invincible.Remove(it.P); taken.Remove(it.P); it.Ghost?.Destroy(); }
        }
    }
}
