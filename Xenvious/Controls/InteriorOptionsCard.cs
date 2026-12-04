using System.Collections.Generic;

namespace Xenvious
{
    /// <summary>
    /// Mission IPL page: the interior and map bitsets (intop, intop2, intop3, iplop, iplop2) and the
    /// restricted areas (disar) by name. Job-wide, so one entry. Names and controllers are from the
    /// JSON key docs (gen.intop*, gen.iplop*, gen.disar); the IPL panels above stay as they are.
    /// </summary>
    public class InteriorOptionsCard : TableOptionsCard
    {
        protected override long Next => 1;
        protected override long CountGlobal => 0;
        protected override bool HasEntry(int i) => i == 0 && GTA.Offsets.Editor.intop != 0;

        private static long I1 => GTA.Offsets.Editor.intop;
        private static long I2 => GTA.Offsets.Editor.intop2;
        private static long I3 => GTA.Offsets.Editor.intop3;
        private static long P1 => GTA.Offsets.Editor.iplop;
        private static long P2 => GTA.Offsets.Editor.iplop2;
        private static long Dis => GTA.Offsets.Editor.disar;

        protected override IEnumerable<Entry> Table() => new[]
        {
            G("io_g_doomsday", "Doomsday and IAA", OptionIcons.Building),
            B(() => I1, 7, "io_i1_7", "Submarine"),
            B(() => I1, 12, "io_i1_12", "Missile silo 2"),
            B(() => I1, 13, "io_i1_13", "Silo 3 / lab"),
            B(() => I1, 15, "io_i1_15", "Silo tunnel"),
            B(() => I1, 16, "io_i1_16", "Silo loop"),
            B(() => I1, 17, "io_i1_17", "Silo entrance"),
            B(() => I1, 18, "io_i1_18", "Silo base"),
            B(() => I1, 19, "io_i1_19", "Avenger interior"),
            B(() => I2, 5, "io_i2_5", "Doomsday tunnel: entrance"),
            B(() => I2, 6, "io_i2_6", "Doomsday tunnel: straight"),
            B(() => I2, 7, "io_i2_7", "Doomsday tunnel: slope to flat"),
            B(() => I2, 8, "io_i2_8", "Doomsday tunnel: flat to slope"),
            B(() => I2, 9, "io_i2_9", "Doomsday tunnel: 30° right"),
            B(() => I2, 10, "io_i2_10", "Doomsday tunnel: 30° left"),
            B(() => P1, 13, "io_p1_13", "Silo entrance closed"),

            G("io_g_business", "Businesses and properties", OptionIcons.Building),
            B(() => I1, 20, "io_i1_20", "Hangar"),
            B(() => I1, 21, "io_i1_21", "Import/export warehouse"),
            B(() => I1, 22, "io_i1_22", "Underground facility"),
            B(() => I1, 23, "io_i1_23", "Special cargo warehouse, small"),
            B(() => I1, 24, "io_i1_24", "Special cargo warehouse, medium"),
            B(() => I1, 25, "io_i1_25", "Special cargo warehouse, large"),
            B(() => I1, 26, "io_i1_26", "Stilt apartment"),
            B(() => I1, 27, "io_i1_27", "High-end apartment"),
            B(() => I1, 28, "io_i1_28", "Mid-range apartment"),
            B(() => I1, 29, "io_i1_29", "Low-end apartment"),
            B(() => I2, 0, "io_i2_0", "FIB lobby"),
            B(() => I2, 1, "io_i2_1", "High-end garage"),
            B(() => I2, 2, "io_i2_2", "Medium garage"),
            B(() => I2, 3, "io_i2_3", "Small garage"),
            B(() => I2, 13, "io_i2_13", "Weed farm"),
            B(() => I2, 14, "io_i2_14", "Cocaine factory"),
            B(() => I2, 15, "io_i2_15", "Meth lab"),
            When(V3(B(() => I3, 13, "io_i3_13", "Weed farm empty")), i => Bit(I2, 0, 13)),
            V3(B(() => I3, 14, "io_i3_14", "Cocaine factory empty")),
            V3(B(() => I3, 15, "io_i3_15", "Other weed farm")),
            V3(B(() => I3, 3, "io_i3_3", "Nightclub basement")),
            V3(B(() => I3, 4, "io_i3_4", "Own Mobile Operations Center")),
            V3(B(() => I3, 5, "io_i3_5", "Meth lab Murrieta")),
            V3(B(() => I3, 6, "io_i3_6", "Meth lab East Vinewood")),
            V3(B(() => I3, 7, "io_i3_7", "Meth lab Senora 1")),
            V3(B(() => I3, 8, "io_i3_8", "Meth lab Senora 2")),
            V3(B(() => I3, 9, "io_i3_9", "Tuner car meet")),
            V3(B(() => I3, 10, "io_i3_10", "Tuner mod garage")),
            V3(B(() => I3, 11, "io_i3_11", "Recording studio")),
            V3(B(() => I3, 16, "io_i3_16", "Recording studio: short trip set")),
            V3(B(() => I3, 12, "io_i3_12", "Music locker")),
            V3(B(() => I3, 17, "io_i3_17", "Music locker: music")),
            V3(B(() => I3, 18, "io_i3_18", "Music locker: DJ set")),
            V3(B(() => I3, 19, "io_i3_19", "Music locker: no spotlights")),
            V3(B(() => I3, 20, "io_i3_20", "Office auto shop")),
            V3(B(() => I3, 21, "io_i3_21", "New high-end garage")),
            V3(B(() => I3, 22, "io_i3_22", "Motel")),
            V3(B(() => I3, 23, "io_i3_23", "Arena War garage")),
            V3(B(() => I3, 24, "io_i3_24", "Custom high-end apartment")),
            V3(B(() => I3, 25, "io_i3_25", "Pharma office")),
            V3(B(() => I3, 26, "io_i3_26", "Autocare warehouse")),

            G("io_g_casino", "Casino", OptionIcons.Casino),
            B(() => I2, 16, "io_i2_16", "Casino main floor"),
            B(() => I2, 17, "io_i2_17", "Casino car park"),
            B(() => I2, 18, "io_i2_18", "Casino penthouse"),
            Jump("io_cas_jump", "Mission › General: penthouse colours and arcade", () => MainWindow.Instance?.OpenJobOptions("jo_g_casino"), i => Bit(I2, 0, 18)),
            B(() => I2, 19, "io_i2_19", "Casino garage"),
            B(() => I2, 20, "io_i2_20", "Casino heist main area"),
            B(() => I2, 21, "io_i2_21", "Arcade"),
            B(() => I2, 22, "io_i2_22", "Heist planning room"),
            B(() => I2, 23, "io_i2_23", "Casino tunnel"),
            B(() => I2, 25, "io_i2_25", "Casino back area"),
            B(() => I2, 31, "io_i2_31", "Laundry damage (with the back area)"),
            B(() => I2, 26, "io_i2_26", "Hotel floor"),
            B(() => I2, 27, "io_i2_27", "Loading bay"),
            B(() => I2, 28, "io_i2_28", "Vault"),
            B(() => I2, 29, "io_i2_29", "Utility lift"),
            B(() => I2, 30, "io_i2_30", "Lift shaft"),
            // Only with the casino tunnel or back area, and only the classic controller has it (func_18078).
            When(V1(B(() => I3, 0, "io_i3_0", "Hide the collapsed casino tunnel")), i => Bit(I2, 0, 23) || Bit(I2, 0, 25)),
            V1(B(() => I3, 1, "io_i3_1", "Lock the outer mantrap doors")),
            V1(B(() => I3, 2, "io_i3_2", "Lock the inner mantrap doors")),
            B(() => P1, 15, "io_p1_15", "Broken air conditioning"),
            B(() => P1, 16, "io_p1_16", "Bar chairs"),
            B(() => P1, 17, "io_p1_17", "Vault dressing"),
            B(() => P1, 18, "io_p1_18", "Remove the outside cameras"),

            G("io_g_map", "Map", OptionIcons.Map),
            B(() => P1, 3, "io_p1_3", "Fort Zancudo gates"),
            B(() => P1, 4, "io_p1_4", "Yacht Chumash (heist yacht)"),
            B(() => P1, 7, "io_p1_7", "Open grave"),
            B(() => P1, 10, "io_p1_10", "Chicken factory on mission"),
            B(() => P1, 11, "io_p1_11", "Yacht Aquaris"),
            B(() => P1, 20, "io_p1_20", "Bunker doors"),
            V3(B(() => P1, 21, "io_p1_21", "Devin's hangar door")),
            V3(B(() => P1, 22, "io_p1_22", "Lost MC clubhouse")),
            V3(B(() => P1, 23, "io_p1_23", "Train crash")),
            B(() => P1, 24, "io_p1_24", "North Yankton"),
            V3(B(() => P1, 25, "io_p1_25", "New aircraft carrier")),
            V3(B(() => P1, 26, "io_p1_26", "Carrier ladders")),
            V3(B(() => P1, 27, "io_p1_27", "Hangar 2/3 doors open")),
            V3(B(() => P1, 28, "io_p1_28", "Hangar 1/2 spawn area open")),
            V3(B(() => P1, 29, "io_p1_29", "Cargo ship")),
            V3(B(() => P1, 30, "io_p1_30", "Cargo ship overlay")),
            B(() => P1, 31, "io_p1_31", "Airstrip / finale ground"),
            V3(B(() => P2, 0, "io_p2_0", "Finale ground")),
            B(() => P2, 1, "io_p2_1", "Mansion CS1 construction"),
            B(() => P2, 2, "io_p2_2", "Mansion CH2 construction"),
            B(() => P2, 3, "io_p2_3", "Mansion original state and gym"),
            V3(B(() => P2, 14, "io_p2_14", "Mansion CH1")),
            V3(B(() => P2, 4, "io_p2_4", "Mansion CH1 interior")),
            V3(B(() => P2, 12, "io_p2_12", "Mansion CH2 interior")),
            V3(B(() => P2, 5, "io_p2_5", "Mansion shutters, all")),
            V3(B(() => P2, 29, "io_p2_29", "Mansion payphones")),
            V3(B(() => P2, 7, "io_p2_7", "Vault door open")),
            V3(B(() => P2, 15, "io_p2_15", "Remove the 2026 additions exterior")),
            V3(B(() => P2, 19, "io_p2_19", "Exhibit dressing and walls")),
            V3(B(() => P2, 20, "io_p2_20", "Exhibit: no glass pane")),
            V3(B(() => P2, 21, "io_p2_21", "Exhibit can be robbed")),
            V3(B(() => P2, 22, "io_p2_22", "Exhibit background art")),
            V3(B(() => P2, 28, "io_p2_28", "Kortz Center: lower barriers up")),
            V3(B(() => P2, 30, "io_p2_30", "Kortz Center: lower barriers")),

            G("io_g_restricted", "Disable restricted areas", OptionIcons.Forbidden),
            B(() => Dis, 0, "io_d_0", "Golf course"),
            B(() => Dis, 1, "io_d_1", "Airport airside"),
            B(() => Dis, 2, "io_d_2", "Fort Zancudo"),
            B(() => Dis, 3, "io_d_3", "Bolingbroke prison"),
            B(() => Dis, 4, "io_d_4", "Humane Labs"),
            B(() => Dis, 5, "io_d_5", "Military docks"),
            B(() => Dis, 6, "io_d_6", "Movie studio"),
            B(() => Dis, 7, "io_d_7", "Downtown police station"),
        };
    }
}
