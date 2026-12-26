using System;
using System.Collections.Generic;
using UnityEngine;
using FarFutureWeaponry.Core;

namespace FarFutureWeaponry
{
    /// <summary>The superlaser being built, for FFW's window in the editor: what each beam puts out, and the first thing wrong.</summary>
    internal sealed class LaserStats
    {
        internal struct Row { public string Name; public double Power; public Part Source, Out; }
        public readonly List<Row> Rows = new List<Row>();
        public double Total, Need, Have, HeatMW, Seconds;      // (Need: its strongest beam's: dampeners work for every beam at once)
        double made;
        /// <summary>What its generators put out in one firing (power x seconds), into accumulators or not.</summary>
        public double Energy => made * Seconds;
        public string Issue;

        public static LaserStats Of(List<Part> parts)
        {
            var s = new LaserStats();
            ShipIndex ix = ShipIndex.Of(parts);
            if (ix == null) return s;
            foreach (ModuleFFWDampener d in ix.Dampeners) if (d != null) s.Have += d.handles;
            bool meets = ix.Tributaries.Count > 0 || ix.Dishes.Count > 0;
            var banks = new HashSet<ModuleFFWCapacitor>(); double draw = 0, limit = double.MaxValue;
            var issues = new List<KeyValuePair<string, string>>(); double first = double.MaxValue; int n = 0, feeds = 0, sources = 0; bool array = false;
            foreach (ModuleFFWBeamGenerator g in ix.Generators)
            {
                if (g == null || g.Trace == null) continue;
                if (g is ModuleFFWAccumulator bomb && bomb.IsBomb) continue;      // (its own beam only sets it off)
                sources++;
                s.Need = Math.Max(s.Need, g.OwnPower); s.HeatMW += g.HeatsLoop ? g.HeatMW : 0;
                if (!(g is ModuleFFWAccumulator)) { draw += g.ChargePerSecond; foreach (ModuleFFWCapacitor c in g.Banks) banks.Add(c); if (!g.HeatsLoop) limit = Math.Min(limit, g.maxFireSeconds); }
                string name = null;
                foreach (var b in g.Beams())
                {
                    bool feed = b.Key.End == BeamEnd.Stored;
                    if (feed) feeds++; else { n++; s.Total += b.Key.Power; }
                    if (!(g is ModuleFFWAccumulator)) s.made += b.Key.Power;
                    array |= b.Key.End == BeamEnd.TributaryArray;
                    var row = new Row { Name = feed ? $"Accumulator feed {feeds}" : $"Tributary {n}", Power = b.Key.Power, Source = g.part, Out = b.Value };
                    s.Rows.Add(row); if (name == null) name = row.Name;
                }
                string issue = g.FirstIssue(meets, out double at);
                if (issue == null) continue;
                if (at < first - 0.01) { first = at; issues.Insert(0, new KeyValuePair<string, string>(name, issue)); } else issues.Add(new KeyValuePair<string, string>(name, issue));
            }
            if (banks.Count > 0 && draw > 0) { double full = 0; foreach (ModuleFFWCapacitor c in banks) full += c.Max; s.Seconds = Math.Min(limit, full / draw); }
            if (issues.Count > 0)
            {
                string it = issues[0].Value; bool every = issues.Count == sources && issues.TrueForAll(q => q.Value == it);
                s.Issue = every || issues[0].Key == null || s.Rows.Count < 2 ? it : $"{issues[0].Key}: {char.ToLower(it[0])}{it.Substring(1)}";
            }
            else if (array) s.Issue = AtDish(ix, parts, s);
            return s;
        }

        // The beams are fine up to their arrays: what's next is where they meet.
        static string AtDish(ShipIndex ix, List<Part> parts, LaserStats s)
        {
            ModuleFFWDish dish = ix.Dishes.Find(d => d != null);
            if (dish == null) return "No focusing dish";
            foreach (Part p in ix.Tributaries)
                switch (Convergence.Aim(p, dish.Focus, parts, out _, out _))
                {
                    case Convergence.Reach.TooFar: return "A tributary array faces too far from the dish's focus";
                    case Convergence.Reach.TooClose: return "A tributary array is too close to the dish's focus";
                    case Convergence.Reach.Dish: return "The dish blocks a tributary array";
                }
            return s.Total > dish.maxPower && dish.maxPower > 0 ? $"Too much power for the dish ({dish.maxPower:N0})" : null;
        }
    }
}
