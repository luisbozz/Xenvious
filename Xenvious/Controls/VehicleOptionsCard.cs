using System.Collections.Generic;
using System.Linq;

namespace Xenvious
{
    /// <summary>
    /// Vehicles page: the vehicle bitsets' further options (vbs2-vbs12, drbs) and fields that had
    /// an offset but no editor (colours, blip, Mission Flags). Look, locks and doors extend the
    /// page's own cards; the other topics are cards of their own. Bits and controllers are from
    /// the JSON key docs (veh.* entries); bits the page already shows are not repeated here.
    /// </summary>
    public class VehicleOptionsCard : TableOptionsCard
    {
        protected override long Next => GTA.Offsets.Editor.Vehicle.NEXT;
        protected override long CountGlobal => GTA.Offsets.Editor.Vehicle.number;

        private static long V2 => GTA.Offsets.Editor.Vehicle.vbs2;
        private static long V3b => GTA.Offsets.Editor.Vehicle.vbs3;
        private static long V5 => GTA.Offsets.Editor.Vehicle.vbs5;
        private static long V6 => GTA.Offsets.Editor.Vehicle.vbs6;
        private static long V7 => GTA.Offsets.Editor.Vehicle.vbs7;
        private static long V8 => GTA.Offsets.Editor.Vehicle.vbs8;
        private static long V12 => GTA.Offsets.Editor.Vehicle.vbs12;
        private static long Dr => GTA.Offsets.Editor.Vehicle.drbs;

        // The primary colour decides whether the colour combination and the interior colour count, the model whether an interior colour exists.
        protected override IEnumerable<long> Watched() => new[] { GTA.Offsets.Editor.Vehicle.col, GTA.Offsets.Editor.Vehicle.model };

        // The only models that get an interior colour: the creator (func_1090, used by func_5205 when it
        // creates the vehicle) and the controllers (func_1994) check this list of lowrider and Benny's models.
        private static readonly HashSet<uint> InteriorModels = new HashSet<uint>(new[]
        {
            "faction2", "buccaneer2", "chino2", "moonbeam2", "primo2", "voodoo", "tenf2", "weevil2", "brioso3", "sentinel4", "sabregt2", "tornado5",
        }.Select(Functions.joaat));

        private bool HasInterior(int i) => InteriorModels.Contains((uint)GetInt(GTA.Offsets.Editor.Vehicle.model, i));
        private bool HasColour(int i) => GetInt(GTA.Offsets.Editor.Vehicle.col, i) != -1;

        // Vehicle extras: the controllers only switch them on for these models (veh.drbs bit 8).
        private static readonly HashSet<uint> ExtraModels = new HashSet<uint>(new[] { "mule", "benson", "dune" }.Select(Functions.joaat));
        private bool HasExtras(int i) => ExtraModels.Contains((uint)GetInt(GTA.Offsets.Editor.Vehicle.model, i));

        // The creator sets the colour combination only when it creates the vehicle (func_5205).
        private static void Rebuild() => MainWindow.Instance?.creatorRefresh();

        // Interior colour: SET_VEHICLE_EXTRA_COLOUR_5 takes the same colour numbers as the primary colour.
        // The model's factory colour combinations (carvariations), shown as "n: primary / secondary".
        private static Dictionary<uint, int[][]> _combinations;
        private static Dictionary<uint, int[][]> CombinationTable => _combinations ?? (_combinations =
            Newtonsoft.Json.JsonConvert.DeserializeObject<Dictionary<string, int[][]>>(OfflineData.VehicleColours)
                .ToDictionary(p => Functions.joaat(p.Key), p => p.Value));

        private IEnumerable<(int, string)> Combinations(int i)
        {
            yield return (-1, T("vo_colc_random", "Random"));
            if (!CombinationTable.TryGetValue((uint)GetInt(GTA.Offsets.Editor.Vehicle.model, i), out var combos))
            {
                // A model the game data does not list (mod vehicles): plain numbers.
                for (int n = 0; n < 10; n++)
                    yield return (n, (n + 1).ToString(System.Globalization.CultureInfo.CurrentCulture));
                yield break;
            }
            var names = GTA.Editor.VehicleColors.GroupBy(c => c.id).ToDictionary(g => g.Key, g => g.First().Name);
            string Name(int id) => names.TryGetValue(id, out var n) ? n : id.ToString(System.Globalization.CultureInfo.InvariantCulture);
            for (int n = 0; n < combos.Length; n++)
                yield return (n, (n + 1).ToString(System.Globalization.CultureInfo.CurrentCulture) + ": " + Name(combos[n][0]) + " / " + Name(combos[n][1]));
        }

