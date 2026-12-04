using System.Collections.Generic;

namespace Xenvious
{
    /// <summary>
    /// Go To locations: the location bitsets lbs, lcbs2 and lcbs4 by name, the blip colour and the
    /// line marker fields. From the JSON key docs (goto.lbs, goto.lcbs2, goto.lcbs4, goto.locbc,
    /// goto.locgc, goto.locti); bits the page already shows are not repeated here.
    /// </summary>
    public class LocationOptionsCard : TableOptionsCard
    {
        protected override long Next => GTA.Offsets.Editor.Locations.NEXT;
        protected override long CountGlobal => GTA.Offsets.Editor.Locations.number;

        private static long L1 => GTA.Offsets.Editor.Locations.lbs;
        private static long L2 => GTA.Offsets.Editor.Locations.lcbs2;
        private static long L4 => GTA.Offsets.Editor.Locations.lcbs4;

        protected override IEnumerable<Entry> Table() => new[]
        {
            G("lo_g_marker", "Map icon and marker", OptionIcons.Marker),
            CD(() => GTA.Offsets.Editor.Locations.locbc, "vo_vehbc", "Blip colour", 0, () => BlipColours(false)),
            B(() => L1, 2, "lo_l1_2", "Hide the marker"),
            B(() => L1, 5, "lo_l1_5", "Hide the capture area on the map"),
            B(() => L1, 7, "lo_l1_7", "Hide the blip while inside"),
            B(() => L2, 27, "lo_l2_27", "Remove the blip while inside"),
            B(() => L2, 17, "lo_l2_17", "Blip only when off the radar"),
            B(() => L2, 6, "lo_l2_6", "Line marker instead of a corona"),
            B(() => L2, 7, "lo_l2_7", "Show the marker to other teams"),
            B(() => L2, 15, "lo_l2_15", "Make the marker more visible"),
            B(() => L2, 21, "lo_l2_21", "Marker does not fade inside"),
            B(() => L2, 25, "lo_l2_25", "Angled checkpoint"),
            B(() => L2, 28, "lo_l2_28", "Shown in blue"),
            B(() => L1, 29, "lo_l1_29", "Standard locate size"),
            When(F(() => GTA.Offsets.Editor.Locations.locgc, "lo_locgc", "Line marker height (m)"), LineMarker),
            When(F(() => GTA.Offsets.Editor.Locations.locti, "lo_locti", "Line marker tilt (°)"), LineMarker),

            G("lo_g_rules", "Counting", OptionIcons.Count),
            B(() => L1, 30, "lo_l1_30", "Counts only on foot"),
            B(() => L2, 20, "lo_l2_20", "Counts only in the corona vehicle"),
            B(() => L2, 13, "lo_l2_13", "Visual only (does not count)"),
            B(() => L1, 9, "lo_l1_9", "Wrong direction fails the objective"),
            B(() => L1, 10, "lo_l1_10", "Wrong direction fails the mission"),
            B(() => L2, 26, "lo_l2_26", "Wrong direction only does not count"),
            B(() => L1, 8, "lo_l1_8", "GPS avoids motorways"),
            B(() => L2, 19, "lo_l2_19", "Alternative capture logic"),

            G("lo_g_crossline", "Cross the line", OptionIcons.Finish),
            B(() => L2, 8, "lo_l2_8", "Only the own team's line"),
            B(() => L2, 14, "lo_l2_14", "Cross line screen effect"),

            G("lo_g_more", "More", OptionIcons.More),
            V3(B(() => L4, 1, "lo_l4_1", "Clean up when the own team is aggro")),
            V3(B(() => L4, 2, "lo_l4_2", "Remember as the team's reference when done")),
        };

        private bool LineMarker(int i) => Bit(L2, i, 6);
    }
}
