using Xenvious.AdvancedPlacement;
using static Xenvious.GTA.Offsets.Editor;
using E = Xenvious.GTA.Offsets.Editor;

namespace Xenvious
{
    /// <summary>
    /// Adds and removes entries of the creator's entity arrays (props, vehicles, actors, ...).
    /// Remove works like the creator's own delete functions (fm_capture_creator,
    /// public_mission_creator): the entries after it move down by one, and so do the bitsets,
    /// per-rule arrays and index references that belong to them. Without that the rules and
    /// links of every later entity would point at its neighbour. The creator has to rebuild
    /// afterwards to show the change.
    /// </summary>
    public static class EntityList
    {
        public enum Kind { Prop, DynoProp, Vehicle, Actor, Weapon, Object, Location, Zone, Door }

        private readonly struct Spec
        {
            public readonly long Number, Base, Next;
            public Spec(long number, long first, long next) { Number = number; Base = first; Next = next; }
            public bool Ready => Number != 0 && Base != 0 && Next > 0;
            public long At(int index) => Base + index * Next;
        }

        private static Spec For(Kind kind)
        {
            switch (kind)
            {
                case Kind.Prop: return new Spec(E.Props.number, E.Props.loc, E.Props.NEXT);
                case Kind.DynoProp: return new Spec(E.DProps.number, E.DProps.loc, E.DProps.NEXT);
                case Kind.Vehicle: return new Spec(E.Vehicle.number, E.Vehicle.loc, E.Vehicle.NEXT);
                case Kind.Actor: return new Spec(E.Actor.number, E.Actor.locx, E.Actor.NEXT);
                case Kind.Weapon: return new Spec(E.Weapon.number, E.Weapon.locx, E.Weapon.NEXT);
                case Kind.Object: return new Spec(E.Objects.number, E.Objects.loc, E.Objects.NEXT);
                case Kind.Location: return new Spec(E.Locations.number, E.Locations.locart, E.Locations.NEXT);
                // vtox is element 0 of the zone's own position array: one past the zone's start.
                case Kind.Zone: return new Spec(E.Zones.number, E.Zones.vtox == 0 ? 0 : E.Zones.vtox - 1, E.Zones.NEXT);
                case Kind.Door: return new Spec(E.Doors.number, E.Doors.loc, E.Doors.NEXT);
                default: return default;
            }
        }

        public static int Count(Kind kind)
        {
            var a = For(kind);
            return a.Ready && MainWindow.m.IsProcOpen ? new Global(a.Number).Get<int>() : 0;
        }

        /// <summary>
        /// How many entries the creator allows, never more than the array holds (its size slot
        /// sits just before element 0). Writing past it would overwrite unrelated job data.
        /// </summary>
        public static int Capacity(Kind kind)
        {
            var a = For(kind);
            if (!a.Ready || !MainWindow.m.IsProcOpen)
                return 0;
            int limit = Limit(kind);
            int size = new Global(a.Base - 1).Get<int>();
            return size > 0 && size < limit ? size : limit;
        }

        private static int Limit(Kind kind)
        {
            switch (kind)
            {
                case Kind.Prop: return PropPlacementService.PropLimit;
                case Kind.DynoProp: return 32;
                case Kind.Vehicle: return CreatorLimits.Vehicles;
                case Kind.Actor: return CreatorLimits.Actors(CreatorMap.CurrentCreator());
                case Kind.Weapon: return CreatorLimits.Weapons;
                case Kind.Zone: return CreatorLimits.Zones;
                case Kind.Object: return 20;
                case Kind.Location: return 20;
                case Kind.Door: return 32;
                default: return 0;
            }
        }

        /// <summary>Opens one more entry at the end. Returns its index, or -1 when the list is full.</summary>
        public static int Add(Kind kind)
        {
            var a = For(kind);
            int n = Count(kind);
            if (!a.Ready || n < 0 || n >= Capacity(kind))
                return -1;
            new Global(a.Number).SetInt(n + 1);
            return n;
        }

