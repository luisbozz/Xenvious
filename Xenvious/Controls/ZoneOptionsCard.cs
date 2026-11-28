using System.Collections.Generic;

namespace Xenvious
{
    /// <summary>
    /// Zones page: the zone bitsets znbs, znbs2 and znbs3 by name (options for every zone type),
    /// and fields that had an offset but no editor (activation delay, blip colour and alpha,
    /// linked entity, scaling, goal zone). From the JSON key docs (zone.* entries); type-specific
    /// bits stay with the zone type settings.
    /// </summary>
    public class ZoneOptionsCard : TableOptionsCard
    {
        public ZoneOptionsCard() : base("zo_card", "More zone options") { }

        protected override long Next => GTA.Offsets.Editor.Zones.NEXT;
        protected override long CountGlobal => GTA.Offsets.Editor.Zones.number;

        private static long Z1 => GTA.Offsets.Editor.Zones.znbs;
        private static long Z2 => GTA.Offsets.Editor.Zones.znbs2;
        private static long Z3 => GTA.Offsets.Editor.Zones.znbs3;

        protected override IEnumerable<Entry> Table() => new[]
        {
            G("zo_g_active", "Activation"),
            B(() => Z1, 1, "zo_1_1", "Active from the rule's midpoint"),
            B(() => Z1, 11, "zo_1_11", "Activation timer starts when a player enters"),
            B(() => Z1, 22, "zo_1_22", "Enabled by the zone timer"),
            B(() => Z1, 6, "zo_1_6", "Only while the player carries a pickup"),
            B(() => Z2, 0, "zo_2_0", "Triggers when you are outside of it"),
            B(() => Z2, 3, "zo_2_3", "Only when all players are inside"),
            B(() => Z3, 10, "zo_3_10", "Only while in a vehicle"),
            B(() => Z3, 3, "zo_3_3", "Only above the zone's height"),
            B(() => Z1, 8, "zo_1_8", "Height counts for the area check"),
            V3(B(() => Z2, 23, "zo_2_23", "Only active for the boss")),
            V3(B(() => Z2, 24, "zo_2_24", "Only the boss triggers it")),
            V3(B(() => Z2, 25, "zo_2_25", "The boss does not trigger it")),
            V3(B(() => Z2, 26, "zo_2_26", "Inactive while a hostile ped is inside")),
            V3(B(() => Z3, 29, "zo_3_29", "Not for players in stealth vehicles")),
            I(() => GTA.Offsets.Editor.Zones.zndel, "zo_zndel", "Activation delay (ms, 0 = at once)"),

            G("zo_g_teams", "Teams and players"),
            B(() => Z1, 3, "zo_1_3", "Applies to all teams"),
            B(() => Z1, 0, "zo_1_0", "Does not clear the area"),
            B(() => Z1, 9, "zo_1_9", "Blocks the context and headlight buttons"),
            B(() => Z2, 5, "zo_2_5", "Use as a spawn area"),
            B(() => Z2, 6, "zo_2_6", "Spawn area only while triggered"),
            B(() => Z2, 18, "zo_2_18", "Counts the same interior as inside"),
            V3(B(() => Z2, 29, "zo_2_29", "Attached or carried entities do not count")),
            V3(B(() => Z3, 12, "zo_3_12", "No ladders")),
            V3(B(() => Z3, 13, "zo_3_13", "No jumping")),
            V3(B(() => Z3, 14, "zo_3_14", "No parachute")),
            V3(B(() => Z3, 16, "zo_3_16", "No melee")),

            G("zo_g_show", "Blip and marker"),
            B(() => Z1, 10, "zo_1_10", "Area blip"),
            B(() => Z1, 13, "zo_1_13", "Draw a marker"),
            B(() => Z1, 23, "zo_1_23", "Show the zone timer"),
            B(() => Z2, 8, "zo_2_8", "Long-range blip"),
            B(() => Z2, 17, "zo_2_17", "3D range check for the blip"),
            B(() => Z2, 19, "zo_2_19", "Blip only while triggering"),
            B(() => Z2, 31, "zo_2_31", "Marker as a ground circle"),
            B(() => Z3, 0, "zo_3_0", "Marker only while the zone is active"),
            I(() => GTA.Offsets.Editor.Zones.znebc, "zo_znebc", "Blip colour"),
            I(() => GTA.Offsets.Editor.Zones.zneba, "zo_zneba", "Blip alpha (0-255, default 120)"),

            G("zo_g_link", "Linked entity"),
            I(() => GTA.Offsets.Editor.Zones.zneilnk, "zo_zneilnk", "Type (0 = none, 1 ped, 2 vehicle, 3 object, ...)"),
            I(() => GTA.Offsets.Editor.Zones.znetlnk, "zo_znetlnk", "Index (-1 = none)"),
            B(() => Z1, 31, "zo_1_31", "Follows the linked entity"),
            B(() => Z2, 13, "zo_2_13", "Follows it with an offset"),
            B(() => Z2, 14, "zo_2_14", "Only while the linked object is carried"),
            B(() => Z2, 16, "zo_2_16", "Random offset"),
            B(() => Z1, 12, "zo_1_12", "Removed when the linked entity is gone"),
            B(() => Z1, 14, "zo_1_14", "Removed when the linked entity is not the priority"),
            B(() => Z1, 15, "zo_1_15", "Entering triggers the linked zone"),
            B(() => Z1, 16, "zo_1_16", "Only triggered by another zone"),

            G("zo_g_aggro", "Aggro"),
            B(() => Z1, 24, "zo_1_24", "Entering causes aggro"),
            B(() => Z1, 27, "zo_1_27", "Removed on aggro"),

            G("zo_g_scale", "Scaling"),
            F(() => GTA.Offsets.Editor.Zones.znscra3, "zo_znscra3", "Target size (% of start, 0 = off)"),
            I(() => GTA.Offsets.Editor.Zones.znscra1, "zo_znscra1", "Delay (s)"),
            I(() => GTA.Offsets.Editor.Zones.znscra2, "zo_znscra2", "Duration (s, not 0)"),

            G("zo_g_goal", "Goal zone (type 36)"),
            V1(I(() => GTA.Offsets.Editor.Zones.zngTe, "zo_zngTe", "Team (0-3)")),
            V1(I(() => GTA.Offsets.Editor.Zones.zngPo, "zo_zngPo", "Points per goal")),

            G("zo_g_health", "Health drain"),
            V3(B(() => Z1, 28, "zo_1_28", "Coughing")),
            V3(B(() => Z1, 29, "zo_1_29", "Screen effect")),
        };
    }
}
