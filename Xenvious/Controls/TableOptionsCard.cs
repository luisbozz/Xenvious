using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Xenvious
{
    /// <summary>
    /// An options card whose groups come from a table: switches (single bits of a bitset field),
    /// numbers, dropdowns, Mission Flags, team switches and entity links, each with the
    /// controller that reads it. Most quick wins (vehicles, objects, locations, actors, zones,
    /// race, job and interior options) are such tables of what the JSON key docs found the
    /// controllers read.
    /// </summary>
    public abstract class TableOptionsCard : EntityOptionsCard
    {
        protected enum Kind { Group, Bit, Int, Float, Choice, Flag, Teams, Link, Note, Jump, Needs, Vector, Custom }

        protected sealed class Entry
        {
            public Kind Kind;
            public string Key, Fallback, HelpKey, HelpFallback, Icon;
            public Func<long> Field, Field2;
            public int Bit = -1;
            public int[] Bits;
            public bool AutoOpen;
            public Ctl Ctl;
            public int Default;
            public float DefaultFloat;
            public Func<IEnumerable<(int Value, string Text)>> Choices;
            /// <summary>Choices that depend on the entry (e.g. its model); used instead of Choices when set.</summary>
            public Func<int, IEnumerable<(int Value, string Text)>> ChoicesFor;
            public (int Type, string Key, string Fallback)[] Links;
            /// <summary>Shown only while this is true for the entry (another option it depends on).</summary>
            public Func<int, bool> When;
            /// <summary>Flag: text of -1; jump: where it goes.</summary>
            public string OffKey, OffFallback;
            public Action Go;
            /// <summary>Runs after the user changed the value (e.g. a creator rebuild, for values the creator only reads when it creates the entity).</summary>
            public Action After;
            /// <summary>Custom: builds its own editor for entry i.</summary>
            public Action<int> Build;
            /// <summary>Needs: the job option (menubs field, bit) and whether it must be on or off.</summary>
            public int MenuSet, MenuBit;
            public bool MenuOn;
        }

        protected TableOptionsCard() { }

        protected abstract IEnumerable<Entry> Table();

        private List<Entry> _table;
        private List<Entry> Rows => _table ?? (_table = Table().ToList());

        /// <summary>Fields the When conditions read, so a change there rebuilds the card too.</summary>
        protected virtual IEnumerable<long> Watched() => Enumerable.Empty<long>();

        // ---- table entries -----------------------------------------------------------------

        protected static Entry G(string key, string fallback, string icon = null, bool open = false) =>
            new Entry { Kind = Kind.Group, Key = key, Fallback = fallback, Icon = icon, AutoOpen = open };

        protected static Entry B(Func<long> field, int bit, string key, string fallback, string helpKey = null, string helpFallback = null) =>
            new Entry { Kind = Kind.Bit, Field = field, Bit = bit, Key = key, Fallback = fallback, HelpKey = helpKey, HelpFallback = helpFallback };

        /// <summary>A number; <paramref name="def"/> is the value that counts as "not set".</summary>
        protected static Entry I(Func<long> field, string key, string fallback, int def = 0, string helpKey = null, string helpFallback = null) =>
            new Entry { Kind = Kind.Int, Field = field, Key = key, Fallback = fallback, Default = def, HelpKey = helpKey, HelpFallback = helpFallback };

        protected static Entry F(Func<long> field, string key, string fallback, float def = 0, string helpKey = null, string helpFallback = null) =>
            new Entry { Kind = Kind.Float, Field = field, Key = key, Fallback = fallback, DefaultFloat = def, HelpKey = helpKey, HelpFallback = helpFallback };

        /// <summary>An editor the card builds itself (Kind.Custom); the fields it reads go in Watched().</summary>
        protected static Entry Custom(Action<int> build, Ctl ctl = Ctl.Any) => new Entry { Kind = Kind.Custom, Field = () => 1, Build = build, Ctl = ctl };

        /// <summary>Three floats from <paramref name="field"/> on (X, Y, Z).</summary>
        protected static Entry Vector(Func<long> field, string key, string fallback, string helpKey = null, string helpFallback = null) =>
            new Entry { Kind = Kind.Vector, Field = field, Key = key, Fallback = fallback, HelpKey = helpKey, HelpFallback = helpFallback };

        /// <summary>A dropdown with fixed choices (value, text key, English text; key null = the text is a name).</summary>
        protected static Entry C(Func<long> field, string key, string fallback, params (int Value, string Key, string Fallback)[] choices) =>
            new Entry { Kind = Kind.Choice, Field = field, Key = key, Fallback = fallback, Default = choices.Length > 0 ? choices[0].Value : 0,
                Choices = () => choices.Select(c => (c.Value, c.Key == null ? c.Fallback : T(c.Key, c.Fallback))) };

        /// <summary>A dropdown whose choices are read when it is built (game texts, job data); the first is the default.</summary>
        protected static Entry CD(Func<long> field, string key, string fallback, int def, Func<IEnumerable<(int, string)>> choices, string helpKey = null, string helpFallback = null) =>
            new Entry { Kind = Kind.Choice, Field = field, Key = key, Fallback = fallback, Default = def, Choices = choices, HelpKey = helpKey, HelpFallback = helpFallback };

        /// <summary>A dropdown whose choices depend on the entry (its model ...); the first argument is the default.</summary>
        protected static Entry CI(Func<long> field, string key, string fallback, int def, Func<int, IEnumerable<(int, string)>> choices, string helpKey = null, string helpFallback = null) =>
            new Entry { Kind = Kind.Choice, Field = field, Key = key, Fallback = fallback, Default = def, ChoicesFor = choices, HelpKey = helpKey, HelpFallback = helpFallback };

        /// <summary>A Mission Flag field; -1 shows as <paramref name="offFallback"/> (default "Off").</summary>
        protected static Entry Flag(Func<long> field, string key, string fallback, string offKey = null, string offFallback = null, string helpKey = null, string helpFallback = null) =>
            new Entry { Kind = Kind.Flag, Field = field, Key = key, Fallback = fallback, Default = -1, OffKey = offKey, OffFallback = offFallback, HelpKey = helpKey, HelpFallback = helpFallback };

        /// <summary>A grey line (shown while When holds).</summary>
        protected static Entry Note(string key, string fallback, Func<int, bool> when = null) =>
            new Entry { Kind = Kind.Note, Field = () => 1, Key = key, Fallback = fallback, When = when };

        /// <summary>A link to the page where a related setting is.</summary>
        protected static Entry Jump(string key, string fallback, Action go, Func<int, bool> when = null) =>
            new Entry { Kind = Kind.Jump, Field = () => 1, Key = key, Fallback = fallback, Go = go, When = when };

        /// <summary>
        /// A job option (menubs field <paramref name="set"/>, bit <paramref name="bit"/>) the options below
        /// depend on: while it is not as needed, a note names it and links to it. "{0}" in the text is its name.
        /// </summary>
        protected static Entry Needs(Func<long> menubs, int set, int bit, bool on, string key, string fallback) =>
            new Entry { Kind = Kind.Needs, Field = menubs, MenuSet = set, MenuBit = bit, MenuOn = on, Key = key, Fallback = fallback };

        /// <summary>Whether job option bit <paramref name="bit"/> of <paramref name="menubs"/> is as needed (job-wide, entry 0).</summary>
        protected bool MenuIs(Func<long> menubs, int bit, bool on) => menubs() == 0 || Bit(menubs(), 0, bit) == on;

        protected static Entry Mission(Entry e) { e.Ctl = Ctl.Mission; return e; }
        protected static Entry Race(Entry e) { e.Ctl = Ctl.Race; return e; }

        /// <summary>One bit per team: bits[team].</summary>
        protected static Entry Teams(Func<long> field, int[] bits, string key, string fallback, string helpKey = null, string helpFallback = null) =>
            new Entry { Kind = Kind.Teams, Field = field, Bits = bits, Key = key, Fallback = fallback, HelpKey = helpKey, HelpFallback = helpFallback };

        /// <summary>A linked entity: type field and index field.</summary>
        protected static Entry Link(Func<long> type, Func<long> index, string key, string fallback, params (int Type, string Key, string Fallback)[] types) =>
            new Entry { Kind = Kind.Link, Field = type, Field2 = index, Key = key, Fallback = fallback, Links = types };

        protected static Entry V3(Entry e) { e.Ctl = Ctl.V3; return e; }
        protected static Entry V1(Entry e) { e.Ctl = Ctl.V1; return e; }
        protected static Entry When(Entry e, Func<int, bool> shown) { e.When = shown; return e; }
        protected static Entry After(Entry e, Action after) { e.After = after; return e; }

        // ---- card --------------------------------------------------------------------------

        protected override void Declare()
        {
            foreach (var e in Rows.Where(e => e.Kind == Kind.Group))
                Ensure(e.Key, e.Fallback, e.Icon, e.AutoOpen);
        }

        public override IEnumerable<(string Title, string Key)> SearchItems()
        {
            Mount();
            string group = null;
            foreach (var e in Rows)
            {
                if (e.Kind == Kind.Group)
                {
                    group = e.Key;
                    yield return (T(e.Key, e.Fallback), group);
                }
                else if (group != null && e.Kind != Kind.Note && e.Kind != Kind.Jump && e.Kind != Kind.Custom)
                    yield return (T(e.Key, e.Fallback), group);
            }
        }

        protected override string State(int i)
        {
            var fields = Rows.Where(e => e.Kind != Kind.Group && e.Kind != Kind.Note && e.Kind != Kind.Jump && e.Kind != Kind.Custom)
                .SelectMany(e => e.Kind == Kind.Vector ? new[] { (e.Field(), true), (e.Field() + 1, true), (e.Field() + 2, true) }
                    : e.Field2 == null ? new[] { (e.Field(), e.Kind == Kind.Float) } : new[] { (e.Field(), false), (e.Field2(), false) })
                .Concat(Watched().Select(f => (f, false)))
                .Distinct();
            return string.Join("|", fields.Select(f => f.Item2 ? GetFloat(f.Item1, i).ToString(CultureInfo.InvariantCulture) : GetInt(f.Item1, i).ToString(CultureInfo.InvariantCulture)));
        }

        protected override void Build(int i)
        {
            foreach (var e in Rows)
            {
                if (e.Kind == Kind.Group)
                {
                    Group(e.Key, e.Fallback, e.Icon, e.AutoOpen);
                    continue;
                }
                long field = e.Field();
                if (field == 0 || (e.When != null && !e.When(i)))
                    continue;
                string label = e.Key == null ? null : T(e.Key, e.Fallback);
                string help = e.HelpKey == null ? null : T(e.HelpKey, e.HelpFallback);
                switch (e.Kind)
                {
                    case Kind.Bit:
                        BitRow(field, i, e.Bit, label, help, e.Ctl);
                        break;
                    case Kind.Choice:
                    {
                        int v = GetInt(field, i);
                        Row(label, Combo(e.ChoicesFor != null ? e.ChoicesFor(i) : e.Choices(), v, nv => { SetInt(field, i, nv); e.After?.Invoke(); }), help, e.Ctl, v != e.Default);
                        break;
                    }
                    case Kind.Float:
                    {
                        float v = GetFloat(field, i);
                        Row(label, FloatBox(v, nv => SetFloat(field, i, nv)), help, e.Ctl, Math.Abs(v - e.DefaultFloat) > 0.0001f);
                        break;
                    }
                    case Kind.Int:
                    {
                        int v = GetInt(field, i);
                        Row(label, IntBox(v, nv => SetInt(field, i, nv)), help, e.Ctl, v != e.Default);
                        break;
                    }
                    case Kind.Flag:
                        FlagRow(field, i, label, help, e.Ctl, e.OffKey == null ? null : T(e.OffKey, e.OffFallback));
                        break;
                    case Kind.Note:
                        Note(label);
                        break;
                    case Kind.Custom:
                        if (Fits(e.Ctl))
                            e.Build(i);
                        break;
                    case Kind.Vector:
                    {
                        bool set = GetFloat(field, i) != 0f || GetFloat(field + 1, i) != 0f || GetFloat(field + 2, i) != 0f;
                        Row(label, Vec3(field, i), help, e.Ctl, set, wide: true);
                        break;
                    }
                    case Kind.Jump:
                        Link(label, e.Go);
                        break;
                    case Kind.Needs:
                    {
                        // Job options are job-wide: entry 0 of the menubs global.
                        if (Bit(field, 0, e.MenuBit) == e.MenuOn)
                            break;
                        string name = MenuBitsView.NameOf(e.MenuSet, e.MenuBit);
                        Note(string.Format(CultureInfo.CurrentCulture, label, name));
                        int set = e.MenuSet, bit = e.MenuBit;
                        Link(T("po_menubit_jump", "Job options") + " › " + name, () => MainWindow.Instance?.OpenMenuBit(set, bit));
                        break;
                    }
                    case Kind.Teams:
                        TeamChips(field, i, e.Bits, label, help, e.Ctl);
                        break;
                    case Kind.Link:
                        LinkRow(field, e.Field2(), i, label, e.Links, help, e.Ctl);
                        break;
                }
            }
        }
    }
}