        /// <summary>
        /// Copies an entry to a new one at the end, with its rule data and bits. Returns the new
        /// index, or -1 when the list is full.
        /// </summary>
        public static int Duplicate(Kind kind, int index)
        {
            var a = For(kind);
            int n = Count(kind);
            if (!a.Ready || index < 0 || index >= n || n >= Capacity(kind))
                return -1;
            CopyEntry(a, index, n);
            foreach (var bits in BitSets(kind))
                bits.Copy(index, n);
            foreach (var rule in RuleArrays(kind))
                rule.Copy(index, n);
            new Global(a.Number).SetInt(n + 1);
            return n;
        }

        /// <summary>Deletes an entry the way the creator does. False when there is nothing to delete.</summary>
        public static bool RemoveAt(Kind kind, int index)
        {
            var a = For(kind);
            int n = Count(kind);
            if (!a.Ready || index < 0 || index >= n)
                return false;

            for (int i = index; i < n - 1; i++)
                CopyEntry(a, i + 1, i);
            new Global(a.Number).SetInt(n - 1);

            foreach (var bits in BitSets(kind))
                bits.Remove(index, n);
            foreach (var rule in RuleArrays(kind))
                rule.Remove(index, n);
            FixReferences(kind, index);

            int extraType = ExtraType(kind);
            if (extraType > 0)
                ExtraObjectives.OnEntityDeleted(extraType, index);
            return true;
        }

        private static int ExtraType(Kind kind)
        {
            switch (kind)
            {
                case Kind.Actor: return ExtraObjectives.TypePed;
                case Kind.Vehicle: return ExtraObjectives.TypeVehicle;
                case Kind.Object: return ExtraObjectives.TypeObject;
                case Kind.Location: return ExtraObjectives.TypeGoTo;
                default: return 0;
            }
        }

        // Props link to each other by index (f_30[0..4], read by func_2209) and dynamic props to a
        // prop (dynrpil), props to a dynamic prop (prpdypil). The creator lowers every link above
        // the deleted index and leaves links to the deleted entry itself as they are.
        private static void FixReferences(Kind kind, int index)
        {
            if (kind == Kind.Prop)
            {
                int props = Count(Kind.Prop);
                if (E.Props.prpsdp != 0)
                    for (int p = 0; p < props; p++)
                        for (int j = 0; j < 5; j++)
                            LowerAbove(E.Props.prpsdp + p * E.Props.NEXT + j, index);
                int dprops = Count(Kind.DynoProp);
                if (E.DProps.dynrpil != 0)
                    for (int d = 0; d < dprops; d++)
                        LowerAbove(E.DProps.dynrpil + d * E.DProps.NEXT, index);
            }
            else if (kind == Kind.DynoProp && E.Props.prpdypil != 0)
            {
                int props = Count(Kind.Prop);
                for (int p = 0; p < props; p++)
                    LowerAbove(E.Props.prpdypil + p * E.Props.NEXT, index);
            }
        }

        private static void LowerAbove(long global, int index)
        {
            var g = new Global(global);
            int v = g.Get<int>();
            if (v > index)
                g.SetInt(v - 1);
        }

        private static void CopyEntry(Spec a, int from, int to)
        {
            int words = (int)a.Next;
            var source = new Global(a.At(from));
            var target = new Global(a.At(to));
            // Globals live in blocks of 0x40000; copy in one piece only when both entries are contiguous.
            if (Contiguous(a.At(from), words) && Contiguous(a.At(to), words))
            {
                target.SetBytes(source.GetBytes(words * 8));
                return;
            }
            for (int k = 0; k < words; k++)
                new Global(a.At(to) + k).SetLong(new Global(a.At(from) + k).Get<long>());
        }

        private static bool Contiguous(long global, int words) =>
            new Global(global + words - 1).GetAddress() - new Global(global).GetAddress() == (words - 1) * 8L;

        // ---- bitsets: one bit per entity --------------------------------------------------

        private sealed class BitSet
        {
            private readonly long _first;      // word 0 of team 0
            private readonly long _teamNext;   // 0: one set for all teams
            private readonly int _teams;
            private readonly int _bitsPerWord;

            public BitSet(long first, long teamNext, int teams, int bitsPerWord)
            {
                _first = first;
                _teamNext = teamNext;
                _teams = teams;
                _bitsPerWord = bitsPerWord;
            }

            public bool Ready => _first != 0;

            private long Word(int team, int bit) => _first + team * _teamNext + bit / _bitsPerWord;

