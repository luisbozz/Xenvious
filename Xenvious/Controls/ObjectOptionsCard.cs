using System.Collections.Generic;

namespace Xenvious
{
    /// <summary>
    /// Objects (Capture page): the object bitset bits4 by name, and the prerequisites an object
    /// sets or waits for. From the JSON key docs (obj.bits4, obj.objHbP, obj.objPrOC, obj.objPrDK).
    /// </summary>
    public class ObjectOptionsCard : TableOptionsCard
    {
        protected override long Next => GTA.Offsets.Editor.Objects.NEXT;
        protected override long CountGlobal => GTA.Offsets.Editor.Objects.number;

        private static long B4 => GTA.Offsets.Editor.Objects.bits4;

        protected override IEnumerable<Entry> Table() => new[]
        {
            G("oo_g_general", "More object options", OptionIcons.More),
            B(() => B4, 1, "oo_b4_1", "Destroyed in one hit"),
            B(() => B4, 0, "oo_b4_0", "Updates linked doors when destroyed"),
            B(() => B4, 8, "oo_b4_8", "Scares nearby peds when used"),
            V1(B(() => B4, 4, "oo_b4_4", "Can be used more than once")),
            V1(B(() => B4, 13, "oo_b4_13", "Disabled during poison gas")),
            B(() => B4, 29, "oo_b4_29", "Plays the radio"),

            G("oo_g_pickup", "Pickup", OptionIcons.Pickup),
            B(() => B4, 24, "oo_b4_24", "Not a portable pickup"),
            B(() => B4, 30, "oo_b4_30", "Never created as a portable pickup"),
            V3(B(() => B4, 25, "oo_b4_25", "Can be picked up for later rules")),
            V3(B(() => B4, 28, "oo_b4_28", "Keeps the strict pickup distance after being dropped")),
            V3(B(() => B4, 18, "oo_b4_18", "No pickup sound")),

            G("oo_g_minigame", "Vault door and minigames", OptionIcons.Vault),
            B(() => B4, 2, "oo_b4_2", "Vault door: laser variant"),
            B(() => B4, 7, "oo_b4_7", "Vault door: skip the outro"),
            V1(B(() => B4, 9, "oo_b4_9", "No minigame camera")),
            V1(B(() => B4, 10, "oo_b4_10", "Other cash grab camera")),

            G("oo_g_blip", "Map icon and marker", OptionIcons.Blip),
            V1(B(() => B4, 3, "oo_b4_3", "Hides the blip while it cannot be used")),
            V1(B(() => B4, 14, "oo_b4_14", "Default blip name")),
            V3(B(() => B4, 23, "oo_b4_23", "Marker above the object")),

            G("oo_g_spawn", "Spawn", OptionIcons.Spawn),
            V1(B(() => B4, 15, "oo_b4_15", "Starts at a random pool position")),
            V1(B(() => B4, 16, "oo_b4_16", "Respawns at a random pool position")),
            V3(B(() => B4, 21, "oo_b4_21", "Blocks spawning if not at a checkpoint")),
            V3(B(() => B4, 31, "oo_b4_31", "Always uses the respawn delay")),
            V3(B(() => B4, 20, "oo_b4_20", "Keeps its rule link")),

            G("vo_g_flags", "Mission Flags", OptionIcons.Flag),
            V3(Flag(() => GTA.Offsets.Editor.mf_obj_hbr, "vo_hbr", "Health bar from a Mission Flag", "po_flag_always", "Always")),
            V3(Flag(() => GTA.Offsets.Editor.mf_obj_o, "vo_flag_done", "Sets a flag when done")),
            V3(Flag(() => GTA.Offsets.Editor.mf_obj_d, "vo_flag_dead", "Sets a flag when destroyed")),
        };
    }
}
