using System.Collections.Generic;

namespace Xenvious
{
    /// <summary>
    /// Actors page: the ped bitsets' further options (pbstwo, pbs3-pbs25) by name, plus fields
    /// that had an offset but no editor (blip colour, clean-up range, flags set when done or
    /// killed). From the JSON key docs (ene.* entries); bits the page already shows and bits
    /// whose effect the docs could not pin down are left out.
    /// </summary>
    public class PedOptionsCard : TableOptionsCard
    {
        protected override long Next => GTA.Offsets.Editor.Actor.NEXT;
        protected override long CountGlobal => GTA.Offsets.Editor.Actor.number;

        private static long P2 => GTA.Offsets.Editor.Actor.pbstwo;
        private static long P3 => GTA.Offsets.Editor.Actor.pbs3;
        private static long P4 => GTA.Offsets.Editor.Actor.pbs4;
        private static long P5 => GTA.Offsets.Editor.Actor.pbs5;
        private static long P6 => GTA.Offsets.Editor.Actor.pbs6;
        private static long P7 => GTA.Offsets.Editor.Actor.pbs7;
        private static long P8 => GTA.Offsets.Editor.Actor.pbs8;
        private static long P9 => GTA.Offsets.Editor.Actor.pbs9;
        private static long P11 => GTA.Offsets.Editor.Actor.pbs11;
        private static long P12 => GTA.Offsets.Editor.Actor.pbs12;
        private static long P13 => GTA.Offsets.Editor.Actor.pbs13;
        private static long P14 => GTA.Offsets.Editor.Actor.pbs14;
        private static long P15 => GTA.Offsets.Editor.Actor.pbs15;
        private static long P17 => GTA.Offsets.Editor.Actor.pbs17;
        private static long P21 => GTA.Offsets.Editor.Actor.pbs21;
        private static long P22 => GTA.Offsets.Editor.Actor.pbs22;
        private static long P23 => GTA.Offsets.Editor.Actor.pbs23;
        private static long P25 => GTA.Offsets.Editor.Actor.pbs25;

        // One-hit kill (pbs5 bit 25) decides whether "ends on aggro" counts.
        protected override IEnumerable<long> Watched() => new[] { GTA.Offsets.Editor.Actor.pbs5 };

