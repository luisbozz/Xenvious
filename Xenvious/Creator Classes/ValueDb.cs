// Value database: loads OfflineData/valuedb.json.gz (tools/valuedb/build.py) and searches it.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xenvious.Logging;

namespace Xenvious
{
    /// <summary>
    /// What is known about every key of a job JSON: research, the 1.73 script scan and where
    /// Xenvious edits it. The file is 24 MB of JSON; parsed whole it would hold several times that,
    /// so each entry is kept as compact JSON text and parsed only when it is shown. The search runs
    /// over one lowercase text per entry and per researched bit, built once at load.
    /// </summary>
    public static class ValueDb
    {
        public sealed class Entry
        {
            public string Id, IdLower, Key, KeyLower, Area, Group, Status, Path;
            // German research text the title is cut from; the title follows the UI language.
            public string Function;
            public string Title => ShortTitle(L(Function));
            public string Text;
            public readonly List<Bit> Bits = new List<Bit>();
            public string Json;
            public JObject Parse() => JObject.Parse(Json);
        }

        public sealed class Bit
        {
            // The research writes bits computed at run time as text ("5 + team", "0-16"); only plain numbers link to the scan and the code.
            public string Label;
            public int? Number;
            public string Name, Function, Status, Text;
            public string Title { get { string t = ShortTitle(L(Function)); return t.Length > 0 ? t : Name; } }
        }

        public sealed class Hit
        {
            public Entry Entry;
            public Bit Bit;
            public int Score;
        }

        public static string GameLegacy { get; private set; } = "";
        public static string GameEnhanced { get; private set; } = "";
        public static string ResearchOn { get; private set; } = "";
        public static IReadOnlyList<Entry> Entries { get; private set; } = new Entry[0];
        /// <summary>
        /// The research sorts keys into 44 areas (its own short names); the page filters by these
        /// groups instead. Areas not listed fall into "other".
        /// </summary>
        public static readonly string[] GroupOrder = { "rules", "general", "vehicles", "actors", "objects", "zones", "race", "cutscenes", "other" };
        private static readonly Dictionary<string, string> AreaGroups = new Dictionary<string, string>
        {
            { "endcon", "rules" }, { "rule", "rules" }, { "goto", "rules" }, { "mission", "rules" }, { "kill", "rules" }, { "tmD", "rules" }, { "mPRQ", "rules" },
            { "gen", "general" }, { "meta", "general" }, { "shared", "general" }, { "family", "general" }, { "invty", "general" }, { "fsp", "general" },
            { "veh", "vehicles" }, { "vhrls", "vehicles" }, { "fmmcTrain", "vehicles" },
            { "ene", "actors" }, { "unit", "actors" }, { "cover", "actors" },
            { "obj", "objects" }, { "prop", "objects" }, { "dprop", "objects" }, { "dhprop", "objects" }, { "door", "objects" }, { "interactables", "objects" },
            { "weap", "objects" }, { "PwrUp", "objects" }, { "WpnDm", "objects" }, { "portl", "objects" }, { "ptemp", "objects" },
            { "zone", "zones" }, { "otzone", "zones" }, { "ddblip", "zones" },
            { "race", "race" }, { "usj", "race" },
            { "cuts", "cutscenes" }, { "ddtrig", "cutscenes" }, { "mocap", "cutscenes" },
        };

        public static string GroupOf(string area) => area != null && AreaGroups.TryGetValue(area, out var g) ? g : "other";

        /// <summary>The research's own areas by entry count, largest first.</summary>
        public static IReadOnlyList<(string Area, int Count)> Areas { get; private set; } = new (string, int)[0];

        /// <summary>Entry count per group, in <see cref="GroupOrder"/>.</summary>
        public static IReadOnlyList<(string Group, int Count)> Groups { get; private set; } = new (string, int)[0];

        private static readonly Dictionary<string, Entry> ById = new Dictionary<string, Entry>(StringComparer.Ordinal);
        private static readonly Dictionary<string, Entry> ByKey = new Dictionary<string, Entry>(StringComparer.Ordinal);
        private static readonly object Gate = new object();
        private static Task<bool> _loading;