        private static IEnumerable<(int, string)> NeonColours() => GTA.Editor.VehicleColors.Where(c => c.id >= 0).OrderBy(c => c.id).Select(c => (c.id, c.Name));

        private static IEnumerable<(int, string)> InteriorColours() =>
            new[] { (-1, T("po_default", "Default")) }.Concat(GTA.Editor.VehicleColors.Where(c => c.id >= 0).OrderBy(c => c.id).Select(c => (c.id, c.Name)));

        protected override IEnumerable<Entry> Table() => new[]
        {
            G("vo_g_look", "Look"),
            // The creator only sets it when it creates the vehicle, so a change rebuilds the creator to show it.
            When(After(CD(() => GTA.Offsets.Editor.Vehicle.col3, "vo_col3", "Interior colour", -1, InteriorColours),
                () => MainWindow.Instance?.creatorRefresh()), i => HasInterior(i) && HasColour(i)),
            Note("vo_col3_need", "Interior colour: set a primary colour first (not \"Custom\").", i => HasInterior(i) && !HasColour(i)),
            // Neon colour: SET_VEHICLE_NEON_INDEX_COLOUR takes a vehicle paint colour number too; "Neon Lights" on the page
            // switches it on (-1 = off). No rebuild: neon only lights while the engine runs, so it shows in the test.
            When(CD(() => GTA.Offsets.Editor.Vehicle.ncol, "vo_ncol", "Neon colour", -1, NeonColours, "vo_ncol_help2", "Lights while the engine runs."),
                i => GetInt(GTA.Offsets.Editor.Vehicle.ncol, i) > -1),
            When(After(CI(() => GTA.Offsets.Editor.Vehicle.colc, "vo_colc", "Colour combination", -1, Combinations), Rebuild),
                i => !HasColour(i)),
            When(B(() => Dr, 8, "vo_dr_8", "Vehicle extras (Mule, Benson, Dune)"), HasExtras),
            B(() => Dr, 10, "vo_dr_10", "Drop crate"),
            B(() => Dr, 11, "vo_dr_11", "Metal crate"),
            B(() => Dr, 21, "vo_dr_21", "Opens the boot at a drop-off"),

            G("vo_g_locks", "Locks"),
            B(() => V8, 7, "vo_v8_7", "Locked for everyone"),
            B(() => V8, 9, "vo_v8_9", "Needs to be hotwired"),
            B(() => V8, 10, "vo_v8_10", "Car alarm"),
            B(() => V5, 25, "vo_v5_25", "Notices attempts to enter while locked"),
            B(() => V6, 28, "vo_v6_28", "Cannot exit while moving or in the air"),

            G("vo_g_doors", "Doors"),
            B(() => V5, 14, "vo_v5_14", "Doors open after a delay"),
            B(() => V7, 28, "vo_v7_28", "Keeps its doors open"),
            V3(Flag(() => GTA.Offsets.Editor.mf_veh_drs, "vo_drs", "Doors open on a Mission Flag")),

            G("vo_g_damage", "Damage and health", OptionIcons.Damage),
            B(() => V6, 13, "vo_v6_13", "Bulletproof"),
            B(() => V6, 6, "vo_v6_6", "Players cannot damage it"),
            B(() => V8, 12, "vo_v8_12", "Only players can damage it"),
            B(() => V6, 31, "vo_v6_31", "Invincible while empty"),
            B(() => V6, 2, "vo_v6_2", "Cannot break"),
            B(() => V6, 16, "vo_v6_16", "Explodes on contact"),
            B(() => V6, 1, "vo_v6_1", "Explodes at 0 body health"),
            B(() => V6, 12, "vo_v6_12", "No explosion damage from its driver"),
            B(() => V3b, 28, "vo_v3_28", "Resists explosions (planes, helicopters)"),
            B(() => V3b, 30, "vo_v3_30", "Does not explode from heavy explosion damage"),
            B(() => V3b, 31, "vo_v3_31", "Strong"),
            B(() => V5, 16, "vo_v5_16", "Occupants are explosion-proof"),
            B(() => V7, 2, "vo_v7_2", "Players inside are invincible"),
            B(() => V5, 23, "vo_v5_23", "Puts out fires while above 20 % health"),
            B(() => V5, 15, "vo_v5_15", "Helicopter tail boom cannot break off"),
            B(() => V5, 24, "vo_v5_24", "No helicopter rotor damage"),
            V3(B(() => V12, 8, "vo_v12_8", "Does not explode from body or collision damage")),
            B(() => V7, 5, "vo_v7_5", "Spawns burning"),
            B(() => V7, 6, "vo_v7_6", "Putting the fire out progresses the rule"),
            B(() => V5, 18, "vo_v5_18", "Health scales with the number of players"),
            B(() => V6, 30, "vo_v6_30", "Arcade health bar (body health only)"),

            G("vo_g_weapons", "Weapons", OptionIcons.Weapons),
            B(() => V6, 0, "vo_v6_0", "Vehicle weapons disabled"),
            B(() => V6, 24, "vo_v6_24", "Homing missiles disabled"),
            B(() => V6, 27, "vo_v6_27", "Space rockets disabled"),
            B(() => V5, 12, "vo_v5_12", "Special vehicle weapons disabled"),
            B(() => V6, 3, "vo_v6_3", "Priority target for homing missiles"),
            B(() => V5, 1, "vo_v5_1", "Homing missiles can lock on while empty"),
            B(() => V7, 4, "vo_v7_4", "Vehicle weapons can target objects"),

            G("vo_g_spawn", "Spawn and respawn", OptionIcons.Spawn),
            B(() => V3b, 18, "vo_v3_18", "Starts in the air"),
            B(() => V7, 3, "vo_v7_3", "Spawns in VTOL mode"),
            B(() => V5, 11, "vo_v5_11", "Not put on the ground"),
            B(() => V3b, 29, "vo_v3_29", "Does not clear the area around it"),
            B(() => V7, 19, "vo_v7_19", "Clears a larger area (30 m)"),
            B(() => V8, 13, "vo_v8_13", "Always spawns at its placed position"),
            B(() => V6, 25, "vo_v6_25", "Always respawns at its original position"),
            B(() => V8, 0, "vo_v8_0", "Rights itself when out of sight"),
            B(() => V8, 1, "vo_v8_1", "Ignores the stuck timers"),
            B(() => V7, 29, "vo_v7_29", "Longer stuck timer (25 s)"),
            V3(B(() => V12, 9, "vo_v12_9", "Short stuck timer (1.75 s)")),
            B(() => V8, 5, "vo_v8_5", "Respawns in deathmatches"),
            B(() => V3b, 16, "vo_v3_16", "Not at restart checkpoint 1"),
            B(() => V3b, 17, "vo_v3_17", "Not at restart checkpoint 2"),
            Jump("po_cp_jump", "Rules › Restart checkpoints", () => MainWindow.Instance?.OpenRuleGroup("checkpoints")),

            G("vo_g_handling", "Driving", OptionIcons.Driving),
            B(() => V5, 9, "vo_v5_9", "Always braked"),
            B(() => V5, 3, "vo_v5_3", "Higher jump"),
            B(() => V5, 10, "vo_v5_10", "Normalised ramps"),
            B(() => V3b, 8, "vo_v3_8", "Engine does not misfire"),
            V3(B(() => V12, 21, "vo_v12_21", "Trailer detaches when half under water")),
            B(() => V6, 26, "vo_v6_26", "Player vehicles pass through it"),

            G("vo_g_blip", "Map icon and HUD", OptionIcons.Blip),
            CD(() => GTA.Offsets.Editor.Vehicle.vehbc, "vo_vehbc", "Blip colour", 0, () => BlipColours(false)),
            F(() => GTA.Offsets.Editor.Vehicle.vehbr, "vo_vehbr", "Blip range (m)", 0, "po_range0", "0 = shown at any distance."),
            B(() => V3b, 10, "vo_v3_10", "GPS route to it"),
            B(() => V3b, 11, "vo_v3_11", "GPS ignores the no-GPS flag"),
            B(() => V6, 19, "vo_v6_19", "Blip always on the map"),
            B(() => V6, 18, "vo_v6_18", "Blip range ignored while occupied"),
            B(() => V6, 21, "vo_v6_21", "Flashes while nobody is inside"),
            B(() => V6, 5, "vo_v6_5", "No blip while the player tows a trailer"),
            B(() => V2, 7, "vo_v2_7", "Health bar"),
            B(() => V8, 4, "vo_v8_4", "Health in the gamer tag"),
            B(() => V7, 25, "vo_v7_25", "Hidden from the orbital cannon"),
            B(() => V7, 1, "vo_v7_1", "Can be tagged"),
            When(V3(Flag(() => GTA.Offsets.Editor.mf_veh_hbr, "vo_hbr", "Health bar from a Mission Flag", "po_flag_always", "Always")), i => Bit(V2, i, 7)),

            G("vo_g_flags", "Mission Flags", OptionIcons.Flag),
            V3(Flag(() => GTA.Offsets.Editor.mf_veh_o, "vo_flag_done", "Sets a flag when done")),
            V3(Flag(() => GTA.Offsets.Editor.mf_veh_d, "vo_flag_dead", "Sets a flag when destroyed")),
        };
    }
}
