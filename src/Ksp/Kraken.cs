using System.Collections.Generic;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// The K.R.A.K.E.N. missile's hit: a Kraken attack on a whole craft, strongest near where it hit.
    /// <para>For <see cref="glitchSeconds"/> every part shakes and jerks about, unbreakable and immune to damage (joints
    /// can't break, crashes and BDArmory damage do nothing). Then a random share of the parts (<see cref="detachShare"/>)
    /// come off and fly away, and every other part is left attached at a new angle (up to <c>maxAngle</c> degrees about
    /// each axis) and place (up to <c>maxShift</c> m along each), scaled by how near the hit it is. The new shape is
    /// held by the parts' own joints (their drive targets) and kept in the craft's saved part positions; after a moment
    /// to settle the parts are breakable again.</para>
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
            public Vector3 Push, Twist; public float NextKick;
        }

        readonly List<Item> items = new List<Item>();
        Vessel vessel;
        float start, delay, glitchSeconds, detachShare, maxAngle, maxShift;
        int stage;          // 0 waiting for the wave, 1 glitching, 2 settling, 3 done
        float settleUntil;
        const float SettleSeconds = 2;

        public static void Start(Vessel v, Vector3 at, float delay, float seconds, float share, float angle, float shift)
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
            float far = 1;
            foreach (Part p in v.parts) if (p != null) far = Mathf.Max(far, Vector3.Distance(p.transform.position, at));
            foreach (Part p in v.parts)
            {
                if (p == null) continue;
                float d = Vector3.Distance(p.transform.position, at);
                k.items.Add(new Item { P = p, S = Mathf.Lerp(1, 0.35f, d / far) });
            }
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
                p.ReleaseAutoStruts();       // (they'd hold the old shape)
            }
            if (vessel == FlightGlobals.ActiveVessel) ScreenGlitch.Play(glitchSeconds, 0.7f, true);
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

        /// <summary>Each part jerked about on its own: random shoves and twists, a new one every few frames.</summary>
        void Shake()
        {
            float now = Time.time;
            foreach (Item it in items)
            {
                Part p = it.P;
                if (p == null || p.Rigidbody == null) continue;
                if (now >= it.NextKick)
                {
                    it.NextKick = now + Random.Range(0.04f, 0.15f);
                    it.Push = Random.onUnitSphere * Random.Range(10f, 40f) * it.S;
                    it.Twist = Random.onUnitSphere * Random.Range(5f, 25f) * it.S;
                }
                p.Rigidbody.AddForce(it.Push, ForceMode.Acceleration);
                p.Rigidbody.AddTorque(it.Twist, ForceMode.Acceleration);
            }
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
            foreach (Item it in candidates) Repose(it);
            Log.Info($"K.R.A.K.E.N.: {leaving.Count} part(s) torn off, {candidates.Count} bent out of shape.");
        }

        /// <summary>Its joint's drive targets set to a new angle and place: the joint pulls it there and holds it.</summary>
        void Repose(Item it)
        {
            PartJoint pj = it.P.attachJoint;
            if (pj == null || pj.joints == null || pj.joints.Count == 0 || pj.Joint == null) return;
            // Big nodes have several joints, each about its own anchor: one alone can take a new pose.
            for (int i = pj.joints.Count - 1; i >= 1; i--) { if (pj.joints[i] != null) Destroy(pj.joints[i]); pj.joints.RemoveAt(i); }
            ConfigurableJoint j = pj.Joint;
            if (j.angularXMotion == ConfigurableJointMotion.Locked || j.xMotion == ConfigurableJointMotion.Locked)
            {
                // A rigid attachment can't move at all: free it within limits (the drives still hold it firm).
                j.xMotion = j.yMotion = j.zMotion = ConfigurableJointMotion.Limited;
                j.angularXMotion = j.angularYMotion = j.angularZMotion = ConfigurableJointMotion.Limited;
                j.linearLimit = new SoftJointLimit { limit = 1 };
                j.lowAngularXLimit = new SoftJointLimit { limit = -177 };
                j.highAngularXLimit = new SoftJointLimit { limit = 177 };
                j.angularYLimit = new SoftJointLimit { limit = 177 };
                j.angularZLimit = new SoftJointLimit { limit = 177 };
            }
            float a = maxAngle * it.S, s = maxShift * it.S;
            j.targetRotation = Quaternion.Euler(Random.Range(-a, a), Random.Range(-a, a), Random.Range(-a, a));
            j.targetPosition = new Vector3(Random.Range(-s, s), Random.Range(-s, s), Random.Range(-s, s));
        }

        /// <summary>Settled: breakable again, and the new shape kept in the craft's part positions.</summary>
        void Release()
        {
            var vessels = new HashSet<Vessel>();
            foreach (Item it in items)
            {
                Part p = it.P;
                invincible.Remove(p);
                if (p == null) continue;
                p.crashTolerance = it.Crash;
                var js = p.attachJoint != null ? p.attachJoint.joints : null;
                if (js != null && it.BreakF != null)
                    for (int i = 0; i < js.Count && i < it.BreakF.Length; i++)
                        if (js[i] != null) { js[i].breakForce = it.BreakF[i]; js[i].breakTorque = it.BreakT[i]; }
                if (p.vessel != null) vessels.Add(p.vessel);
            }
            foreach (Vessel v in vessels)
            {
                if (v == null || v.rootPart == null) continue;
                foreach (Part p in v.parts) if (p != null) p.UpdateOrgPosAndRot(v.rootPart);
                v.CycleAllAutoStrut();
            }
        }

        void OnDestroy()
        {
            if (stage == 1 || stage == 2) Release();      // (cut short: don't leave parts unbreakable)
            foreach (Item it in items) invincible.Remove(it.P);
        }
    }
}