        protected override IEnumerable<Entry> Table() => new[]
        {
            G("pdo_g_aggro", "Aggro", OptionIcons.Aggro),
            B(() => P2, 0, "pdo_2_0", "NPCs count for aggro"),
            B(() => P2, 1, "pdo_2_1", "A drawn weapon causes aggro"),
            B(() => P2, 31, "pdo_2_31", "Sounds (gunshots in earshot) cause aggro"),
            B(() => P2, 3, "pdo_2_3", "Blocking its parked vehicle causes no aggro"),
            B(() => P2, 29, "pdo_2_29", "Aggro does not fail the mission"),
            B(() => P2, 30, "pdo_2_30", "Tasks start on aggro"),
            B(() => P3, 12, "pdo_3_12", "Aggro on seeing a dead body"),
            B(() => P3, 18, "pdo_3_18", "Gunshot events cause no aggro"),
            B(() => P3, 14, "pdo_3_14", "No combat at the activation range"),
            B(() => P12, 7, "pdo_12_7", "Threat events cause no aggro"),
            B(() => P12, 12, "pdo_12_12", "Aggro on spawn if the alarm went off"),
            B(() => P15, 8, "pdo_15_8", "Aggro only by script events"),
            B(() => P9, 29, "pdo_9_29", "Checks for aggro right after spawning"),
            V3(B(() => P22, 17, "pdo_22_17", "Aggro on spawn")),
            V3(B(() => P25, 22, "pdo_25_22", "Aggro only if the nearest player is armed")),

            G("pdo_g_combat", "Combat", OptionIcons.Combat),
            B(() => P3, 5, "pdo_3_5", "Cancels tasks to fight players"),
            B(() => P3, 6, "pdo_3_6", "Lower fire rate"),
            B(() => P3, 10, "pdo_3_10", "Sprints on aggro"),
            B(() => P3, 31, "pdo_3_31", "No evasive dive"),
            B(() => P4, 17, "pdo_4_17", "Always takes cover"),
            B(() => P12, 0, "pdo_12_0", "Never loses its target"),
            B(() => P12, 8, "pdo_12_8", "Flees when unarmed"),
            B(() => P12, 27, "pdo_12_27", "Ignores the max. number of melee attackers"),
            B(() => P12, 28, "pdo_12_28", "Spawns in cover"),
            B(() => P13, 0, "pdo_13_0", "Does not cower"),
            B(() => P14, 1, "pdo_14_1", "Spawns in action mode with its weapon out"),
            B(() => P14, 14, "pdo_14_14", "Switches to aggressive"),
            B(() => P14, 25, "pdo_14_25", "Line of sight without cover correction"),
            B(() => P21, 24, "pdo_21_24", "Does not use cover"),
            B(() => P21, 26, "pdo_21_26", "No melee takedowns on it"),
            V3(B(() => P22, 15, "pdo_22_15", "Chases its target on foot")),
            V3(B(() => P23, 3, "pdo_23_3", "Long combat range (200 m)")),
            B(() => P6, 15, "pdo_6_15", "Hates all other ped groups"),
            B(() => P6, 20, "pdo_6_20", "Dogfights allowed"),
            B(() => P6, 30, "pdo_6_30", "Never shoots during its go to"),

            G("pdo_g_damage", "Damage and death", OptionIcons.Damage),
            B(() => P3, 29, "pdo_3_29", "Only players can damage it"),
            B(() => P12, 20, "pdo_12_20", "Only players can hurt it (second switch)"),
            B(() => P9, 9, "pdo_9_9", "Players cannot damage it"),
            B(() => P9, 18, "pdo_9_18", "Immune to ragdoll from fire, explosions and collisions"),
            B(() => P4, 18, "pdo_4_18", "No ragdoll"),
            B(() => P12, 29, "pdo_12_29", "No ragdoll from player impacts"),
            B(() => P21, 29, "pdo_21_29", "Blocks ragdoll twice as hard"),
            B(() => P9, 10, "pdo_9_10", "Does not run from fire and explosions"),
            When(B(() => P9, 19, "pdo_9_19", "One-hit kill ends on aggro"), i => Bit(P5, i, 25)),
            B(() => P13, 2, "pdo_13_2", "Dies when its vehicle is destroyed"),
            B(() => P13, 8, "pdo_13_8", "Health not scaled by difficulty"),
            B(() => P3, 11, "pdo_3_11", "Not cleaned up on death"),
            B(() => P3, 13, "pdo_3_13", "Drops its inventory on death"),
            B(() => P15, 31, "pdo_15_31", "Deleted right after death"),
            B(() => P15, 15, "pdo_15_15", "Tries to drop a pickup when hurt"),
            B(() => P15, 16, "pdo_15_16", "Tries to drop a pickup on death"),
            V3(B(() => P25, 6, "pdo_25_6", "Dies at once when a player hits it")),
            V3(B(() => P23, 21, "pdo_23_21", "Loses its hat or glasses when hit")),
            V3(B(() => P23, 26, "pdo_23_26", "Blood effect when hit")),

            G("pdo_g_weapons", "Weapons", OptionIcons.Weapons),
            B(() => P3, 7, "pdo_3_7", "Uses rockets in jets"),
            B(() => P3, 15, "pdo_3_15", "Gun on rule only from the midpoint"),
            B(() => P3, 16, "pdo_3_16", "Gun on rule only on aggro"),
            B(() => P3, 17, "pdo_3_17", "Gun on rule holstered"),
            B(() => P4, 19, "pdo_4_19", "Action mode when armed by gun on rule"),
            B(() => P4, 22, "pdo_4_22", "Dropped weapon does not fire"),
            B(() => P12, 24, "pdo_12_24", "No vehicle weapons"),
            B(() => P12, 26, "pdo_12_26", "Vehicle weapons again when alone in the vehicle"),
            B(() => P8, 27, "pdo_8_27", "No Buzzard rockets"),
            B(() => P11, 19, "pdo_11_19", "Blocks homing lock-on"),
            When(V3(B(() => P22, 29, "pdo_22_29", "Starts unarmed")), i => Bit(P3, i, 17)),

            G("pdo_g_vehicle", "Vehicles", OptionIcons.Vehicle),
            B(() => P4, 5, "pdo_4_5", "Turns the siren on at aggro"),
            B(() => P6, 13, "pdo_6_13", "Stays in the vehicle after a go to entity"),
            B(() => P6, 19, "pdo_6_19", "Does not leave a moving vehicle on its go to"),
            B(() => P7, 28, "pdo_7_28", "Gets out to fight"),
            B(() => P8, 20, "pdo_8_20", "Never leaves its vehicle"),
            B(() => P8, 4, "pdo_8_4", "Combat go to also in a vehicle"),
            B(() => P8, 9, "pdo_8_9", "Boat goes straight to the target"),
            B(() => P8, 16, "pdo_8_16", "Boat driver uses a boat mission"),
            B(() => P8, 17, "pdo_8_17", "Rhino stays in place"),
            B(() => P8, 24, "pdo_8_24", "Helicopter does not avoid things"),
            B(() => P9, 28, "pdo_9_28", "Moves to the turret seat on alert"),
            B(() => P9, 25, "pdo_9_25", "Stays in the vehicle with the leader"),
            B(() => P11, 9, "pdo_11_9", "Does not shuffle into a turret"),
            B(() => P11, 10, "pdo_11_10", "Does not commandeer vehicles"),
            B(() => P12, 3, "pdo_12_3", "Stays in the helicopter while following"),
            B(() => P12, 9, "pdo_12_9", "Gets out at the end of the go to"),
            B(() => P12, 10, "pdo_12_10", "Does not drive into oncoming traffic"),
            B(() => P12, 16, "pdo_12_16", "Stays in the vehicle after the delivery"),
            B(() => P15, 3, "pdo_15_3", "Plough-through driving"),
            B(() => P15, 12, "pdo_15_12", "May take over a dead driver's seat"),

            G("pdo_g_moves", "Behaviour", OptionIcons.Behaviour),
            B(() => P3, 27, "pdo_3_27", "Not a cop"),
            B(() => P3, 28, "pdo_3_28", "Is a cop"),
            B(() => P4, 4, "pdo_4_4", "Stays in its tasks on aggro"),
            B(() => P4, 21, "pdo_4_21", "Looks at the closest player"),
            B(() => P4, 30, "pdo_4_30", "Stops its tasks at the midpoint"),
            B(() => P2, 18, "pdo_2_18", "Pain and fear sounds when cowering"),
            B(() => P6, 9, "pdo_6_9", "Cleaned up at mission end"),
            B(() => P6, 18, "pdo_6_18", "Scared on spawn"),
            B(() => P6, 22, "pdo_6_22", "Tasks also while in a player group"),
            B(() => P7, 29, "pdo_7_29", "Blocks the wanted level around it"),
            B(() => P7, 31, "pdo_7_31", "Loud propeller planes"),
            B(() => P9, 16, "pdo_9_16", "Cleaned up when its secondary task is done"),
            B(() => P9, 17, "pdo_9_17", "Can be tagged"),
            B(() => P11, 11, "pdo_11_11", "Does not speak"),
            B(() => P11, 31, "pdo_11_31", "Drops no snacks"),
            B(() => P15, 7, "pdo_15_7", "Does not climb ladders"),
            B(() => P15, 10, "pdo_15_10", "Greets when joining the group"),
            B(() => P21, 17, "pdo_21_17", "Always uses the respawn delay"),
            B(() => P21, 25, "pdo_21_25", "Starts its tasks at once after respawning"),
            B(() => P21, 27, "pdo_21_27", "Stops speaking on spawn"),
            V3(B(() => P22, 25, "pdo_22_25", "Fades in on spawn")),
            V3(B(() => P17, 20, "pdo_17_20", "Drops no ammo on death")),
            V3(B(() => P17, 21, "pdo_17_21", "Friendly with the cops")),
            V3(B(() => P17, 22, "pdo_17_22", "Its aggro does not set off the CCTV alarm")),
            V3(B(() => P17, 27, "pdo_17_27", "Only spawns by an event")),
            V3(B(() => P25, 0, "pdo_25_0", "Does not climb over obstacles")),
            V3(B(() => P25, 2, "pdo_25_2", "Not a priority target")),

            G("pdo_g_hud", "Map icon and HUD", OptionIcons.Blip),
            B(() => P3, 4, "pdo_3_4", "Vision cone on the blip"),
            B(() => P4, 15, "pdo_4_15", "Solid blip instead of the vehicle blip"),
            B(() => P8, 10, "pdo_8_10", "No overhead icon"),
            B(() => P8, 12, "pdo_8_12", "No capture bar"),
            B(() => P9, 8, "pdo_9_8", "Protect icon above it"),
            B(() => P11, 20, "pdo_11_20", "Blip only in the same interior"),
            B(() => P11, 21, "pdo_11_21", "Hidden from the orbital cannon"),
            B(() => P15, 1, "pdo_15_1", "Normal blip even in a vehicle"),
            B(() => P15, 28, "pdo_15_28", "Uses the creator's blip scale"),
            V3(B(() => P25, 29, "pdo_25_29", "Blip in a vehicle does not flash")),
            CD(() => GTA.Offsets.Editor.Actor.pedbc, "vo_vehbc", "Blip colour", 0, () => BlipColours(true)),
            V3(Flag(() => GTA.Offsets.Editor.mf_ped_hbr, "vo_hbr", "Health bar from a Mission Flag", "po_flag_always", "Always")),

            // Spawn, respawn and clean-up options go into the matching sections of the lifecycle card (MainWindow.ActorLayout.cs).
            G("po_g_appear", "Appears", OptionIcons.Spawn),
            B(() => P6, 16, "vo_v3_16", "Not at restart checkpoint 1"),
            B(() => P6, 17, "vo_v3_17", "Not at restart checkpoint 2"),
            B(() => P11, 7, "pdo_11_7", "Not at restart checkpoint 3"),
            B(() => P11, 8, "pdo_11_8", "Not at restart checkpoint 4"),
            B(() => P12, 19, "pdo_12_19", "Restart checkpoints as random spawn points"),
            B(() => P15, 14, "pdo_15_14", "Blocks spawning if not at a checkpoint"),
            Jump("po_cp_jump", "Rules › Restart checkpoints", () => MainWindow.Instance?.OpenRuleGroup("checkpoints")),

            G("pdo_g_respawn", "Respawn", OptionIcons.Spawn),
            B(() => P2, 2, "pdo_2_2", "Respawns in a new vehicle"),

            G("po_g_cleanup", "Disappears", OptionIcons.Forbidden),
            I(() => GTA.Offsets.Editor.Actor.pdcra, "pdo_pdcra", "Clean-up range (m)", 0, "pdo_pdcra_help", "0 = at once; otherwise only when no player is closer."),

            G("vo_g_flags", "Mission Flags", OptionIcons.Flag),
            V3(Flag(() => GTA.Offsets.Editor.mf_ped_o, "vo_flag_done", "Sets a flag when done")),
            V3(Flag(() => GTA.Offsets.Editor.mf_ped_d, "pdo_flag_dead", "Sets a flag when killed")),
        };
    }
}
