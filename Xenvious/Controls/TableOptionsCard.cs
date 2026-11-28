using System;
using System.Collections.Generic;
using System.Linq;

namespace Xenvious
{
    /// <summary>
    /// An option card whose rows come from a table: groups, single bits of a bitset field, and
    /// int or float fields. The entity pages' quick wins (vehicles, objects, locations) use it,
    /// so each card is a list of what the JSON key docs found the controllers read.
    /// </summary>
    public abstract class TableOptionsCard : EntityOptionsCard
    {
        protected sealed class Entry
        {
            public string Key, Fallback, NoteKey, NoteFallback;
            public Func<long> Field;
            public int Bit = -1;
            public bool IsGroup, IsFloat;
            public (int Value, string Key, string Fallback)[] Choices;
        }

        protected TableOptionsCard(string titleKey, string titleFallback) : base(titleKey, titleFallback) { }

        protected abstract IEnumerable<Entry> Table();

        protected static Entry G(string key, string fallback) => new Entry { IsGroup = true, Key = key, Fallback = fallback };

        protected static Entry B(Func<long> field, int bit, string key, string fallback, string noteKey = null, string noteFallback = null) =>
            new Entry { Field = field, Bit = bit, Key = key, Fallback = fallback, NoteKey = noteKey, NoteFallback = noteFallback };

        protected static Entry I(Func<long> field, string key, string fallback, string noteKey = null, string noteFallback = null) =>
            new Entry { Field = field, Key = key, Fallback = fallback, NoteKey = noteKey, NoteFallback = noteFallback };

        protected static Entry F(Func<long> field, string key, string fallback, string noteKey = null, string noteFallback = null) =>
            new Entry { Field = field, IsFloat = true, Key = key, Fallback = fallback, NoteKey = noteKey, NoteFallback = noteFallback };

        protected static Entry C(Func<long> field, string key, string fallback, params (int Value, string Key, string Fallback)[] choices) =>
            new Entry { Field = field, Key = key, Fallback = fallback, Choices = choices };

        // Notes used by many rows.
        protected static Entry V3(Entry e) { e.NoteKey = "po_v3"; e.NoteFallback = "Mission controller v3 only."; return e; }
        protected static Entry V1(Entry e) { e.NoteKey = "po_v1"; e.NoteFallback = "Oldest mission controller only."; return e; }

        protected override string State(int i)
        {
            var fields = Table().Where(e => !e.IsGroup).Select(e => (e.Field(), e.IsFloat)).Distinct();
            return string.Join("|", fields.Select(f => f.Item2 ? GetFloat(f.Item1, i).ToString() : GetInt(f.Item1, i).ToString()));
        }

        protected override void Build(int i)
        {
            foreach (var e in Table())
            {
                if (e.IsGroup)
                {
                    Group(T(e.Key, e.Fallback));
                    continue;
                }
                long field = e.Field();
                if (field == 0)
                    continue;
                string note = e.NoteKey == null ? null : T(e.NoteKey, e.NoteFallback);
                if (e.Bit >= 0)
                    BitRow(field, i, e.Bit, T(e.Key, e.Fallback), note);
                else if (e.Choices != null)
                    Row(T(e.Key, e.Fallback), Combo(e.Choices.Select(c => (c.Value, c.Key == null ? c.Fallback : T(c.Key, c.Fallback))), GetInt(field, i), v => SetInt(field, i, v)), note);
                else if (e.IsFloat)
                    Row(T(e.Key, e.Fallback), FloatBox(GetFloat(field, i), v => SetFloat(field, i, v)), note);
                else
                    Row(T(e.Key, e.Fallback), IntBox(GetInt(field, i), v => SetInt(field, i, v)), note);
            }
        }
    }
}