        /// <summary>Loads once on a worker thread; later calls get the same task.</summary>
        public static Task<bool> LoadAsync()
        {
            lock (Gate)
                return _loading ??= Task.Run(Load);
        }

        private static bool Load()
        {
            try
            {
                var asm = Assembly.GetExecutingAssembly();
                string name = asm.GetManifestResourceNames().FirstOrDefault(n => n.EndsWith("OfflineData.valuedb.json.gz", StringComparison.OrdinalIgnoreCase));
                if (name == null)
                {
                    Log.Warn("value db: resource missing", source: "valuedb");
                    return false;
                }
                var list = new List<Entry>();
                using (var stream = asm.GetManifestResourceStream(name))
                using (var gz = new GZipStream(stream, CompressionMode.Decompress))
                using (var text = new StreamReader(gz, Encoding.UTF8))
                using (var reader = new JsonTextReader(text))
                {
                    while (reader.Read())
                    {
                        if (reader.TokenType != JsonToken.PropertyName || reader.Depth != 1)
                            continue;
                        string prop = (string)reader.Value;
                        if (!reader.Read())
                            break;
                        if (prop == "game" && reader.TokenType == JsonToken.StartObject)
                        {
                            var game = JObject.Load(reader);
                            GameLegacy = (string)game["legacy"] ?? "";
                            GameEnhanced = (string)game["enhanced"] ?? "";
                        }
                        else if (prop == "en" && reader.TokenType == JsonToken.StartObject)
                        {
                            // Written before "entries", so Make can index the English texts for the search.
                            foreach (var p in JObject.Load(reader).Properties())
                                English[p.Name] = (string)p.Value;
                        }
                        else if (prop == "research_on")
                            ResearchOn = reader.Value as string ?? "";
                        else if (prop == "entries" && reader.TokenType == JsonToken.StartArray)
                        {
                            while (reader.Read() && reader.TokenType == JsonToken.StartObject)
                                list.Add(Make(JObject.Load(reader)));
                        }
                        else
                            reader.Skip();
                    }
                }
                foreach (var e in list)
                {
                    ById[e.Id] = e;
                    // A key that several areas share ("type", "loc") does not name one entry.
                    if (ByKey.ContainsKey(e.Key))
                        ByKey[e.Key] = null;
                    else
                        ByKey[e.Key] = e;
                }
                Areas = list.GroupBy(e => e.Area).Select(g => (g.Key, g.Count())).OrderByDescending(a => a.Item2).ThenBy(a => a.Key, StringComparer.Ordinal).ToList();
                Groups = GroupOrder.Select(g => (g, list.Count(e => e.Group == g))).ToList();
                Entries = list;
                return true;
            }
            catch (Exception ex)
            {
                Log.Error("value db: load failed", ex, source: "valuedb");
                return false;
            }
        }