            private bool Get(int team, int bit) => (new Global(Word(team, bit)).Get<int>() & (1 << (bit % _bitsPerWord))) != 0;

            private void Set(int team, int bit, bool on)
            {
                var g = new Global(Word(team, bit));
                int v = g.Get<int>();
                int mask = 1 << (bit % _bitsPerWord);
                int next = on ? v | mask : v & ~mask;
                if (next != v)
                    g.SetInt(next);
            }

            public void Remove(int index, int count)
            {
                for (int t = 0; t < _teams; t++)
                {
                    for (int i = index; i < count - 1; i++)
                        Set(t, i, Get(t, i + 1));
                    Set(t, count - 1, false);
                }
            }

            public void Copy(int from, int to)
            {
                for (int t = 0; t < _teams; t++)
                    Set(t, to, Get(t, from));
            }
        }

        private static BitSet[] BitSets(Kind kind)
        {
            switch (kind)
            {
                // burst is one int for all vehicles; mcvbs one int per team (4 teams).
                case Kind.Vehicle:
                    return Ready(new BitSet(E.Vehicle.burst, 0, 1, 32), new BitSet(mcvbs, 1, 4, 32));
                // mcpbs, mcgbs, rpgbs: per team int[3], 31 bits a word (func_2369 / func_2370).
                case Kind.Actor:
                    return Ready(new BitSet(mcpbs, mcpbs_NEXT, 4, 31), new BitSet(mcgbs, mcpbs_NEXT, 4, 31), new BitSet(rpgbs, mcpbs_NEXT, 4, 31));
                default:
                    return new BitSet[0];
            }
        }

        private static BitSet[] Ready(params BitSet[] sets) => System.Array.FindAll(sets, s => s.Ready);

        // ---- per-rule arrays: [team][rule][entity] -----------------------------------------

        private sealed class RuleArray
        {
            private readonly long _first;
            private readonly long _ruleNext;
            private readonly int _empty;     // what the creator writes for "none"

            public RuleArray(long first, long ruleNext, int empty)
            {
                _first = first;
                _ruleNext = ruleNext;
                _empty = empty;
            }

            public bool Ready => _first != 0 && _ruleNext > 0 && team_NEXT > 0 && tnum != 0 && nrl != 0;

            private void EachRule(System.Action<long> row)
            {
                int teams = new Global(tnum).Get<int>();
                for (int t = 0; t < teams && t < 4; t++)
                {
                    // Never past the rule array: its size slot sits before row 0's own size slot.
                    int rules = new Global(nrl + t * team_NEXT).Get<int>();
                    int rows = new Global(_first + t * team_NEXT - 2).Get<int>();
                    for (int r = 0; r < rules && r < rows; r++)
                        row(_first + t * team_NEXT + r * _ruleNext);
                }
            }

            public void Remove(int index, int count)
            {
                EachRule(row =>
                {
                    for (int e = index; e < count - 1; e++)
                        new Global(row + e).SetInt(new Global(row + e + 1).Get<int>());
                    new Global(row + count - 1).SetInt(_empty);
                });
            }

            public void Copy(int from, int to)
            {
                EachRule(row => new Global(row + to).SetInt(new Global(row + from).Get<int>()));
            }
        }

        private static RuleArray[] RuleArrays(Kind kind)
        {
            switch (kind)
            {
                case Kind.Vehicle:
                    return Ready(new RuleArray(irlw, irlw_NEXT, -1));
                case Kind.Actor:
                    return Ready(new RuleArray(pelw, pelw_NEXT, -1), new RuleArray(pgtA, pelw_NEXT, -2), new RuleArray(pgtB, pelw_NEXT, -1));
                case Kind.Object:
                    return Ready(new RuleArray(oblw, oblw_NEXT, -1), new RuleArray(ogtA, oblw_NEXT, -2), new RuleArray(ogtB, oblw_NEXT, -1));
                case Kind.Location:
                    return Ready(new RuleArray(lolw, lolw_NEXT, -1));
                default:
                    return new RuleArray[0];
            }
        }

        private static RuleArray[] Ready(params RuleArray[] arrays) => System.Array.FindAll(arrays, a => a.Ready);
    }
}
