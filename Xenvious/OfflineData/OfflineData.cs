using System;
using System.IO;
using System.Linq;
using System.Reflection;

namespace Xenvious
{
    /// <summary>
    /// Provides the runtime data that was previously fetched from the auth server
    /// (offsets and the various detail lists). The data is embedded into the
    /// executable as resources so the application stays a single self-contained EXE
    /// and works completely offline.
    ///
    /// Two kinds of data live here:
    ///
    /// * Game content -- props, vehicles, weapons, actors. The same in both GTA V
    ///   builds, so it is stored once at the root of OfflineData.
    /// * Build-specific data -- race vehicles and prop menu originals. Legacy and Enhanced
    ///   are compiled separately, so these live in a folder per build and are selected by
    ///   <see cref="GameVariant"/>. offsets.ini and scrpatches.json are compiled in as code
    ///   instead (<see cref="BuildData"/>).
    ///
    /// Build-specific data is never substituted across builds. Loading Legacy
    /// offsets into an Enhanced process would resolve to unrelated memory and
    /// corrupt whatever happens to sit there, so a missing resource throws.
    /// </summary>
    public static class OfflineData
    {
        private static string LoadResource(string suffix)
        {
            Assembly asm = Assembly.GetExecutingAssembly();

            // Embedded resource names mirror the folder layout, e.g.
            // "Xenvious.OfflineData.legacy.offsets.ini". Match by suffix so the
            // code is resilient to namespace/folder changes above OfflineData.
            string resourceName = asm.GetManifestResourceNames()
                .FirstOrDefault(n => n.EndsWith(suffix, StringComparison.OrdinalIgnoreCase));

            if (resourceName == null)
                throw new FileNotFoundException("Embedded offline data resource not found: " + suffix);

            using (Stream stream = asm.GetManifestResourceStream(resourceName))
            using (StreamReader reader = new StreamReader(stream))
                return reader.ReadToEnd();
        }

        /// <summary>Content shared by both builds.</summary>
        private static string LoadShared(string fileName) =>
            LoadResource("OfflineData." + fileName);

        /// <summary>
        /// Data for one build. The folder name is part of the resource name, so
        /// "OfflineData.legacy.offsets.ini" and "OfflineData.enhanced.offsets.ini"
        /// are distinct suffixes and neither can satisfy a request for the other.
        /// </summary>
        private static string LoadForEdition(GameEdition edition, string fileName) =>
            LoadResource("OfflineData." + GameVariant.DataFolder(edition) + "." + fileName);

        private static string LoadCurrent(string fileName) =>
            LoadForEdition(GameVariant.Current, fileName);

        /// <summary>The Race Creator's vehicles per class (JSON array), in the script's bit order.</summary>
        public static string RaceVehicles => LoadCurrent("race_vehicles.json");

        /// <summary>Prop detail list (JSON array).</summary>
        public static string Props => LoadShared("props.json");

        /// <summary>Vehicle detail list (JSON array).</summary>
        public static string Vehicles => LoadShared("vehicles.json");

        /// <summary>Weapon detail list (JSON array).</summary>
        public static string Weapons => LoadShared("weapons.json");

        /// <summary>Weapon components per weapon and their names (JSON), from the game's weapon metas
        /// (ysc-global-updater tools/gamedata/weapon_components.py).</summary>
        public static string WeaponComponents => LoadShared("weapon_components.json");

        /// <summary>The Mission Creator's titles and help texts of the rule options (PMCT_*, PMCH_*)
        /// in six languages, read from the game's text files (RuleOptions).</summary>
        public static string RuleOptionTexts => LoadShared("rule_option_texts.json");

        /// <summary>Actor detail list (JSON array).</summary>
        public static string Actors => LoadShared("actors.json");

        /// <summary>Built-in advanced placement presets (JSON array).</summary>
        public static string PlacementPresets => LoadShared("placement_presets.json");

        /// <summary>Each vehicle model's colour combinations, [primary, secondary] per combination (JSON), from the
        /// game's carvariations (ysc-global-updater tools/gamedata/vehicle_colours.py).</summary>
        public static string VehicleColours => LoadShared("vehicle_colours.json");

        /// <summary>Names of the job option bits per menubs field (JSON), from Rockstar's constants.</summary>
        public static string MenuBits => LoadShared("menubits.json");

        /// <summary>
        /// Key names of job files, one per line (the creators' DATADICT keys and the keys of real
        /// job files). The game keeps only their hashes; JobDatafile names keys from this list.
        /// </summary>
        public static string JobKeys => LoadShared("jobkeys.txt");

        /// <summary>
        /// Names of the game's scripts, one per line (the .ysc files of Enhanced). Enhanced threads
        /// keep only the hash of their name; the Global Editor names running scripts from this list.
        /// </summary>
        public static string ScriptNames => LoadShared("script_names.txt");

        /// <summary>
        /// The game's default objective texts (label -> language -> text), taken from the labels
        /// the Mission Controller shows when a rule has no own text (global.gxt2 of the game).
        /// </summary>
        public static string ObjectiveTexts => LoadShared("objective_texts.json");

        /// <summary>Original models of the creators' prop-menu slots (JSON), from tools/mprops_originals.py.</summary>
        public static string ModdedPropOriginals => LoadCurrent("mprops.json");
    }
}