        private static Entry Make(JObject j)
        {
            var r = j["research"] as JObject;
            var xen = j["xenvious"] as JObject;
            // Parts the page does not show: the research's own review log and its old code
            // references (the current code state is the "xenvious" block), the per-line uses of
            // each bit, and all but a few controller lines per script.
            if (r != null)
            {
                r.Remove("pruefung_p5");
                r.Remove("xenvious_auto");
                r.Remove("abschnitte");
                if (r["nutzung"] is JObject use)
                    foreach (var p in use.Properties())
                        if (p.Value is JObject u && u["refs"] is JArray refs)
                            while (refs.Count > 3)
                                refs.RemoveAt(refs.Count - 1);
                if (r["bits"] is JArray rbits)
                    foreach (var b in rbits.OfType<JObject>())
                        b.Remove("nutzung");
            }

            var e = new Entry
            {
                Id = (string)j["id"] ?? "",
                Key = (string)j["key"] ?? "",
                Area = (string)j["area"] ?? "",
                Group = GroupOf((string)j["area"]),
                Status = (string)xen?["status"] ?? "miss",
            };
            e.KeyLower = e.Key.ToLowerInvariant();
            e.IdLower = e.Id.ToLowerInvariant();
            e.Function = (string)r?["funktion"];
            e.Path = (string)r?["json_pfad"] ?? Paths(j).FirstOrDefault() ?? "";

            var text = new StringBuilder();
            void Add(JToken t)
            {
                if (t == null || t.Type == JTokenType.Null)
                    return;
                if (t is JArray a)
                    foreach (var x in a)
                        Add(x);
                else if (t.Type == JTokenType.String || t.Type == JTokenType.Integer)
                {
                    text.Append(' ').Append((string)t);
                    // English is searchable too, whatever the UI language.
                    if (t.Type == JTokenType.String && English.TryGetValue(Hash((string)t), out var en))
                        text.Append(' ').Append(en);
                }
            }
            Add(e.Id);
            Add(r?["json_pfad"]);
            Add(r?["funktion"]);
            Add(r?["struct_feld"]);
            Add(r?["global"]);
            Add(r?["typ_detail"]);
            Add(r?["controller_hinweis"]);
            Add(r?["offene_fragen"]);
            foreach (var v in (r?["enum_werte"] as JArray)?.OfType<JObject>() ?? Enumerable.Empty<JObject>())
            {
                Add(v["name"]);
                Add(v["bedeutung"]);
            }
            foreach (var p in Paths(j))
                Add(p);
            Add(xen?["offsets"]);
            e.Text = text.ToString().ToLowerInvariant();

            var bitMap = xen?["bits"] as JObject;
            foreach (var b in (r?["bits"] as JArray)?.OfType<JObject>() ?? Enumerable.Empty<JObject>())
            {
                var bit = new Bit { Label = Str(b["bit"]) };
                if (b["bit"]?.Type == JTokenType.Integer)
                    bit.Number = (int)b["bit"];
                bit.Name = string.Join(", ", ConstantNames(b));
                string fx = (string)b["funktion"] ?? "";
                bit.Function = fx;
                bit.Status = BitStatus(e.Status, bitMap, bit.Number);
                bit.Text = string.Join(" ", bit.Name, fx, English.TryGetValue(Hash(fx), out var fxEn) ? fxEn : "", (string)b["xenvious"], Str(b["abhaengig_von"]), Str(b["beeinflusst"])).ToLowerInvariant();
                e.Bits.Add(bit);
            }
            e.Json = j.ToString(Formatting.None);
            return e;
        }

        /// <summary>
        /// The 2022 constant names of a bit. The research writes them as objects
        /// ({konstante, menu_label, ref}); a plain string is taken as the name.
        /// </summary>
        public static IEnumerable<string> ConstantNames(JObject bit)
        {
            foreach (var x in (bit["konstante_2022"] as JArray) ?? new JArray())
            {
                string name = x is JObject o ? (string)o["konstante"] : x.Type == JTokenType.String ? (string)x : null;
                if (!string.IsNullOrEmpty(name))
                    yield return name;
            }
        }

        /// <summary>
        /// One edition of an entry's scan facts, or null. The file writes a missing edition as
        /// JSON null, and indexing that JValue throws instead of giving null.
        /// </summary>
        public static JObject Edition(JToken facts, string edition) => (facts as JObject)?[edition] as JObject;

        /// <summary>A value or list as text, numbers in invariant culture (the UI runs in de-DE).</summary>
        public static string Str(JToken t)
        {
            if (t is JArray a)
                return string.Join(", ", a.Select(Str).Where(x => x.Length > 0));
            if (t is JValue v && v.Value != null)
                return Convert.ToString(v.Value, CultureInfo.InvariantCulture);
            return "";
        }

        /// <summary>
        /// Xenvious state of one bit. The status tool lists the bits the game reads and the bits a
        /// control touches; a bit in neither is not used. Without such a list the key's state counts.
        /// </summary>
        public static string BitStatus(string entryStatus, JObject bitMap, int? bit)
        {
            if (bitMap == null || bitMap.Count == 0 || bit == null)
                return entryStatus;
            return (string)bitMap[bit.Value.ToString(CultureInfo.InvariantCulture)] ?? "na";
        }

        /// <summary>Scanned paths of both editions, Enhanced first, without repeats.</summary>
        public static IEnumerable<string> Paths(JObject j)
        {
            var seen = new HashSet<string>();
            foreach (var edition in new[] { "enhanced", "legacy" })
                foreach (var p in (Edition(j["facts"], edition)?["paths"] as JArray)?.Select(x => (string)x) ?? Enumerable.Empty<string>())
                    if (p != null && seen.Add(p))
                        yield return p;
        }

