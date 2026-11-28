using System.Collections.Generic;

namespace Xenvious
{
    /// <summary>
    /// Vehicles page: the vehicle bitsets' further options (vbs2-vbs12, drbs) and fields that had
    /// an offset but no editor (colours, blip, mission flags). Bits and controllers are from the
    /// JSON key docs (veh.* entries); bits the page already shows are not repeated here.
    /// </summary>
    public class VehicleOptionsCard : TableOptionsCard
    {
        public VehicleOptionsCard() : base("vo_card", "More vehicle options") { }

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

        protected override IEnumerable<Entry> Table() => new[]
        {
            G("vo_g_damage", "Damage and health"),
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

            G("vo_g_weapons", "Weapons"),
            B(() => V6, 0, "vo_v6_0", "Vehicle weapons disabled"),
            B(() => V6, 24, "vo_v6_24", "Homing missiles disabled"),
            B(() => V6, 27, "vo_v6_27", "Space rockets disabled"),
            B(() => V5, 12, "vo_v5_12", "Special vehicle weapons disabled"),
            B(() => V6, 3, "vo_v6_3", "Priority target for homing missiles"),
            B(() => V5, 1, "vo_v5_1", "Homing missiles can lock on while empty"),
            B(() => V7, 4, "vo_v7_4", "Vehicle weapons can target objects"),

            G("vo_g_doors", "Doors and entry"),
            B(() => V8, 7, "vo_v8_7", "Locked for everyone"),
            B(() => V8, 9, "vo_v8_9", "Needs to be hotwired"),
            B(() => V8, 10, "vo_v8_10", "Car alarm"),
            B(() => V6, 28, "vo_v6_28", "Cannot exit while moving or in the air"),
            B(() => V5, 14, "vo_v5_14", "Doors open after a delay"),
            B(() => V5, 25, "vo_v5_25", "Notices attempts to enter while locked"),
            B(() => V7, 28, "vo_v7_28", "Keeps its doors open"),
            V3(I(() => GTA.Offsets.Editor.mf_veh_drs, "vo_drs", "Doors open at prerequisite (-1 = off)")),

            G("vo_g_spawn", "Spawn and respawn"),
            B(() => V3b, 18, "vo_v3_18", "Starts in the air"),
            B(() => V7, 3, "vo_v7_3", "Spawns in VTOL mode"),
            B(() => V5, 11, "vo_v5_11", "Not put on the ground"),
            B(() => V3b, 29, "vo_v3_29", "Does not clear the area around it"),
            B(() => V7, 19, "vo_v7_19", "Clears a larger area (30 m)"),
            B(() => V8, 13, "vo_v8_13", "Always spawns at its placed position"),
            B(() => V6, 25, "vo_v6_25", "Always respawns at its original position"),
            B(() => V3b, 16, "vo_v3_16", "Does not spawn on checkpoint 1"),
            B(() => V3b, 17, "vo_v3_17", "Does not spawn on checkpoint 2"),
            B(() => V8, 0, "vo_v8_0", "Rights itself when out of sight"),
            B(() => V8, 1, "vo_v8_1", "Ignores the stuck timers"),
            B(() => V7, 29, "vo_v7_29", "Longer stuck timer (25 s)"),
            V3(B(() => V12, 9, "vo_v12_9", "Short stuck timer (1.75 s)")),
            B(() => V8, 5, "vo_v8_5", "Respawns in deathmatches"),

            G("vo_g_handling", "Handling"),
            B(() => V5, 9, "vo_v5_9", "Always braked"),
            B(() => V5, 3, "vo_v5_3", "Higher jump"),
            B(() => V5, 10, "vo_v5_10", "Normalised ramps"),
            B(() => V3b, 8, "vo_v3_8", "Engine does not misfire"),
            V3(B(() => V12, 21, "vo_v12_21", "Trailer detaches when half under water")),
            B(() => V6, 26, "vo_v6_26", "Player vehicles pass through it"),

            G("vo_g_blip", "Blip and HUD"),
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
            I(() => GTA.Offsets.Editor.Vehicle.vehbc, "vo_vehbc", "Blip colour (0 = default, 1-10)"),
            F(() => GTA.Offsets.Editor.Vehicle.vehbr, "vo_vehbr", "Blip range (m, 0 = always)"),
            V3(I(() => GTA.Offsets.Editor.mf_veh_hbr, "vo_hbr", "Health bar from prerequisite (-1 = always)")),

            G("vo_g_flags", "Prerequisites"),
            V3(I(() => GTA.Offsets.Editor.mf_veh_o, "vo_flag_done", "Sets prerequisite when done (-1 = none)")),
            V3(I(() => GTA.Offsets.Editor.mf_veh_d, "vo_flag_dead", "Sets prerequisite when destroyed (-1 = none)")),

            G("vo_g_look", "Look and extras"),
            I(() => GTA.Offsets.Editor.Vehicle.col3, "vo_col3", "Interior colour (-1 = default)"),
            I(() => GTA.Offsets.Editor.Vehicle.colc, "vo_colc", "Colour combination (-1 = off; only with primary colour -1)"),
            I(() => GTA.Offsets.Editor.Vehicle.ncol, "vo_ncol", "Neon colour (-1 = no neon)"),
            B(() => Dr, 8, "vo_dr_8", "Vehicle extras (Mule, Benson, Dune)"),
            B(() => Dr, 10, "vo_dr_10", "Drop crate"),
            B(() => Dr, 11, "vo_dr_11", "Metal crate"),
            B(() => Dr, 21, "vo_dr_21", "Opens the boot at a drop-off"),
        };
    }
}