        /// <summary>
        /// The research starts each text with a short name ("HUD ausblenden (2022 HIDE_HUD): ...");
        /// that part is the title.
        /// </summary>
        /// <summary>English research texts by <see cref="Hash"/> of the German text (tools/valuedb/en.json).</summary>
        private static readonly Dictionary<string, string> English = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>First 16 hex digits of the SHA-1 of the UTF-8 text, as tools/valuedb/translate.py writes them.</summary>
        public static string Hash(string text)
        {
            using (var sha = System.Security.Cryptography.SHA1.Create())
            {
                var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(text ?? ""));
                var sb = new StringBuilder(16);
                for (int i = 0; i < 8; i++)
                    sb.Append(bytes[i].ToString("x2", CultureInfo.InvariantCulture));
                return sb.ToString();
            }
        }

        /// <summary>
        /// A research text in the UI language: the research is German; every other language gets
        /// the English translation, or the German text while it has none.
        /// </summary>
        public static string L(string german)
        {
            if (string.IsNullOrEmpty(german) || English.Count == 0)
                return german ?? "";
            if (Translation._Language.GetCode(MainWindow.Instance?.Translation) == "de")
                return german;
            return English.TryGetValue(Hash(german), out var en) ? en : german;
        }

        public static string ShortTitle(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return "";
            text = text.Trim();
            int cut = text.Length;
            foreach (var stop in new[] { ". ", ": ", " (", "; ", " – ", " - " })
            {
                int i = text.IndexOf(stop, StringComparison.Ordinal);
                if (i > 0 && i < cut)
                    cut = i;
            }
            // "2022 CREATE_PLAYER_NUM: ..." would leave just "2022".
            if (cut < 6)
                cut = text.Length;
            text = text.Substring(0, cut).TrimEnd('.', ':');
            return text.Length > 90 ? text.Substring(0, 88) + "…" : text;
        }

        /// <summary>
        /// The entry a research link names: "endcon.irbs#4" (with bit), "veh.cdVnopr", or a bare key.
        /// </summary>
        public static Entry Resolve(string link, out int? bit)
        {
            bit = null;
            if (string.IsNullOrEmpty(link))
                return null;
            string id = link;
            int hash = link.IndexOf('#');
            if (hash >= 0)
            {
                id = link.Substring(0, hash);
                if (int.TryParse(link.Substring(hash + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int b))
                    bit = b;
            }
            if (ById.TryGetValue(id, out var e))
                return e;
            if (ById.TryGetValue("scan." + id, out e))
                return e;
            int dot = id.LastIndexOf('.');
            string key = dot >= 0 ? id.Substring(dot + 1) : id;
            return ByKey.TryGetValue(key, out e) ? e : null;
        }

        public static Entry Get(string id) => id != null && ById.TryGetValue(id, out var e) ? e : null;

        /// <summary>
        /// Keys whose text holds the query, and with a query also single researched bits. Exact key
        /// names come first, then keys starting with the query, then the rest, then bits.
        /// </summary>
        public static List<Hit> Search(string query, string group, string area, string status, int max, out int total)
        {
            string q = (query ?? "").Trim().ToLowerInvariant();
            var hits = new List<Hit>();
            foreach (var e in Entries)
            {
                if (group != null && e.Group != group || area != null && e.Area != area)
                    continue;
                if ((q.Length == 0 || e.Text.Contains(q) || e.KeyLower.Contains(q)) && (status == null || e.Status == status))
                {
                    int score = q.Length == 0 ? 2 : e.KeyLower == q || e.IdLower == q ? 0 : e.KeyLower.StartsWith(q, StringComparison.Ordinal) ? 1 : 2;
                    hits.Add(new Hit { Entry = e, Score = score });
                }
                if (q.Length == 0)
                    continue;
                foreach (var b in e.Bits)
                    if (b.Text.Contains(q) && (status == null || b.Status == status))
                        hits.Add(new Hit { Entry = e, Bit = b, Score = 3 });
            }
            total = hits.Count;
            return hits.OrderBy(h => h.Score).Take(max).ToList();
        }
    }
}
