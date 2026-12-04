using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Media3D;
using Xenvious.Logging;

namespace Xenvious
{
    public static class GTA
    {
        // The teleport request in the creator's data page (teleport.py in ysc-global-updater):
        // state (1 = move), then x, y, z in one 8 byte slot each.
        private const int TeleportState = 0x3F88, TeleportPos = 0x3F90;

        /// <summary>
        /// Moves the player (or the vehicle the player sits in) and the creator camera.
        ///
        /// Written into the ped's matrices, a position only holds while the creator camera keeps
        /// the ped frozen; in a test the physics put it back. So where the customfuncs payload runs,
        /// the script moves it with SET_ENTITY_COORDS_NO_OFFSET, as YimMenuV2 does, and only
        /// the creator camera is written here.
        /// </summary>
        public static void Teleport(XenVector3 vector3)
        {
            if (MainWindow.m.IsProcOpen)
            {
                UsageStats.Action("teleport.go");
                long addr5 = MainWindow.m.memory(GTA.Offsets.Editor.creator_camptr, GTA.Offsets.Editor.OFFSET_creator_cam_loc).GetAddress();
                MainWindow.m.memory(addr5.ToString("X")).SetFloat(vector3.X);
                MainWindow.m.memory((addr5 + 4).ToString("X")).SetFloat(vector3.Y);
                MainWindow.m.memory((addr5 + 8).ToString("X")).SetFloat(vector3.Z);
                if (RequestScriptTeleport(vector3))
                    return;

                long addr = MainWindow.m.memory(GTA.Offsets.Editor.WORLDversion, GTA.Offsets.Editor.OFFSET_player_loc).GetAddress();
                long addr2 = MainWindow.m.memory(GTA.Offsets.Editor.WORLDversion, GTA.Offsets.Editor.OFFSET_cam_loc).GetAddress();
                long addr3 = MainWindow.m.memory(GTA.Offsets.Editor.WORLDversion, GTA.Offsets.Editor.OFFSET_playerveh_loc).GetAddress();
                long addr4 = MainWindow.m.memory(GTA.Offsets.Editor.WORLDversion, GTA.Offsets.Editor.OFFSET_playervehcam_loc).GetAddress();

                MainWindow.m.memory(addr.ToString("X")).SetFloat(vector3.X);
                MainWindow.m.memory((addr + 4).ToString("X")).SetFloat(vector3.Y);
                MainWindow.m.memory((addr + 8).ToString("X")).SetFloat(vector3.Z);
                MainWindow.m.memory(addr2.ToString("X")).SetFloat(vector3.X);
                MainWindow.m.memory((addr2 + 4).ToString("X")).SetFloat(vector3.Y);
                MainWindow.m.memory((addr2 + 8).ToString("X")).SetFloat(vector3.Z);
                if (IsPlayerInVehicle())
                {
                    MainWindow.m.memory(addr3.ToString("X")).SetFloat(vector3.X);
                    MainWindow.m.memory((addr3 + 4).ToString("X")).SetFloat(vector3.Y);
                    MainWindow.m.memory((addr3 + 8).ToString("X")).SetFloat(vector3.Z);
                    MainWindow.m.memory(addr4.ToString("X")).SetFloat(vector3.X);
                    MainWindow.m.memory((addr4 + 4).ToString("X")).SetFloat(vector3.Y);
                    MainWindow.m.memory((addr4 + 8).ToString("X")).SetFloat(vector3.Z);
                }
            }
        }

        // Hands the move to the payload; false where it does not run (no creator, script
        // features off, script loaded without its extra space or with an earlier session's payload).
        private static bool RequestScriptTeleport(XenVector3 v)
        {
            string script = CurrentCreatorName();
            if (script == "" || !ScriptVars.FeaturesOn || !ScriptSpace.Configured(script))
                return false;
            long page = ScrPatchesRunner.PageReady(script) ? ScriptSpace.Get(script)?.Data ?? 0 : 0;
            if (page == 0)
                return false;
            var pos = new byte[24];
            BitConverter.GetBytes(v.X).CopyTo(pos, 0);
            BitConverter.GetBytes(v.Y).CopyTo(pos, 8);
            BitConverter.GetBytes(v.Z).CopyTo(pos, 16);
            MainWindow.m.memory((page + TeleportPos).ToString("X")).SetBytes(pos);
            MainWindow.m.memory((page + TeleportState).ToString("X")).SetBytes(BitConverter.GetBytes(1L));
            return true;
        }

        public static XenVector3 GetLocation()
        {
            if (MainWindow.m.IsProcOpen)
            {
                long addr = MainWindow.m.memory(GTA.Offsets.Editor.WORLDversion, GTA.Offsets.Editor.OFFSET_player_loc).GetAddress();
                return new XenVector3(
                    MainWindow.m.memory(addr.ToString("X")).Get<float>(),
                    MainWindow.m.memory((addr + 4).ToString("X")).Get<float>(),
                    MainWindow.m.memory((addr + 8).ToString("X")).Get<float>());
            }
            return new XenVector3(0, 0, 0);
        }

        /// <summary>
        /// Whether an AOB pattern is usable for the build that is running.
        ///
        /// Byte patterns locate code, and the two GTA V builds are compiled
        /// separately, so a pattern found for one is meaningless for the other.
        /// Patterns that have not been derived for a build are shipped empty
        /// rather than carried over: an empty pattern is a state that can be
        /// reported, while a wrong one scans, finds nothing, and yields a
        /// pointer computed from address zero that reads unrelated memory.
        /// </summary>
        private static bool HasPattern(string pattern, string name)
        {
            if (!string.IsNullOrWhiteSpace(pattern))
                return true;

            Log.Warn(
                $"No {name} pattern for GTA {GameVariant.DisplayName(GameVariant.Current)}; " +
                "the features that need this pointer stay unavailable.",
                source: "GTA");
            return false;
        }

        /// <summary>
        /// Whether a pattern scan actually found its site.
        ///
        /// A pattern that exists but no longer matches is the dangerous case: the
        /// scan returns 0, and the caller then computes a pointer from address
        /// zero. That yields a plausible-looking but meaningless value instead of
        /// an obvious failure, and every feature downstream reads unrelated
        /// memory. Byte patterns locate machine code, so they break whenever the
        /// game executable is rebuilt -- which is exactly when nobody is looking.
        /// </summary>
        private static bool Found(ulong addy, string name)
        {
            if (addy != ulong.MinValue)
                return true;

            Log.Warn(
                $"{name} did not match GTA {GameVariant.DisplayName(GameVariant.Current)}; " +
                "the pattern needs to be re-derived for this game build.",
                source: "GTA");
            return false;
        }

        public static IntPtr getWorldPointer(byte[] buffer = null)
        {
            if (!HasPattern(GTA.Offsets.Editor.AOB_worldptr, "AOB_worldptr"))
                return IntPtr.Zero;

            ulong addy = ScanModule(GTA.Offsets.Editor.AOB_worldptr, buffer);

            if (!Found(addy, "AOB_worldptr"))
                return IntPtr.Zero;

            return (IntPtr)(MainWindow.m.rip(IntPtr.Add((IntPtr)addy, 3)).ToInt64() - (long)MainWindow.m.getBaseAddress());
        }

        public static IntPtr getGlobalPointer(byte[] buffer = null)
        {
            if (!HasPattern(GTA.Offsets.Editor.AOB_globalptr, "AOB_globalptr"))
                return IntPtr.Zero;

            ulong addy = ScanModule(GTA.Offsets.Editor.AOB_globalptr, buffer);

            if (!Found(addy, "AOB_globalptr"))
                return IntPtr.Zero;

            return (IntPtr)(MainWindow.m.rip(IntPtr.Add((IntPtr)addy, 3)).ToInt64() - (long)MainWindow.m.getBaseAddress());
        }

        public static IntPtr getLocalPointer(byte[] buffer = null)
        {
            if (!HasPattern(GTA.Offsets.Editor.AOB_localptr, "AOB_localptr"))
                return IntPtr.Zero;

            ulong addy = ScanModule(GTA.Offsets.Editor.AOB_localptr, buffer);

            if (!Found(addy, "AOB_localptr"))
                return IntPtr.Zero;

            return (IntPtr)(MainWindow.m.rip(IntPtr.Add((IntPtr)addy, 3)).ToInt64() - (long)MainWindow.m.getBaseAddress());
        }

        public static IntPtr getNEXTCPPointer(byte[] buffer = null)
        {
            if (!HasPattern(GTA.Offsets.Editor.AOB_nextcp_ptr, "AOB_nextcp_ptr"))
                return IntPtr.Zero;

            ulong addy = ScanModule(GTA.Offsets.Editor.AOB_nextcp_ptr, buffer);

            if (!Found(addy, "AOB_nextcp_ptr"))
                return IntPtr.Zero;

            return (IntPtr)(MainWindow.m.rip(IntPtr.Add((IntPtr)addy, 3)).ToInt64() - (long)MainWindow.m.getBaseAddress());
        }

        /// <summary>
        /// Every pointer getter scans through here. See AobCache: a hit is found once per
        /// process, and across starts it comes from the stored cache after its bytes are
        /// checked again. Without a buffer a scan reads the whole module, so this matters
        /// most for the getters that are called repeatedly.
        /// </summary>
        public static ulong ScanModule(string pattern, byte[] buffer)
        {
            ulong hit;
            if (AobCache.TryGet(pattern, out hit))
                return hit;
            hit = buffer == null
                ? MainWindow.m.AOBScanModule2(pattern, MainWindow.m.getMainModule())
                : MainWindow.m.AOBScanModule3(pattern, MainWindow.m.getMainModule(), buffer);
            AobCache.Put(pattern, hit);
            return hit;
        }

        /// <summary>
        /// True when every non-empty pattern can be served from the cache, so attaching
        /// needs no module read at all.
        /// </summary>
        public static bool AllPatternsCached()
        {
            string[] patterns =
            {
                GTA.Offsets.Editor.AOB_worldptr, GTA.Offsets.Editor.AOB_globalptr, GTA.Offsets.Editor.AOB_localptr,
                GTA.Offsets.Editor.AOB_nextcp_ptr, GTA.Offsets.Editor.AOB_session_ptr, GTA.Offsets.Editor.AOB_img_ptr,
                GTA.Offsets.Editor.AOB_cursor_ptr, GTA.Offsets.Editor.AOB_scrProgramptr, GTA.Offsets.Editor.AOB_devptr,
                GTA.Offsets.Editor.AOB_camptr, GTA.Offsets.Editor.AOB_versionptr, GTA.Offsets.Editor.AOB_creator_camptr,
                GTA.Offsets.Editor.AOB_creator_cam_nocollision, GTA.Offsets.Editor.AOB_creator_budget, GTA.Offsets.Editor.AOB_testmode,
                GTA.Offsets.Editor.AOB_packfiles
            };
            ulong ignored;
            return patterns.Where(p => !string.IsNullOrWhiteSpace(p)).All(p => AobCache.TryGet(p, out ignored));
        }

        public static IntPtr getSessionPointer(byte[] buffer = null)
        {
            if (!HasPattern(GTA.Offsets.Editor.AOB_session_ptr, "AOB_session_ptr"))
                return IntPtr.Zero;

            ulong addy = ScanModule(GTA.Offsets.Editor.AOB_session_ptr, buffer);

            if (!Found(addy, "AOB_session_ptr"))
                return IntPtr.Zero;

            return (IntPtr)(MainWindow.m.rip(IntPtr.Add((IntPtr)addy, 3)).ToInt64() - (long)MainWindow.m.getBaseAddress());
        }

        public static IntPtr getIMGPointer(byte[] buffer = null)
        {
            if (!HasPattern(GTA.Offsets.Editor.AOB_img_ptr, "AOB_img_ptr"))
                return IntPtr.Zero;

            ulong addy = ScanModule(GTA.Offsets.Editor.AOB_img_ptr, buffer);

            if (!Found(addy, "AOB_img_ptr"))
                return IntPtr.Zero;

            return (IntPtr)(MainWindow.m.rip(IntPtr.Add((IntPtr)addy, 3)).ToInt64() - (long)MainWindow.m.getBaseAddress());
        }

        public static IntPtr getCursorPointer(byte[] buffer = null)
        {
            if (!HasPattern(GTA.Offsets.Editor.AOB_cursor_ptr, "AOB_cursor_ptr"))
                return IntPtr.Zero;

            ulong addy = ScanModule(GTA.Offsets.Editor.AOB_cursor_ptr, buffer);

            if (!Found(addy, "AOB_cursor_ptr"))
                return IntPtr.Zero;

            return (IntPtr)(MainWindow.m.rip(IntPtr.Add((IntPtr)addy, 3)).ToInt64() - (long)MainWindow.m.getBaseAddress());
        }

        public static IntPtr getscrProgramPointer(byte[] buffer = null)
        {
            if (!HasPattern(GTA.Offsets.Editor.AOB_scrProgramptr, "AOB_scrProgramptr"))
                return IntPtr.Zero;

            ulong addy = ScanModule(GTA.Offsets.Editor.AOB_scrProgramptr, buffer);

            if (!Found(addy, "AOB_scrProgramptr"))
                return IntPtr.Zero;

            return (IntPtr)(MainWindow.m.rip(IntPtr.Add((IntPtr)addy, 3)).ToInt64() - (long)MainWindow.m.getBaseAddress());
        }

        /// <summary>Absolute address of the game's table of loaded packfiles (ScriptSpace).</summary>
        public static long getPackfileTable(byte[] buffer = null)
        {
            if (!HasPattern(GTA.Offsets.Editor.AOB_packfiles, "AOB_packfiles"))
                return 0;

            ulong addy = ScanModule(GTA.Offsets.Editor.AOB_packfiles, buffer);

            if (!Found(addy, "AOB_packfiles"))
                return 0;

            return MainWindow.m.rip(IntPtr.Add((IntPtr)addy, 3)).ToInt64();
        }

        public static IntPtr getDEVPointer(byte[] buffer = null)
        {
            if (!HasPattern(GTA.Offsets.Editor.AOB_devptr, "AOB_devptr"))
                return IntPtr.Zero;

            ulong addy = ScanModule(GTA.Offsets.Editor.AOB_devptr, buffer);

            // Developer mode left on by an earlier run changes the bytes the Enhanced pattern
            // starts with; the site stored from a clean scan still holds the patch then.
            if (addy == 0 && AobCache.TryGetStored(GTA.Offsets.Editor.AOB_devptr, out ulong stored)
                && MainWindow.m.memory(stored.ToString("X")).Get<int>() == DevPatched)
            {
                Log.Debug("AOB_devptr: developer mode still on from an earlier run, found at its stored site.", source: "GTA");
                addy = stored;
            }

            if (!Found(addy, "AOB_devptr"))
                return IntPtr.Zero;

            return (IntPtr)(addy - MainWindow.m.getBaseAddress());
        }


        public static IntPtr getCAMPointer(byte[] buffer = null)
        {
            if (!HasPattern(GTA.Offsets.Editor.AOB_camptr, "AOB_camptr"))
                return IntPtr.Zero;

            ulong addy = ScanModule(GTA.Offsets.Editor.AOB_camptr, buffer);

            if (!Found(addy, "AOB_camptr"))
                return IntPtr.Zero;

            return (IntPtr)(addy - MainWindow.m.getBaseAddress());
        }

        public static IntPtr getVersionPointer(byte[] buffer = null)
        {
            if (!HasPattern(GTA.Offsets.Editor.AOB_versionptr, "AOB_versionptr"))
                return IntPtr.Zero;

            ulong addy = ScanModule(GTA.Offsets.Editor.AOB_versionptr, buffer);

            if (!Found(addy, "AOB_versionptr"))
                return IntPtr.Zero;

            // This pattern matches three identical call sites and cannot be made
            // unique: past the first 31 bytes the surrounding code diverges
            // entirely, and everything inside that window is a RIP displacement.
            // The scan returns the lowest address, which is the site that holds
            // the online version string; the other two resolve to zeroed data.
            return (IntPtr)addy;
        }

        // Both strings sit near the site the version pattern matches, but the two
        // builds lay them out differently and the patterns match different
        // instructions, so the displacements cannot be shared.
        //
        // Legacy   "4C 8D 05 ..."  online at +3, build 165 bytes *before* the site
        // Enhanced "4C 8D 0D ..."  build at +3, online in the lea at +0x47 (displacement +0x4A)
        //
        // Legacy checked in the running game (1.73-3889): +3 reads "1.73", -165 reads
        // "3889.0". Enhanced as in the scanner of another creator tool (Add(0x47).Add(3).Rip()).
        private static int VersionDelta(bool online) =>
            GameVariant.IsEnhanced ? (online ? 0x47 + 3 : 3) : (online ? 3 : -165);

        private static string VersionString(bool online, int length)
        {
            if (GTA.Offsets.Editor.versionptr == 0)
                return string.Empty;

            IntPtr site = IntPtr.Add((IntPtr)GTA.Offsets.Editor.versionptr, VersionDelta(online));
            IntPtr p = (IntPtr)(MainWindow.m.rip(site).ToInt64() - (long)MainWindow.m.getBaseAddress());
            // C strings: read a little more and stop at the terminator, so a longer build
            // number is not cut and nothing behind a shorter one is shown.
            string text = Encoding.ASCII.GetString(MainWindow.m.memory(p.ToInt64()).GetBytes(Math.Max(length, 32)));
            int end = text.IndexOf('\0');
            return end >= 0 ? text.Substring(0, end) : text.Substring(0, length);
        }

        public static string getOnlineVersion(byte[] buffer = null)
        {
            return VersionString(online: true, length: GameVariant.IsEnhanced ? 4 : 5);
        }

        /// <summary>
        /// The game version the way the tool shows it everywhere: online version and build
        /// number, "1.73-3889" (Enhanced "1.73-1158"), "" when unknown.
        /// </summary>
        public static string GameVersion()
        {
            if (MainWindow.m == null || !MainWindow.m.IsProcOpen)
                return "";
            return GameVersion(getOnlineVersion(), getBuildVersion());
        }

        public static string GameVersion(string online, string build)
        {
            build = BuildNumber(build);
            online = (online ?? "").Trim();
            return online.Length > 0 && build.Length > 0 ? online + "-" + build : online + build;
        }

        /// <summary>"3889.0" / "1158.16" / "1.73-3889" -> "3889": the part builds are compared by.</summary>
        public static string BuildNumber(string version)
        {
            version = (version ?? "").Trim();
            int dash = version.LastIndexOf('-');
            if (dash >= 0)
                version = version.Substring(dash + 1);
            int dot = version.IndexOf('.');
            return dot > 0 ? version.Substring(0, dot) : version;
        }

        public static string getBuildVersion(byte[] buffer = null)
        {
            return VersionString(online: false, length: GameVariant.IsEnhanced ? 7 : 8);
        }

        // Der Dev-Schalter ueberschreibt die ersten vier Bytes einer Funktion mit
        // "mov al,1; ret", damit sie immer true liefert. Zum Ausschalten muss der
        // urspruengliche Prolog zurueck -- und der ist pro Build ein anderer:
        //
        //   Legacy    48 89 5C 24   mov [rsp+8], rbx
        //   Enhanced  56 48 83 EC   push rsi ; sub rsp, 0x20
        //
        // Legacys Wert in Enhanced zurueckzuschreiben wuerde die Funktion
        // zerstoeren, weil dort ein voellig anderer Prolog steht.
        public const int DevPatched = 616759728;          // B0 01 C3 24

        public static int DevOriginal =>
            GameVariant.IsEnhanced ? unchecked((int)3968026710) : 610044232;

        public static IntPtr getCreatorCamPointer(byte[] buffer = null)
        {
            if (!HasPattern(GTA.Offsets.Editor.AOB_creator_camptr, "AOB_creator_camptr"))
                return IntPtr.Zero;

            ulong addy = ScanModule(GTA.Offsets.Editor.AOB_creator_camptr, buffer);

            if (!Found(addy, "AOB_creator_camptr"))
                return IntPtr.Zero;

            return (IntPtr)(IntPtr.Add((IntPtr)addy, 760).ToInt64() - (long)MainWindow.m.getBaseAddress());
        }

        public static bool IsPlayerInVehicle()
        {
            return MainWindow.m.memory(GTA.Offsets.Editor.WORLDversion, GTA.Offsets.Editor.OFFSET_playerinveh_loc).Get<int>() == 0;
        }

        public static readonly string[] CreatorScripts =
        {
            "fm_lts_creator", "fm_capture_creator", "fm_deathmatch_creator",
            "fm_race_creator", "fm_survival_creator", "public_mission_creator"
        };

        /// <summary>
        /// Script name of the thread in slot <paramref name="slot"/> of the thread list,
        /// lower case, or "" when the slot holds nothing recognisable.
        ///
        /// Legacy threads carry their name inline (OFFSET_script_name). Enhanced threads
        /// do not -- the name lives in a separate {hash, name} registry -- but they carry
        /// the joaat hash of the script (OFFSET_script_hash), which is matched against the
        /// known creator names instead.
        /// </summary>
        public static string ReadScriptName(long listPtr, long slot)
        {
            try
            {
                if (GTA.Offsets.Editor.OFFSET_script_hash != 0)
                {
                    uint hash = MainWindow.m.memory(listPtr, new long[] { slot, GTA.Offsets.Editor.OFFSET_script_hash }).Get<uint>();
                    foreach (string name in CreatorScripts)
                        if (MainWindow.Joaat(name) == hash)
                            return name;
                    return "";
                }
                return MainWindow.m.memory(listPtr, new long[] { slot, GTA.Offsets.Editor.OFFSET_script_name }).GetString().ToLower();
            }
            catch
            {
                return "";
            }
        }

        /// <summary>Script name of the creator Xenvious is attached to, "" when none.</summary>
        public static string CurrentCreatorName()
        {
            long[] lp = GTA.Offsets.Editor.localptr;
            return lp == null || lp.Length < 2 ? "" : ReadScriptName(lp[0], lp[1]);
        }

        public static long[] getCurrentCreatorAddy()
        {
            long localaddy = getLocalPointer().ToInt64();

            foreach (long d in new long[] { 0x20, 0x78 })
                if (CreatorScripts.Contains(ReadScriptName(localaddy, d)))
                    return new long[] { localaddy, d };

            for (int d = 0; d < 0x1000; d += 0x8)
            {
                if (CreatorScripts.Contains(ReadScriptName(localaddy, d)))
                    return new long[] { localaddy, d };
            }
            return null;
        }

        /// <summary>
        /// A slot of the thread list keeps the script hash after its thread ended, so a hash alone
        /// also finds scripts that are gone (the creator hub after going back to the main menu).
        /// A live thread has an id and is not in the killed state (2). Without the two offsets for
        /// this edition every slot counts as live, as before.
        /// </summary>
        public static bool IsLiveThread(long listPtr, long slot)
        {
            if (GTA.Offsets.Editor.OFFSET_script_id == 0 || GTA.Offsets.Editor.OFFSET_script_state == 0)
                return true;
            try
            {
                uint id = MainWindow.m.memory(listPtr, new long[] { slot, GTA.Offsets.Editor.OFFSET_script_id }).Get<uint>();
                uint state = MainWindow.m.memory(listPtr, new long[] { slot, GTA.Offsets.Editor.OFFSET_script_state }).Get<uint>();
                return id != 0 && state != 2;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>True when a live thread of the script runs.</summary>
        public static bool IsScriptRunning(string scriptname) => getLocalScriptAddy(scriptname) != null;

        /// <summary>Script hashes of all live threads, for the log when the game is stuck.</summary>
        public static List<uint> LiveScriptHashes()
        {
            var hashes = new List<uint>();
            if (GTA.Offsets.Editor.OFFSET_script_hash == 0)
                return hashes;
            long localaddy = getLocalPointer().ToInt64();
            for (int d = 0; d < 0x800; d += 0x8)
            {
                try
                {
                    uint hash = MainWindow.m.memory(localaddy, new long[] { d, GTA.Offsets.Editor.OFFSET_script_hash }).Get<uint>();
                    if (hash != 0 && IsLiveThread(localaddy, d))
                        hashes.Add(hash);
                }
                catch { }
            }
            return hashes;
        }

        private static Dictionary<uint, string> _scriptNamesByHash;

        /// <summary>
        /// Names of all scripts with a live thread, sorted, for the Global Editor's script list.
        /// Legacy threads carry their name; Enhanced ones only the hash, named from the list of
        /// the game's scripts (a hash missing there is left out).
        /// </summary>
        public static List<string> LiveScriptNames()
        {
            var names = new SortedSet<string>(StringComparer.Ordinal);
            long localaddy = getLocalPointer().ToInt64();
            if (GTA.Offsets.Editor.OFFSET_script_hash != 0)
            {
                if (_scriptNamesByHash == null)
                {
                    var map = new Dictionary<uint, string>();
                    foreach (string line in OfflineData.ScriptNames.Split('\n'))
                    {
                        string name = line.Trim();
                        if (name.Length > 0)
                            map[MainWindow.Joaat(name)] = name;
                    }
                    _scriptNamesByHash = map;
                }
                foreach (uint hash in LiveScriptHashes())
                    if (_scriptNamesByHash.TryGetValue(hash, out string name))
                        names.Add(name);
                return names.ToList();
            }
            for (int d = 0; d < 0x800; d += 0x8)
            {
                string name = ReadScriptName(localaddy, d);
                if (name.Length > 0 && IsLiveThread(localaddy, d))
                    names.Add(name);
            }
            return names.ToList();
        }

        public static long[] getLocalScriptAddy(string scriptname)
        {
            long localaddy = getLocalPointer().ToInt64();
            string wanted = (scriptname ?? "").ToLower();
            uint wantedHash = MainWindow.Joaat(wanted);
            // The thread list holds ~190 threads on Enhanced; 0x200 bytes only reached the
            // first 64 of them.
            for (int d = 0; d < 0x800; d += 0x8)
            {
                if (GTA.Offsets.Editor.OFFSET_script_hash != 0)
                {
                    // Beliebiges Script, nicht nur Creator: Hash direkt vergleichen.
                    uint hash = 0;
                    try { hash = MainWindow.m.memory(localaddy, new long[] { d, GTA.Offsets.Editor.OFFSET_script_hash }).Get<uint>(); } catch { }
                    if (hash == wantedHash && IsLiveThread(localaddy, d))
                        return new long[] { localaddy, d };
                }
                else if (ReadScriptName(localaddy, d) == wanted && IsLiveThread(localaddy, d))
                {
                    return new long[] { localaddy, d };
                }
            }
            return null;
        }

        public class Version
        {
            public static string Rockstar;
            public static string Steam;
            public static string Epic;
        }

        public class Offsets
        {
            public static long WorldPTR_steam = 0x0;
            public static long WorldPTR_rstar = 0x0;
            public static long WorldPTR_epic = 0x0;
            public static long GlobalPTR_steam = 0x0;
            public static long GlobalPTR_rstar = 0x0;
            public static long GlobalPTR_epic = 0x0;
            public static long version_steam = 0x0;
            public static long version_jobs_steam = 0x0;
            public static long version_rstar = 0x0;
            public static long version_jobs_rstar = 0x0;
            public static long version_epic = 0x0;
            public static long version_jobs_epic = 0x0;
            public static long pointer_steam = 0x0;
            public static long creator_menu_pointer = 0x0;
            public static long creator_menu_color = 0x0;
            public static long check_creator_steam = 0x0;
            public static long check_creator_rstar = 0x0;
            public static long check_creator_epic = 0x0;
            public static long preset_ptr_steam = 0x0;
            public static long preset_ptr_rstar = 0x0;
            public static long preset_ptr_epic = 0x0;

            public static class Editor
            {
                public class Image
                {
                    // The JPEG's offset in the creator's photo buffer, the same in both editions
                    // since the buffer exists; it never moved with a game update.
                    public const long img = 0x1C;
                }

                public class Session
                {
                    // Resolved from AOB session_ptr. Finds the struct the running binary
                    // actually uses, whichever launcher started it; 0 = pattern missing.
                    public static long patternPointer = 0x0;
                    // Offset of the Social Club name in that struct, the same in both editions.
                    public const long username = 0x3CF;
                }

                public class Props
                {
                    public static long loc = 0;
                    public static long vrot = 0;
                    public static long head = 0;
                    public static long model = 0;
                    public static long asst = 0;
                    public static long asso = 0;
                    public static long asss = 0;
                    public static long pasc = 0;
                    public static long asst2 = 0;
                    public static long asso2 = 0;
                    public static long asss2 = 0;
                    public static long pasc2 = 0;
                    public static long asst3 = 0;
                    public static long asso3 = 0;
                    public static long asss3 = 0;
                    public static long pasc3 = 0;
                    public static long asst4 = 0;
                    public static long asso4 = 0;
                    public static long asss4 = 0;
                    public static long pasc4 = 0;
                    public static long bpbid = 0;
                    public static long bpbip = 0;
                    public static long bpbpt = 0;
                    public static long fcuat = 0;
                    public static long prpclcr = 0;
                    public static long prpclc = 0;
                    public static long aldel = 0;
                    public static long alsnd = 0;
                    public static long alteam = 0;
                    public static long flvfx = 0;
                    public static long flcl = 0;
                    public static long prpcl = 0;
                    public static long prpct = 0;
                    public static long prcra = 0;
                    public static long prpcr = 0;
                    public static long prpbs = 0;
                    public static long prpbs2 = 0;
                    public static long pprst = 0;
                    public static long prplod = 0;
                    public static long prpatn = 0;
                    public static long prpasn = 0;
                    public static long prpclr = 0;
                    public static long prptsp = 0;
                    public static long prptds = 0;
                    public static long prpsba = 0;
                    public static long sndid = 0;
                    public static long sndtri = 0;
                    public static long sndlmt = 0;
                    public static long ptfxtr = 0;
                    public static long prpsnpp = 0;
                    public static long ptfxst = 0;
                    public static long prrorc = 0;
                    public static long updatez = 0;
                    public static long updtime = 0;
                    public static long upddel = 0;
                    public static long ploddist = 0;
                    public static long trtact = 0;
                    public static long trppd = 0;
                    public static long prpdypil = 0;
                    public static long ttph = 0;
                    public static long prppi = 0;
                    public static long prpsbt = 0;
                    public static long prpsgg = 0;
                    public static long prpssg = 0;
                    public static long prpSlRl = 0;
                    public static long prpSlTm = 0;
                    public static long prpSlVc = 0;
                    public static long prpSlSp = 0;
                    public static long prpSlSd = 0;
                    public static long prpSlPr = 0;
                    public static long prpAOPR = 0;
                    public static long prpAAOPR = 0;
                    public static long prpLOT = 0;
                    public static long prpLOI = 0;
                    public static long pci = 0;
                    public static long ptfxcpt = 0;
                    public static long agIDpp = 0;
                    public static long prpsdp = 0;
                    public static long pdip = 0;
                    public static long fwTPos = 0;
                    public static long fwTSize = 0;
                    public static long fwTeam = 0;
                    public static long prpscr0_ = 0;
                    public static long prpscr1_ = 0;
                    public static long prpscr2_ = 0;
                    public static long prpscr3_ = 0;
                    public static long number = 0;
                    public static long NEXT = 0;
                }

                public class DProps
                {
                    public static long loc = 0;
                    public static long vrot = 0;
                    public static long head = 0;
                    public static long model = 0;
                    public static long obref = 0;
                    public static long asst = 0;
                    public static long asso = 0;
                    public static long asss = 0;
                    public static long pasc = 0;
                    public static long asst2 = 0;
                    public static long asso2 = 0;
                    public static long asss2 = 0;
                    public static long pasc2 = 0;
                    public static long asst3 = 0;
                    public static long asso3 = 0;
                    public static long asss3 = 0;
                    public static long pasc3 = 0;
                    public static long asst4 = 0;
                    public static long asso4 = 0;
                    public static long asss4 = 0;
                    public static long pasc4 = 0;
                    public static long prpct = 0;
                    public static long prcra = 0;
                    public static long prpcr = 0;
                    public static long prpbs = 0;
                    public static long prpkt = 0;
                    public static long dprorc = 0;
                    public static long prpdclr = 0;
                    public static long dpLODd = 0;
                    public static long dptrpx = 0;
                    public static long dpsl = 0;
                    public static long dpcl = 0;
                    public static long dyipho = 0;
                    public static long dyipbtt = 0;
                    public static long dcoid = 0;
                    public static long dynrpil = 0;
                    public static long dynblov = 0;
                    public static long dynblcl = 0;
                    public static long dynblrn = 0;
                    public static long dynblhd = 0;
                    public static long dynblsc = 0;
                    public static long dynblpr = 0;
                    public static long number = 0;
                    public static long NEXT = 0;
                }

                public class Vehicle
                {
                    public static long model = 0;
                    public static long rule = 0;
                    public static long pri = 0;
                    public static long jtp = 0;
                    public static long jtf = 0;
                    public static long jtop = 0;
                    public static long jtof = 0;
                    public static long loc = 0;
                    public static long head = 0;
                    public static long vrr = 0;
                    public static long vrot = 0;
                    public static long col = 0;
                    public static long col2 = 0;
                    public static long col3 = 0;
                    public static long ncol = 0;
                    public static long colc = 0;
                    public static long liv = 0;
                    public static long drbs = 0;
                    public static long vbs2 = 0;
                    public static long vbs3 = 0;
                    public static long vbs4 = 0;
                    public static long vbs5 = 0;
                    public static long vbs6 = 0;
                    public static long vbs7 = 0;
                    public static long vbs8 = 0;
                    public static long vbs12 = 0;   // bit 14 + team: mission critical "Auto"
                    public static long vebs = 0;
                    public static long enghp = 0;
                    public static long ptrhp = 0;
                    public static long bdyhp = 0;
                    public static long hlth = 0;
                    public static long arrowr = 0;
                    public static long arrowg = 0;
                    public static long arrowb = 0;
                    public static long vbvrr = 0;
                    public static long vehcr = 0;
                    public static long vehct = 0;
                    public static long dspwn = 0;
                    public static long vehbr = 0;
                    public static long vehbc = 0;
                    public static long vehbs = 0;
                    public static long vehbso = 0;
                    public static long vehwtci = 0;
                    public static long objt = 0;
                    public static long gotor = 0;
                    public static long team = 0;
                    public static long spwn = 0;
                    public static long spsrc = 0;
                    public static long spasr = 0;
                    public static long objt2 = 0;
                    public static long team2 = 0;
                    public static long spwn2 = 0;
                    public static long spsrc2 = 0;
                    public static long spasr2 = 0;
                    public static long objt3 = 0;
                    public static long team3 = 0;
                    public static long spwn3 = 0;
                    public static long spsrc3 = 0;
                    public static long spasr3 = 0;
                    public static long objt4 = 0;
                    public static long team4 = 0;
                    public static long spwn4 = 0;
                    public static long spsrc4 = 0;
                    public static long spasr4 = 0;
                    public static long burst = 0;
                    public static long vclnrl = 0;
                    public static long vclnt = 0;
                    public static long vclnr = 0;
                    public static long rsp = 0;
                    public static long number = 0;
                    public static long NEXT = 0;
                }

                public class Objects
                {
                    public static long model = 0;
                    // Vehicle the carrier turns into (objtvi: placed vehicle index, tl63vts: model name).
                    public static long tvi = 0;
                    public static long tvs = 0;
                    public static long loc = 0;
                    public static long head = 0;
                    public static long vrot = 0;
                    public static long bits1 = 0;
                    public static long bits2 = 0;
                    public static long bits3 = 0;
                    public static long bits6 = 0;   // bit 22 + team: mission critical "Auto"
                    public static long bits4 = 0;
                    public static long rule = 0;
                    public static long pri = 0;
                    public static long jtp = 0;
                    public static long jtf = 0;
                    public static long jtop = 0;
                    public static long jtof = 0;
                    public static long team = 0;
                    public static long spwn = 0;
                    public static long objct = 0;
                    public static long objcr = 0;
                    public static long valu = 0;
                    public static long rsp = 0;
                    public static long mgbs = 0;
                    public static long cont = 0;
                    public static long nmpass = 0;
                    public static long nmfail = 0;
                    public static long hlt = 0;
                    public static long obb = 0;
                    public static long obbc = 0;
                    public static long obbs = 0;
                    public static long ped = 0;
                    public static long obint = 0;
                    public static long objLOD = 0;
                    public static long number = 0;
                    public static long NEXT = 0;
                }

                public class DHProp
                {
                    public static long number = 0;
                    public static long locx = 0;
                    public static long locy = 0;
                    public static long locz = 0;
                    public static long model = 0;
                    public static long bits = 0;
                    public static long mnswap = 0;
                    public static long wprad = 0;
                    public static long NEXT = 0;
                }

                public class Zones
                {
                    public static long zntp = 0;
                    public static long zcid = 0;    // number the creator shows for the zone, 0-based, -1 = none
                    public static long vtox = 0;
                    public static long vtoy = 0;
                    public static long vtoz = 0;
                    public static long vldx = 0;
                    public static long vldy = 0;
                    public static long vldz = 0;
                    public static long znwid = 0;
                    public static long znbs = 0;
                    public static long znbs2 = 0;
                    public static long znbs3 = 0;
                    public static long znatp = 0;
                    public static long znwd = 0;
                    public static long znwvd = 0;
                    public static long znVl3 = 0;   // int value 3 of the zone type (walk style, filter, mobility bits, mission flag)
                    public static long znepr = 0;
                    public static long znpr = 0;
                    public static long znhei = 0;
                    public static long zndel = 0;
                    public static long zngTe = 0;
                    public static long zngPo = 0;
                    public static long znscra1 = 0;
                    public static long znscra2 = 0;
                    public static long znscra3 = 0;
                    public static long zneilnk = 0;
                    public static long znetlnk = 0;
                    public static long znAltELT = 0;
                    public static long znAltELI = 0;
                    public static long znSAttSl = 0;
                    public static long znSAttSp = 0;
                    public static long znAttchOffs = 0;
                    public static long znSAror = 0;
                    public static long znebc = 0;
                    public static long zneba = 0;
                    public static long number = 0;
                    public static long NEXT = 0;
                }

                public class Locations
                {
                    public static long rule = 0;
                    public static long pri = 0;
                    public static long jtp = 0;
                    public static long locx = 0;
                    public static long locy = 0;
                    public static long locz = 0;
                    public static long locaa1x = 0;
                    public static long locaa1y = 0;
                    public static long locaa1z = 0;
                    public static long locaa2x = 0;
                    public static long locaa2y = 0;
                    public static long locaa2z = 0;
                    public static long locaaw = 0;
                    public static long locdir = 0;
                    public static long loctol = 0;
                    public static long sz = 0;
                    public static long lbs = 0;
                    public static long lcbs2 = 0;
                    public static long lcbs3 = 0;
                    public static long lcbs4 = 0;
                    public static long air = 0;
                    public static long dir = 0;
                    public static long cmp = 0;
                    public static long loc2rd = 0;
                    public static long lcrscp = 0;
                    public static long locbc = 0;
                    public static long locti = 0;
                    public static long locgc = 0;
                    public static long gps = 0;
                    public static long wtm = 0;
                    public static long locart = 0;
                    public static long veh = 0;
                    public static long loclbr = 0;
                    public static long locstd = 0;
                    public static long number = 0;
                    public static long NEXT = 0;
                }

                public class Actor
                {
                    public static long model = 0;
                    public static long locx = 0;
                    public static long locy = 0;
                    public static long locz = 0;
                    public static long head = 0;
                    public static long actv_bs = 0;
                    public static long actvx = 0;
                    public static long actvy = 0;
                    public static long actvz = 0;
                    public static long achf = 0;
                    public static long awt = 0;
                    public static long awr = 0;
                    public static long awl = 0;
                    public static long awlr = 0;
                    public static long ags = 0;
                    public static long agrd = 0;
                    public static long agvr = 0;
                    public static long actv_NEXT = 0;
                    public static long veh = 0;
                    public static long pedbc = 0;
                    public static long pdbps = 0;
                    public static long gtds = 0;
                    public static long frr = 0;
                    public static long pspdl = 0;
                    public static long foll = 0;
                    public static long gotor = 0;
                    public static long folr = 0;
                    public static long tmflw = 0;
                    public static long iaim = 0;
                    public static long whost = 0;
                    public static long cmsty = 0;
                    public static long rsp = 0;
                    public static long rel = 0;
                    public static long accu = 0;
                    public static long hlt = 0;
                    public static long weapon_model = 0;
                    public static long weapon = 0;
                    public static long group = 0;
                    public static long rule = 0;
                    public static long pri = 0;
                    // Jump to objective on pass / fail per team (see docs/handoff/RULES.md for the values).
                    public static long jtp = 0;
                    public static long jtf = 0;
                    public static long dmv = 0;
                    public static long jtop = 0;
                    public static long jtof = 0;
                    public static long pdcra = 0;
                    public static long cutsh = 0;
                    public static long pCwhT = 0;
                    public static long spawn = 0;
                    public static long spawn1 = 0;
                    public static long spawn2 = 0;
                    public static long spawn3 = 0;
                    public static long objt = 0;
                    public static long objt1 = 0;
                    public static long objt2 = 0;
                    public static long objt3 = 0;
                    public static long team = 0;
                    public static long team1 = 0;
                    public static long team2 = 0;
                    public static long team3 = 0;
                    public static long acts = 0;
                    public static long acts1 = 0;
                    public static long acts2 = 0;
                    public static long acts3 = 0;
                    public static long scrrq = 0;
                    public static long scrrq1 = 0;
                    public static long scrrq2 = 0;
                    public static long scrrq3 = 0;
                    public static long awysrl = 0;
                    public static long awysrl1 = 0;
                    public static long awysrl2 = 0;
                    public static long awysrl3 = 0;
                    public static long nmpass = 0;
                    public static long nmfail = 0;
                    public static long flee = 0;
                    public static long pedcr = 0;
                    public static long pedct = 0;
                    public static long pedbs = 0;
                    public static long pbstwo = 0;
                    public static long pbs3 = 0;
                    public static long pbs4 = 0;
                    public static long pbs5 = 0;
                    public static long pbs6 = 0;
                    public static long pbs7 = 0;
                    public static long pbs8 = 0;
                    public static long pbs9 = 0;
                    public static long pbs10 = 0;
                    public static long pbs11 = 0;
                    public static long pbs12 = 0;
                    public static long pbs13 = 0;
                    public static long pbs14 = 0;
                    public static long pbs15 = 0;
                    public static long pbs17 = 0;
                    public static long pbs21 = 0;
                    public static long pbs22 = 0;
                    public static long pbs23 = 0;
                    public static long pbs25 = 0;   // bit 13 + team: mission critical "Auto"
                    public static long psort = 0;
                    public static long pcash = 0;
                    public static long number = 0;
                    public static long NEXT = 0;
                }

                public class Weapon
                {
                    public static long model = 0;
                    public static long locx = 0;
                    public static long locy = 0;
                    public static long locz = 0;
                    public static long head = 0;
                    public static long rotx = 0;
                    public static long roty = 0;
                    public static long sub = 0;
                    public static long clip = 0;
                    public static long bits = 0;
                    public static long dmgmult = 0;
                    public static long brest = 0;
                    public static long vasst = 0;
                    public static long vasst2 = 0;
                    public static long vasst3 = 0;
                    public static long vasst4 = 0;
                    public static long vasso = 0;
                    public static long vasso2 = 0;
                    public static long vasso3 = 0;
                    public static long vasso4 = 0;
                    public static long vasss = 0;
                    public static long vasss2 = 0;
                    public static long vasss3 = 0;
                    public static long vasss4 = 0;
                    public static long rput = 0;
                    public static long vput = 0;
                    public static long vbmbm = 0;
                    public static long vclnt = 0;
                    public static long vclnr = 0;
                    public static long vclnrl = 0;
                    public static long iptnp = 0;
                    public static long wcpm = 0;
                    // Six weapon components given with the pickup (comps0..5).
                    public static long comps = 0;
                    public static long vbmbl = 0;
                    public static long number = 0;
                    public static long time = 0;
                    public static long pal = 0;
                    public static long blip = 0;
                    public static long randtyp = 0;
                    public static long NEXT = 0;
                }

                public class PlayArea
                {
                    public static long outbt = 0;
                    public static long outw = 0;
                    public static long outr = 0;
                    public static long outmm = 0;
                    public static long outbs = 0;
                    public static long outeid = 0;
                    public static long outety = 0;
                    public static long outilv = 0;
                    public static long outonfv = 0;
                    public static long outhc = 0;
                    public static long pribt = 0;
                    // Per team, one bit per rule (timers: ms), outside the bounds structs: what area 1 / 2 does.
                    public static long timer = 0;
                    public static long leavebs = 0;
                    public static long playbs = 0;
                    public static long spawnbs = 0;
                    public static long spawnbs2 = 0;
                    public static long wantedbs = 0;
                    public static long leavebs2 = 0;
                    public static long playbs2 = 0;
                    public static long timer2 = 0;
                    public static long wantedbs2 = 0;
                    public static long bd2r = 0;
                    public static long out2bs = 0;
                    public static long out2wg = 0;
                    public static long out2iv = 0;
                    public static long out2io = 0;
                    public static long out2fp = 0;
                    public static long out2sg = 0;
                    public static long out2bh = 0;
                    public static long out2et = 0;
                    public static long out2id = 0;
                    public static long NEXT = 0;
                }

                public class SMS
                {
                    public static long team = 0;
                    public static long smsdt = 0;
                    public static long rule = 0;
                    public static long time = 0;
                    public static long ptsreq = 0;
                    public static long delay = 0;
                    public static long txt = 0;
                    public static long sndall = 0;
                    public static long smsc = 0;
                    public static long smsei = 0;
                    public static long smstl = 0;
                    public static long smspwo = 0;
                    public static long NEXT = 0;
                }

                public class PTemp
                {
                    public static long number = 0;
                    public static long NEXT = 0;
                    public static long pto = 0;
                    public static long ptr = 0;
                    public static long ptm = 0;
                    public static long ptc = 0;
                }

                public class Race
                {
                    public static long aveh = 0;
                    public static long adlc = 0;
                    public static long adlc2 = 0;
                    public static long adlc3 = 0;
                    public static long adlc4 = 0;
                    public static long adlc_NEXT = 0;
                    public class Checkpoints
                    {
                        public static long chs = 0;
                        public static long chs2 = 0;
                        public static long chh = 0;
                        public static long locx = 0;
                        public static long locy = 0;
                        public static long locz = 0;
                        public static long vspn = 0;
                        public static long vspns = 0;
                        public static long sndchk = 0;
                        public static long sndrsp = 0;
                        public static long cpado = 0;
                        public static long cpados = 0;
                        public static long chvs = 0;
                        public static long cpbs1 = 0;
                        public static long cpbs2 = 0;
                        public static long cpbs3 = 0;
                        public static long chpp = 0;
                        public static long chpps = 0;
                        public static long chdlo = 0;
                        public static long chdlos = 0;
                        public static long chsto = 0;
                        public static long chstos = 0;
                        public static long cppsst = 0;
                        public static long chpso = 0;
                        public static long chpsos = 0;
                        public static long chpsoh = 0;
                        public static long chpsohs = 0;
                        public static long trntype = 0;
                        public static long chstR = 0;
                        public static long chstRs = 0;
                        public static long cptfrm = 0;
                        public static long cptfrms = 0;
                        public static long chttu = 0;
                        public static long chttr = 0;
                        public static long cpwwt = 0;
                        public static long rdis = 0;
                        public static long trfmvm = 0;
                        public static long grid = 0;
                        public static long gridty = 0;
                        public static long ptp = 0;
                        public static long strtg = 0;
                        public static long rcdam = 0;
                        public static long sgdo = 0;
                        public static long lap = 0;
                        public static long type = 0;
                        public static long gtar = 0;
                        public static long head = 0;
                        public static long lrgs = 0;
                        public static long udgs = 0;
                        public static long gw = 0;
                        public static long gl = 0;
                        public static long lanes = 0;
                        public static long icv = 0;
                        public static long tri1 = 0;
                        public static long tri2 = 0;
                        public static long clbs = 0;
                        public static long cshr = 0;
                        public static long iprem = 0;
                        public static long bsted = 0;
                        public static long bstol = 0;
                        public static long retl = 0;
                        public static long cemx = 0;
                        public static long cemn = 0;
                        public static long number = 0;
                        public static long NEXT = 0;
                        public static long NEXT_loc = 0;
                        public static long NEXT_respawn = 0;
                    }
                }

                public class Jobs
                {
                    public static long published_number = 0;
                    public static long published_link = 0;
                    public static long published_name = 0;
                    public static long saved_link = 0;
                    public static long saved_name = 0;
                    public static long jobs_NEXT = 0;
                }

                public class Teleport_Marker
                {
                    public static long WAz = 0;
                    public static long WA = 0;
                    public static long WC = 0;
                    public static long WH = 0;
                    public static long WI = 0;
                    public static long WE = 0;
                    public static long WF = 0;
                    public static long WG = 0;
                    public static long WJ = 0;
                    public static long WK = 0;
                    public static long WL = 0;
                    public static long WM = 0;
                    public static long WN = 0;
                    public static long WO = 0;
                    public static long WAj = 0;
                    public static long WAk = 0;
                    public static long NEXT = 0;
                }

                public class ddblip
                {
                    public static long pos = 0;
                    public static long rule = 0;
                    public static long team = 0;
                    public static long type = 0;
                    public static long size = 0;
                    public static long veh = 0;
                    public static long clr = 0;
                    public static long spri = 0;
                    public static long bits = 0;
                    public static long entt = 0;
                    public static long enti = 0;
                    public static long sbr = 0;
                    public static long hbr = 0;
                    public static long dbnm = 0;
                    public static long frul = 0;
                    public static long trul = 0;
                    public static long number = 0;
                    public static long NEXT = 0;
                }

                public class Doors
                {
                    public static long loc = 0;
                    public static long fopen = 0;
                    public static long model = 0;
                    public static long _lock = 0;
                    public static long swing = 0;
                    public static long udrle = 0;
                    public static long udtem = 0;
                    public static long udrat = 0;
                    public static long swingu = 0;
                    public static long audst = 0;
                    public static long aurt = 0;
                    public static long uaudst = 0;
                    public static long uaurt = 0;
                    public static long lfp = 0;
                    public static long dtime = 0;
                    public static long mid = 0;
                    public static long dbs = 0;
                    public static long dcoid = 0;
                    public static long fcz = 0;
                    public static long foz = 0;
                    public static long org = 0;
                    public static long dle = 0;
                    public static long dird = 0;
                    public static long dirdv = 0;
                    public static long dirud = 0;
                    public static long dirduv = 0;
                    public static long ORNLO = 0;
                    public static long number = 0;
                    public static long NEXT = 0;
                }

                public class Survival
                {
                    public static long wave = 0;
                    public static long sbits = 0;
                }

                public class Kill
                {
                    public static long rule = 0;
                    public static long pri = 0;
                    public static long lim = 0;
                    public static long jtop = 0;
                    public static long jtof = 0;
                    public static long prbs = 0;
                    public static long mcf = 0;
                    public static long mcp = 0;
                    public static long number = 0;
                    public static long NEXT = 0;
                    public static long cutscene = 0;
                    public static long cutscene_NEXT = 0;
                }

                public class otzone
                {
                    public static long number = 0;
                    public static long otvo = 0;
                    public static long otvt = 0;
                    public static long otbs = 0;
                    public static long otpg = 0;
                    public static long otpl = 0;
                    public static long otrw = 0;
                    public static long NEXT = 0;
                }

                public class PwrUp
                {
                }

                public static long menubs = 0;
                public static long menubs2 = 0;
                public static long menubs3 = 0;
                public static long menubs4 = 0;
                public static long menubs5 = 0;
                public static long menubs6 = 0;
                public static long menubs7 = 0;
                public static long menubs8 = 0;
                public static long menubs9 = 0;
                public static long menubs10 = 0;
                public static long menubs11 = 0;
                public static long menubs12 = 0;
                public static long menubs13 = 0;
                public static long menubs14 = 0;
                public static long menubs15 = 0;
                public static long menubs16 = 0;
                public static long menubs17 = 0;
                public static long menubs18 = 0;
                public static long menubs19 = 0;
                public static long menubs20 = 0;
                public static long menubs21 = 0;
                public static long menubs22 = 0;
                public static long menubs23 = 0;
                public static long menubs24 = 0;
                public static long menubs25 = 0;
                public static long menubs26 = 0;
                public static long menubs27 = 0;
                public static long menubs28 = 0;
                public static long menubs29 = 0;
                public static long menubs30 = 0;
                public static long menubs31 = 0;
                public static long menubs32 = 0;

                public static long pnEMPd = 0;
                public static long pnEMPp = 0;

                public static long check_creator = 0x0;
                public static long hide_creator_menu = 0x0;
                public static long preset_version = 0x0;
                public static long WORLDversion = 0x0;
                public static long GlobalPTRversion = 0x0;
                public static long version = 0x0;
                public static long version2 = 0x0;
                public static long version_jobs = 0x0;
                public static long dev = 0x0;
                public static long nextcp = 0x0;
                public static long camptr = 0x0;
                public static long versionptr = 0x0;
                public static long creator_camptr = 0x0;
                public static long img_addy = 0x0;
                public static long cursor_addy = 0x0;
                public static long scrProgram_addy = 0x0;
                public static long[] localptr;

                public static long preset_offset_lts = 0x0;
                public static long preset_offset_dm = 0x0;
                public static long preset_offset_survival = 0x0;
                public static long preset_offset_race = 0x0;
                public static long preset_offset_check = 0x0;
                public static long preset_offset_pcategory = 0x0;
                public static long preset_offset_pcolor = 0x0;

                public static string AOB_worldptr = "";
                public static string AOB_globalptr = "";
                public static string AOB_localptr = "";
                public static string AOB_devptr = "";
                public static string AOB_camptr = "";
                public static string AOB_versionptr = "";
                public static string AOB_creator_camptr = "";
                public static string AOB_creator_cam_nocollision = "";
                public static string AOB_creator_budget = "";
                public static string AOB_testmode = "";
                public static string AOB_nextcp_ptr = "";
                public static string AOB_img_ptr = "";
                public static string AOB_session_ptr = "";
                public static string AOB_cursor_ptr = "";
                public static string AOB_scrProgramptr = "";
                public static string AOB_packfiles = "";

                public static string checksum_rstar = "";
                public static string checksum_steam = "";

                public static long skiptest = 0x0;
                public static long dev_steam = 0x0;
                public static long dev_rstar = 0x0;
                public static long dev_epic = 0x0;
                public static long nextcp_steam = 0x0;
                public static long nextcp_rstar = 0x0;
                public static long nextcp_epic = 0x0;
                public static long launch_creator_local_1 = 0x0;
                public static long launch_creator_local_2 = 0x0;
                public static long launch_creator_local_3 = 0x0;
                public static long launch_creator_local_4 = 0x0;
                public static long launch_creator_local_5 = 0x0;
                public static long transitionState = 0x0;
                public static long skyswoop_stage = 0x0;
                public static int[] OFFSET_player_loc;
                public static int[] OFFSET_playerveh_loc;
                public static int[] OFFSET_playervehcam_loc;
                public static int[] OFFSET_playerinveh_loc;
                public static int[] OFFSET_cam_loc;
                public static long OFFSET_creator_cam_loc = 0x0;
                public static long enable_murica = 0x0;
                public static long jobid = 0x0;
                public static long jobpublished = 0x0;
                public static long templates = 0x0;
                public static long templates_count = 0x0;
                public static long OFFSET_script_name = 0x0;
                public static long OFFSET_script_id = 0x0;
                public static long OFFSET_script_state = 0x0;
                // fiPackfile: its file name, the names and entries of its table of contents, the entry count.
                public static long OFFSET_packfile_name = 0x0;
                public static long OFFSET_packfile_names = 0x0;
                public static long OFFSET_packfile_entries = 0x0;
                public static long OFFSET_packfile_count = 0x0;
                // Script name -> "<shipped virtual page flags>, <virtual page flags to load it with>" (ScriptSpace).
                public static Dictionary<string, string> ScriptSpaceReservations = new Dictionary<string, string>();
                // Script name -> "<function>, <payload>, <data page>, <string page array>" of the function given up for the custom funcs (Legacy, ScriptSpace).
                public static Dictionary<string, string> ScriptVictims = new Dictionary<string, string>();
                // Script name -> where it keeps the handles of its placed entities, "props=7593:200, ..." (EntityMover).
                public static Dictionary<string, string> EntityHandles = new Dictionary<string, string>();
                // Enhanced keeps no name in the thread, only the joaat hash of its script.
                // 0 means "match by name" (Legacy).
                public static long OFFSET_script_hash = 0x0;
                public static long OFFSET_script_local_start = 0x0;
                public static long OFFSET_current_creator_worker_survival = 0x0;
                public static long OFFSET_current_creator_worker_race = 0x0;
                public static long OFFSET_current_creator_worker_dm = 0x0;
                public static long OFFSET_current_creator_worker_capture = 0x0;
                public static long OFFSET_current_creator_worker_lts = 0x0;
                public static long OFFSET_current_creator_worker_mission = 0x0;
                public static long OFFSET_current_creator_worker_offset_refresh = 0x0;
                public static long OFFSET_current_creator_worker_offset_editing_published = 0x0;
                public static long load_job_flag = 0;
                public static long load_job_id = 0;
                public static long load_job_loader_race = 0;
                public static long load_job_loader_lts = 0;
                public static long load_job_loader_capture = 0;
                public static long mc_team_rule = 0;
                public static long load_job_loader_dm = 0;
                public static long load_job_loader_survival = 0;
                public static long load_job_loader_version = 0;
                public static long load_job_loader_language = 0;
                public static long load_job_loader_state = 0;
                public static long load_job_loader_read_stage = 0;
                public static long job_save_race = 0;
                public static long job_save_lts = 0;
                public static long job_save_capture = 0;
                public static long job_save_dm = 0;
                public static long job_save_survival = 0;
                public static long job_save_stage = 0;
                public static long job_save_upload_state = 0;
                public static long job_save_uploaded = 0;
                // The open job's content id in the save struct (TEXT_LABEL); a publish names it as the base.
                public static long job_save_content_id = 0;
                public static long creator_quit_flag = 0;
                public static long OFFSET_current_creator_worker_offset_menu = 0x0;
                public static long OFFSET_current_creator_worker_offset_test_state = 0x0;
                public static long OFFSET_current_creator_worker_pos = 0x0;
                public static long OFFSET_current_creator_cam_heading_survival = 0x0;
                public static long OFFSET_current_creator_cam_heading_race = 0x0;
                public static long OFFSET_current_creator_cam_heading_dm = 0x0;
                public static long OFFSET_current_creator_cam_heading_capture = 0x0;
                public static long OFFSET_current_creator_cam_heading_lts = 0x0;
                public static long OFFSET_current_creator_cam_heading_mission = 0x0;
                public static long OFFSET_current_creator_cam_heading_offset = 0x0;
                public static long OFFSET_current_creator_pre_survival = 0x0;
                public static long OFFSET_current_creator_pre_race = 0x0;
                public static long OFFSET_current_creator_pre_dm = 0x0;
                public static long OFFSET_current_creator_pre_capture = 0x0;
                public static long OFFSET_current_creator_pre_lts = 0x0;
                public static long OFFSET_current_creator_pre_mission = 0x0;
                public static long OFFSET_current_creator_pre_test1 = 0x0;
                public static long OFFSET_current_creator_pre_test2 = 0x0;
                public static long OFFSET_current_creator_pre_category_num = 0x0;
                public static long OFFSET_current_creator_pre_alignment = 0x0;
                public static long OFFSET_current_creator_placement_race = 0x0;
                public static long OFFSET_current_creator_placement_lts = 0x0;
                public static long OFFSET_current_creator_placement_mission = 0x0;
                public static long OFFSET_current_creator_placement_capture = 0x0;
                public static long OFFSET_current_creator_placement_dm = 0x0;
                public static long OFFSET_current_creator_placement_survival = 0x0;
                public static long OFFSET_current_creator_placement_display = 0x0;
                public static long OFFSET_current_creator_placement_template_objects = 0x0;
                public static long OFFSET_precise_template_category = 0x0;
                public static long OFFSET_precise_menu_advanced = 0x0;
                public static long OFFSET_precise_menu_position = 0x0;
                public static long OFFSET_precise_menu_rotation = 0x0;
                public static long OFFSET_current_creator_pre_previous_menu = 0x0;
                public static long OFFSET_current_creator_pre_current_menu = 0x0;
                public static long OFFSET_current_creator_pre_visgroups = 0x0;
                public static long OFFSET_current_creator_test_survival = 0x0;
                public static long OFFSET_current_creator_test_race = 0x0;
                public static long OFFSET_current_creator_test_capture = 0x0;
                public static long OFFSET_current_creator_test_lts = 0x0;
                // fm_lts_creator's camera struct: f_2 is where the fly camera is rebuilt after a test.
                public static long OFFSET_current_creator_cam_lts = 0x0;
                // fm_lts_creator: 1 from the test start until the creator is back; and 1 once the
                // creator has seen the mission controller end (it then waits for the session to end).
                public static long OFFSET_current_creator_test_running_lts = 0x0;
                public static long OFFSET_current_creator_test_ended_lts = 0x0;
                // The creator hub script ("creator"): its menu stage, 6 = quit (sky swoop up, start the transition, clean up).
                public static long OFFSET_creator_hub_stage = 0x0;
                // g_bBringUpMPHud (TRIGGER_TRANSITION_MENU_ACTIVE): selector starts maintransition when it is set.
                public static long OFFSET_transition_menu_trigger = 0x0;
                public static long OFFSET_current_creator_test_mission = 0x0;
                public static long OFFSET_current_creator_refresh_lts = 0x0;
                public static long OFFSET_current_creator_refresh_mission = 0x0;
                public static long OFFSET_current_creator_refresh_capture = 0x0;
                public static long OFFSET_current_creator_refresh_race = 0x0;
                public static long OFFSET_current_creator_refresh_survival = 0x0;
                public static long OFFSET_current_creator_refresh_dm = 0x0;


                public static long todhr = 0;
                public static long todmn = 0;
                public static long testcomplete = 0;
                // The creators set it to end a running test (their "Exit test" prompt); the controller then fades out and quits.
                public static long endtest = 0;
                public static long dec = 0;
                public static long nm = 0;
                public static long start = 0;
                public static long cordmbs = 0;
                public static long turammo = 0;
                public static long turgudm = 0;
                public static long iplyli = 0;
                public static long teamvbs = 0;
                public static long irbs = 0;
                public static long irbs2 = 0;
                public static long irbs3 = 0;
                public static long irbs4 = 0;
                public static long irbs5 = 0;
                public static long irbs6 = 0;
                public static long irbs7 = 0;
                public static long irbs8 = 0;
                public static long irbs9 = 0;
                public static long irbs10 = 0;
                public static long irbs11 = 0;
                public static long irbs12 = 0;
                public static long irbs13 = 0;
                public static long irbs14 = 0;
                public static long irbs_NEXT = 0;
                public static long tmbts = 0;
                public static long tmbt2 = 0;
                public static long tmbt3 = 0;
                public static long tmbt4 = 0;
                public static long scene = 0;
                public static long cam = 0;
                public static long camp = 0;
                public static long camh = 0;
                public static long camf = 0;
                public static long xpr = 0;
                public static long cshr = 0;
                public static long ltm = 0;
                public static long ctsc = 0;
                public static long mrd = 0;
                public static long type = 0;
                public static long subtype = 0;
                public static long ngjob = 0;
                public static long racetype = 0;
                public static long alttype = 0;
                public static long endtype = 0;
                public static long photo = 0;
                public static long phpo = 0;
                public static long adverm = 0;
                public static long twrst = 0;
                public static long iplop = 0;
                public static long iplop2 = 0;
                public static long intop = 0;
                public static long intop2 = 0;
                public static long intop3 = 0;
                public static long rloft = 0;
                public static long rloftv = 0;
                public static long teamv = 0;
                public static long tehlh = 0;
                public static long tehrn = 0;
                public static long tvmt = 0;
                public static long tvma = 0;
                public static long tvmac = 0;
                public static long tvBomb = 0;
                public static long tvmet = 0;
                public static long tvmspoil = 0;
                public static long tvpm = 0;
                public static long tvnc = 0;
                public static long csttn = 0;
                public static long tenms = 0;
                public static long mrtl = 0;
                public static long blmpmsg = 0;
                public static long tblpv1 = 0;
                public static long tblpv2 = 0;
                public static long tblpv3 = 0;
                public static long tblpv4 = 0;
                public static long gear = 0;
                public static long gear_NEXT = 0;
                public static long bla = 0;
                public static long sia = 0;
                public static long inv = 0;
                public static long inv2 = 0;
                public static long inv3 = 0;
                public static long inv4 = 0;
                public static long invsw = 0;
                public static long minv = 0;
                public static long minv2 = 0;
                public static long minv3 = 0;
                public static long minv4 = 0;
                public static long inv_mm = 0;
                public static long inv_mm_team = 0;
                public static long inv_mm_rule = 0;
                public static long inv_mm2_team = 0;
                public static long inv_mm2_rule = 0;
                public static long teambal = 0;
                public static long clrovr = 0;
                public static long nrl = 0;
                public static long plyl = 0;
                public static long plvrl = 0;
                public static long numpt = 0;
                public static long tnum = 0;
                public static long min = 0;
                public static long num = 0;
                public static long mnumpt = 0;
                public static long mtnum = 0;
                public static long vsbsout = 0;
                public static long vsclout = 0;
                public static long vsthout = 0;
                public static long vshwout = 0;
                public static long vsenout = 0;
                public static long vstgout = 0;
                public static long vsdfstc = 0;
                public static long charcon = 0;
                public static long rlopt = 0;
                public static long teamrvc = 0;
                public static long teamrvcs = 0;
                public static long boud = 0;
                public static long mts = 0;
                public static long mslr = 0;
                public static long mcvbs = 0;
                public static long patm = 0;
                public static long bla2 = 0;
                public static long bnd2 = 0;
                public static long vehrsp = 0;
                public static long fail = 0;
                public static long fail_txt = 0;
                public static long pcbd = 0;
                public static long trel = 0;
                public static long trrt = 0;
                public static long tmt = 0;
                public static long tms = 0;
                public static long nxtrulb = 0;
                public static long ttime = 0;
                // Per-rule options of the Mission Creator's objective menu (RuleOptions).
                public static long rl_radar = 0;
                public static long rl_nwep = 0;
                public static long rl_heli = 0;
                public static long rl_chase = 0;
                public static long rl_aggro = 0;
                public static long rl_block = 0;
                public static long rl_score = 0;
                public static long rl_dod = 0;
                public static long rl_lout = 0;
                public static long rl_lreq = 0;
                public static long rl_gcunit = 0;
                public static long rl_gcmax = 0;
                public static long rl_gcrdelay = 0;
                public static long rl_gcdelay = 0;
                public static long rl_gcmid = 0;
                public static long rl_hudcol = 0;
                public static long rl_wdelay = 0;
                public static long rl_wlvl = 0;
                public static long rl_wlvlx = 0;
                public static long rl_wtrig1 = 0;
                public static long rl_wtrig2 = 0;
                public static long rl_mtime = 0;
                public static long rl_moc = 0;
                public static long rl_deht = 0;
                public static long rl_opl = 0;
                public static long rl_oplbs = 0;
                public static long rl_flset = 0;
                public static long rl_flclr = 0;
                public static long rl_flmset = 0;
                public static long rl_flmclr = 0;
                public static long rl_fllimit = 0;
                public static long rl_boc = 0;
                public static long rl_gcblock = 0;
                public static long rl_bnd = 0;
                public static long rl_flset_NEXT = 0;
                public static long rl_flclr_NEXT = 0;
                public static long rl_flmset_NEXT = 0;
                public static long rl_flmclr_NEXT = 0;
                public static long rl_fllimit_NEXT = 0;
                public static long rl_bnd_NEXT = 0;
                public static long teamfail = 0;
                public static long rulelist = 0;
                public static long rulelist_count = 0;
                public static long rulelist_NEXT = 0;
                public static long rulelist_rule_NEXT = 0;
                public static long numRounds = 0;
                public static long weth = 0;
                public static long tod = 0;
                public static long traf = 0;
                public static long inumbnc = 0;
                public static long casCol = 0;
                public static long casPat = 0;
                public static long casArc = 0;
                public static long arnTh = 0;
                public static long arnTy = 0;
                public static long arnLi = 0;
                public static long newausc = 0;
                public static long ausc = 0;
                public static long musx = 0;
                public static long apeds = 0;
                public static long vdm = 0;
                public static long time = 0;    // time limit, LOB_DURATION_ index (5 ... 60 minutes)
                public static long score = 0;   // target score, LOB_TARG_KIL_ index in deathmatch
                public static long fxc = 0;     // forced camera: 0 none, 1 first person, 2 third person
                public static long mam = 0;     // aim mode, FMMC_MAM_ index
                public static long geard = 0;
                public static long itsms = 0;
                public static long dtn = 0;
                public static long disar = 0;
                public static long cposr = 0;
                public static long cpopr = 0;
                public static long cpohr = 0;
                public static long cporv = 0;
                public static long vss = 0;
                public static long shdtxt = 0;
                public static long minspd = 0;
                public static long mspdlp = 0;
                public static long mspdsv = 0;
                public static long fsdtmr = 0;
                public static long mspdmx = 0;
                public static long teamrvp = 0;
                public static long inpts = 0;
                public static long player_number = 0;
                // Spawn points (JSON "ene"), SpawnPoints.cs.
                public static class SpawnPoints
                {
                    public static long number = 0;
                    public static long loc = 0;
                    public static long head = 0;
                    public static long team = 0;
                    public static long teams = 0;
                    public static long spmr = 0;
                    public static long NEXT = 0;
                }
                public static long player_loc = 0;
                public static long player_head = 0;
                public static long player_bit = 0;
                public static long player_veh = 0;
                public static long player_seat = 0;
                public static long player_team = 0;
                public static long player_ttm = 0;
                public static long player_tspr = 0;
                public static long player_lcet = 0;
                public static long player_lcid = 0;
                public static long player_pvhead = 0;
                public static long player_tars = 0;
                public static long player_vfrs = 0;
                public static long player_vfre = 0;
                public static long player_ty = 0;
                public static long player_as = 0;
                public static long player_qu = 0;
                public static long player_gg = 0;
                public static long player_ar = 0;
                public static long bmmxh = 0;
                public static long bmspm = 0;
                public static long bmsjd = 0;
                public static long bmstd = 0;
                public static long bmhrgn = 0;
                public static long bmmdm = 0;
                public static long beast_next = 0;
                public static long tmvhp = 0;
                public static long teamrvbh = 0;
                public static long tmvds = 0;
                public static long rcp_rule = 0;
                public static long rcp_rule_NEXT = 0;
                public static long rcp_pos = 0;
                public static long rcp_pos_team_NEXT = 0;
                public static long rcp_pos_cp_NEXT = 0;
                public static long rcp_head = 0;
                public static long rcp_head_team_NEXT = 0;
                public static long rcp_head_cp_NEXT = 0;
                public static long rcp_time = 0;
                public static long rcp_time_NEXT = 0;
                public static long rcp_test = 0;
                public static long rcp_restart = 0;
                public static long rcp_keep_pos = 0;
                public static long rcp_minrole = 0;
                public static long rcp_minrole_NEXT = 0;
                public static long bdprt = 0;
                public static long bdpst = 0;
                public static long phone_state = 0;
                public static long txt0 = 0;
                public static long txt_NEXT = 0;
                public static long txt1 = 0;
                public static long txt2 = 0;
                public static long txt_blip = 0;
                public static long txt_target = 0;
                public static long txt_targets = 0;
                public static long mf_ped_spawn = 0;
                public static long mf_ped_hbr = 0;
                public static long mf_ped_o = 0;
                public static long mf_ped_d = 0;
                public static long mf_ped_cln = 0;
                public static long mf_veh_spawn = 0;
                public static long mf_veh_hbr = 0;
                public static long mf_veh_drs = 0;
                public static long mf_veh_o = 0;
                public static long mf_veh_d = 0;
                public static long mf_veh_cln = 0;
                public static long mf_obj_spawn = 0;
                public static long mf_obj_hbr = 0;
                public static long mf_obj_drs = 0;
                public static long mf_obj_mf = 0;
                public static long mf_obj_o = 0;
                public static long mf_obj_d = 0;
                public static long mf_obj_cln = 0;
                public static long mf_prop_spawn = 0;
                public static long mf_prop_slide = 0;
                public static long mf_dyn_spawn = 0;
                public static long mf_dyn_cln = 0;
                public static long mf_weap_spawn = 0;
                public static long mf_door = 0;
                public static long mf_zone_on = 0;
                public static long mf_zone_off = 0;
                public static long NEXT_txt = 0;
                public static long tstrt = 0;
                // Rule presets (OFFSET_rp_*): field number -> offset; "teambits1/2", "f2389" and
                // their strides by name. Filled by OffsetLoader, used by RulePresets.
                public static Dictionary<string, long> RulePreset = new Dictionary<string, long>();
                public static long next_settings = 0;
                public static long team_NEXT_settings = 0;
                public static long team_NEXT = 0;
                public static long dtmp = 0;
                public static long dtmp2 = 0;
                public static long dtmp3 = 0;
                public static long ptint = 0;
                public static long pptint = 0;
                public static long tsc = 0;
                public static long mcry = 0;
                public static long mcstr = 0;
                public static long mcsrm = 0;
                public static long mcmp = 0;
                public static long ivm = 0;
                public static long wchg = 0;
                public static long fkwl = 0;
                public static long fiispr = 0;
                public static long itvsd = 0;
                public static long itved = 0;
                public static long dpos = 0;
                public static long dozn = 0;        // per team and rule int[3]: Mission Creator drop-off zones
                public static long dozn_NEXT = 0;
                public static long dpos2 = 0;
                public static long dpost = 0;
                public static long drpr = 0;
                public static long drph = 0;
                public static long dlcrel = 0;
                // Seconds as Ruiner 2000 / Ramp Buggy after a vehicle pickup (vwp15, vwp16); 0 turns back at once.
                public static long vwp15 = 0;
                public static long vwp16 = 0;
                public static long abits = 0;
                public static long sdobs = 0;
                public static long edobs = 0;
                public static long dogps = 0;
                public static long bfm = 0;
                public static long rcvs = 0;
                public static long tmtsr = 0;
                public static long tmrph = 0;
                public static long tmrph_NEXT = 0;
                public static long spar = 0;
                public static long nrcid = 0;
                public static long nrmtt = 0;
                public static long nrcid_NEXT = 0;
                public static long chksfx = 0;
                public static long alrtLocal = 0;
                public static long creator_end = 0;
                public static long armr = 0;
                public static long gbtp = 0;
                public static long gbnum = 0;
                public static long gbcol = 0;
                public static long gbdel = 0;
                public static long gbmax = 0;
                public static long gbfnr = 0;
                public static long gacc = 0;
                public static long gbat = 0;
                public static long gbv1 = 0;
                public static long gbv2 = 0;
                public static long gbaw = 0;
                public static long rsgng = 0;
                public static long ppk = 0;
                public static long current_team_test = 0;
                public static long eoid = 0;
                public static long eoet = 0;
                public static long eoir = 0;
                public static long eoep = 0;
                public static long optbs = 0;
                public static long mcpbs1 = 0;
                public static long mcpbs2 = 0;
                public static long mcpbs3 = 0;
                public static long mcobs = 0;
                public static long mcpbs = 0;       // per team int[3]: actors mission critical "Yes"
                public static long mcpbs_NEXT = 0;
                public static long rpgbs1 = 0;
                public static long rpgbs2 = 0;
                public static long rpgbs3 = 0;
                public static long mcgbs1 = 0;
                public static long mcgbs2 = 0;
                public static long mcgbs3 = 0;
                public static long stpos = 0;
                public static long pol = 0;
            }
        }

        public class Editor
        {
            public static List<string> csttn_values = new List<string>();
            public static List<int> tmt_values = new List<int>();
            public static List<string> prop_boostspd = new List<string>();
            public static List<string> prop_model_booster = new List<string>();
            public static List<string> prop_model_slowdown = new List<string>();
            public static List<string> prop_model_centitydef_whitelist = new List<string>();
            public static List<string> prop_model_stunt_with_color_option = new List<string>();
            public static List<string> prop_model_blacklisted = new List<string>();
            // Models a capture object keeps when a job loads; others become prop_security_case_01.
            public static List<string> capture_object_models = new List<string>();
            // Pickup types a weapon keeps when a job loads; others become a pistol (marksman rifle: sniper rifle).
            public static List<string> weapon_pickup_models = new List<string>();
            // IS_PROP_A_RACE_ONLY_PROP: outside races a loaded job gets these as the fence.
            public static List<string> prop_model_raceonly = new List<string>();
            public static List<string> dprop_model_activationtimer = new List<string>();

            public static List<ScrPatches> ScrPatches = new List<ScrPatches>();
            public static List<ScrPatches> ScrPatchesDev = new List<ScrPatches>();

            public static List<Prop> PropList = new List<Prop>();
            public static List<string> PropCategories = new List<string>();
            public static List<int> PropListID = new List<int>();

            private static Dictionary<int, Prop> _propsByModel;
            private static List<Prop> _propsByModelOf;
            private static int _propsByModelCount;

            /// <summary>The first prop list entry of a model, null when unknown.</summary>
            public static Prop FindProp(int model)
            {
                // Built again when the list is replaced or grows (special props are added after load).
                if (_propsByModel == null || !ReferenceEquals(_propsByModelOf, PropList) || _propsByModelCount != (PropList?.Count ?? 0))
                {
                    var map = new Dictionary<int, Prop>();
                    foreach (Prop p in PropList ?? new List<Prop>())
                        if (p != null && !string.IsNullOrEmpty(p.Native) && !map.ContainsKey(p.Integer))
                            map[p.Integer] = p;
                    _propsByModel = map;
                    _propsByModelOf = PropList;
                    _propsByModelCount = PropList?.Count ?? 0;
                }
                return _propsByModel.TryGetValue(model, out Prop prop) ? prop : null;
            }

            public static List<Vehicle> VehList = new List<Vehicle>();
            public static List<string> VehCategories = new List<string>();
            public static List<int> VehListID = new List<int>();

            public static List<Weapon> WeaponList = new List<Weapon>();
            public static List<string> WeaponCategories = new List<string>();
            public static List<int> WeaponListID = new List<int>();

            public static List<Actor> ActorList = new List<Actor>();

            public static readonly string[] Variation_Apocalypse = new[] { "Apocalypse 1", "Apocalypse 2", "Apocalypse 3", "Apocalypse 4", "Apocalypse 5", "Apocalypse 6", "Apocalypse 7", "Apocalypse 8", "Apocalypse 9", "Apocalypse 10", "Apocalypse 11", "Apocalypse 12" };
            public static readonly string[] Variation_Future_Shock = new[] { "Future Shock 1", "Future Shock 2", "Future Shock 3", "Future Shock 4", "Future Shock 5", "Future Shock 6", "Future Shock 7", "Future Shock 8", "Future Shock 9", "Future Shock 10" };
            public static readonly string[] Variation_Nightmare = new[] { "Nightmare 1", "Nightmare 2", "Nightmare 3", "Nightmare 4", "Nightmare 5", "Nightmare 6", "Nightmare 7", "Nightmare 8", "Nightmare 9", "Nightmare 10" };
            public static readonly string[] Arena_Variations = new[] { "Apocalypse", "Future Shock", "Nightmare" };
            public static readonly string[] Variation_Time = new[] { "Atlantis", "Evening", "Hell", "Midday", "Morning", "Night", "Saccharine", "Sandstorm", "Storm", "Toxic" };

            public static int TransformVehiclesCount = 12;
            public static IEnumerable<int> TransformVehicles = Enumerable.Range(1, TransformVehiclesCount);
            public static readonly ObservableCollection<string> Vehiclenames = new ObservableCollection<string>(new[] { "adder", "airbus", "airtug", "akula", "akuma", "aleutian", "alkonost", "alpha", "alphaz1", "ambulance", "annihilator", "annihilator2", "apc", "arbitergt", "ardent", "armytanker", "armytrailer", "armytrailer2", "asbo", "asea", "asea2", "asterope", "asterope2", "astron", "astron2", "autarch", "avarus", "avenger", "avenger2", "avenger3", "avenger4", "avisa", "bagger", "baletrailer", "baller", "baller2", "baller3", "baller4", "baller5", "baller6", "baller7", "baller8", "banshee", "banshee2", "barracks", "barracks2", "barracks3", "barrage", "bati", "bati2", "beast", "benson", "benson2", "besra", "bestiagts", "bf400", "bfinjection", "biff", "bifta", "bison", "bison2", "bison3", "bjxl", "blade", "blazer", "blazer2", "blazer3", "blazer4", "blazer5", "blimp", "blimp2", "blimp3", "blista", "blista2", "blista3", "bmx", "boattrailer", "bobcatxl", "bodhi2", "bombushka", "boor", "boxville", "boxville2", "boxville3", "boxville4", "boxville5", "boxville6", "brawler", "brickade", "brickade2", "brigham", "brioso", "brioso2", "brioso3", "broadway", "bruiser", "bruiser2", "bruiser3", "brutus", "brutus2", "brutus3", "btype", "btype2", "btype3", "buccaneer", "buccaneer2", "buffalo", "buffalo2", "buffalo3", "buffalo4", "buffalo5", "bulldozer", "bullet", "burrito", "burrito2", "burrito3", "burrito4", "burrito5", "bus", "buzzard", "buzzard2", "cablecar", "caddy", "caddy2", "caddy3", "calico", "camper", "caracara", "caracara2", "carbonizzare", "carbonrs", "cargobob", "cargobob2", "cargobob3", "cargobob4", "cargoplane", "cargoplane2", "casco", "cavalcade", "cavalcade2", "cavalcade3", "cerberus", "cerberus2", "cerberus3", "champion", "cheburek", "cheetah", "cheetah2", "chernobog", "chimera", "chino", "chino2", "cinquemila", "cliffhanger", "clique", "clique2", "club", "coach", "cog55", "cog552", "cogcabrio", "cognoscenti", "cognoscenti2", "comet2", "comet3", "comet4", "comet5", "comet6", "comet7", "conada", "conada2", "contender", "coquette", "coquette2", "coquette3", "coquette4", "corsita", "coureur", "cruiser", "crusader", "cuban800", "cutter", "cyclone", "cyclone2", "cypher", "daemon", "daemon2", "deathbike", "deathbike2", "deathbike3", "defiler", "deity", "deluxo", "deveste", "deviant", "diablous", "diablous2", "dilettante", "dilettante2", "dinghy", "dinghy2", "dinghy3", "dinghy4", "dinghy5", "dloader", "docktrailer", "docktug", "dodo", "dominator", "dominator2", "dominator3", "dominator4", "dominator5", "dominator6", "dominator7", "dominator8", "dominator9", "dorado", "double", "drafter", "draugur", "drifteuros", "driftfr36", "driftfuto", "driftjester", "driftremus", "drifttampa", "driftyosemite", "driftzr350", "dubsta", "dubsta2", "dubsta3", "dukes", "dukes2", "dukes3", "dump", "dune", "dune2", "dune3", "dune4", "dune5", "duster", "dynasty", "elegy", "elegy2", "ellie", "emerus", "emperor", "emperor2", "emperor3", "enduro", "entity2", "entity3", "entityxf", "esskey", "eudora", "euros", "everon", "everon2", "exemplar", "f620", "faction", "faction2", "faction3", "fagaloa", "faggio", "faggio2", "faggio3", "faggion", "fbi", "fbi2", "fcr", "fcr2", "felon", "felon2", "feltzer2", "feltzer3", "firetruk", "fixter", "flashgt", "flatbed", "fmj", "foot", "forklift", "formula", "formula2", "fq2", "fr36", "freecrawler", "freight", "freightcar", "freightcar2", "freightcont1", "freightcont2", "freightgrain", "freighttrailer", "frogger", "frogger2", "fugitive", "furia", "furoregt", "fusilade", "futo", "futo2", "gargoyle", "gauntlet", "gauntlet2", "gauntlet3", "gauntlet4", "gauntlet5", "gauntlet6", "gb200", "gburrito", "gburrito2", "glendale", "glendale2", "gp1", "graintrailer", "granger", "granger2", "greenwood", "gresley", "growler", "gt500", "guardian", "habanero", "hakuchou", "hakuchou2", "halftrack", "handler", "hauler", "hauler2", "havok", "hellion", "hermes", "hexer", "hotknife", "hotring", "howard", "hunter", "huntley", "hustler", "hydra", "ignus", "ignus2", "imorgon", "impaler", "impaler2", "impaler3", "impaler4", "impaler5", "impaler6", "imperator", "imperator2", "imperator3", "inductor", "inductor2", "infernus", "infernus2", "ingot", "innovation", "insurgent", "insurgent2", "insurgent3", "intruder", "issi2", "issi3", "issi4", "issi5", "issi6", "issi7", "issi8", "italigtb", "italigtb2", "italigto", "italirsx", "iwagen", "jackal", "jb700", "jb7002", "jester", "jester2", "jester3", "jester4", "jet", "jetmax", "journey", "journey2", "jubilee", "jugular", "kalahari", "kamacho", "kanjo", "kanjosj", "khamelion", "khanjali", "komoda", "kosatka", "krieger", "kuruma", "kuruma2", "l35", "landstalker", "landstalker2", "lazer", "le7b", "lectro", "lguard", "limo2", "lm87", "locust", "longfin", "lurcher", "luxor", "luxor2", "lynx", "mamba", "mammatus", "manana", "manana2", "manchez", "manchez2", "manchez3", "marquis", "marshall", "massacro", "massacro2", "maverick", "menacer", "mesa", "mesa2", "mesa3", "metrotrain", "michelli", "microlight", "miljet", "minitank", "minivan", "minivan2", "mixer", "mixer2", "mogul", "molotok", "monroe", "monster", "monster3", "monster4", "monster5", "monstrociti", "moonbeam", "moonbeam2", "mower", "mule", "mule2", "mule3", "mule4", "mule5", "nebula", "nemesis", "neo", "neon", "nero", "nero2", "nightblade", "nightshade", "nightshark", "nimbus", "ninef", "ninef2", "nokota", "novak", "omnis", "omnisegt", "openwheel1", "openwheel2", "oppressor", "oppressor2", "oracle", "oracle2", "osiris", "outlaw", "packer", "panthere", "panto", "paradise", "paragon", "paragon2", "pariah", "patriot", "patriot2", "patriot3", "patrolboat", "pbus", "pbus2", "pcj", "penetrator", "penumbra", "penumbra2", "peyote", "peyote2", "peyote3", "pfister811", "phantom", "phantom2", "phantom3", "phoenix", "picador", "pigalle", "polgauntlet", "police", "police2", "police3", "police4", "police5", "policeb", "policeold1", "policeold2", "policet", "polmav", "pony", "pony2", "postlude", "pounder", "pounder2", "powersurge", "prairie", "pranger", "predator", "premier", "previon", "primo", "primo2", "proptrailer", "prototipo", "pyro", "r300", "radi", "raiden", "raiju", "raketrailer", "rallytruck", "rancherxl", "rancherxl2", "rapidgt", "rapidgt2", "rapidgt3", "raptor", "ratbike", "ratel", "ratloader", "ratloader2", "rcbandito", "reaper", "rebel", "rebel2", "rebla", "reever", "regina", "remus", "rentalbus", "retinue", "retinue2", "revolter", "rhapsody", "rhinehart", "rhino", "riata", "riot", "riot2", "ripley", "rocoto", "rogue", "romero", "rrocket", "rt3000", "rubble", "ruffian", "ruiner", "ruiner2", "ruiner3", "ruiner4", "rumpo", "rumpo2", "rumpo3", "ruston", "s80", "s95", "sabregt", "sabregt2", "sadler", "sadler2", "sanchez", "sanchez2", "sanctus", "sandking", "sandking2", "savage", "savestra", "sc1", "scarab", "scarab2", "scarab3", "schafter2", "schafter3", "schafter4", "schafter5", "schafter6", "schlagen", "schwarzer", "scorcher", "scramjet", "scrap", "seabreeze", "seashark", "seashark2", "seashark3", "seasparrow", "seasparrow2", "seasparrow3", "seminole", "seminole2", "sentinel", "sentinel2", "sentinel3", "sentinel4", "serrano", "seven70", "shamal", "sheava", "sheriff", "sheriff2", "shinobi", "shotaro", "skylift", "slamtruck", "slamvan", "slamvan2", "slamvan3", "slamvan4", "slamvan5", "slamvan6", "sm722", "sovereign", "specter", "specter2", "speeder", "speeder2", "speedo", "speedo2", "speedo4", "speedo5", "squaddie", "squalo", "stafford", "stalion", "stalion2", "stanier", "starling", "stinger", "stingergt", "stingertt", "stockade", "stockade3", "stratum", "streamer216", "streiter", "stretch", "strikeforce", "stromberg", "stryder", "stunt", "submersible", "submersible2", "sugoi", "sultan", "sultan2", "sultan3", "sultanrs", "suntrap", "superd", "supervolito", "supervolito2", "surano", "surfer", "surfer2", "surfer3", "surge", "swift", "swift2", "swinger", "t20", "taco", "tahoma", "tailgater", "tailgater2", "taipan", "tampa", "tampa2", "tampa3", "tanker", "tanker2", "tankercar", "taxi", "technical", "technical2", "technical3", "tempesta", "tenf", "tenf2", "terbyte", "terminus", "tezeract", "thrax", "thrust", "thruster", "tigon", "tiptruck", "tiptruck2", "titan", "toreador", "torero", "torero2", "tornado", "tornado2", "tornado3", "tornado4", "tornado5", "tornado6", "toro", "toro2", "toros", "tourbus", "towtruck", "towtruck2", "tr2", "tr3", "tr4", "tractor", "tractor2", "tractor3", "trailerlarge", "trailerlogs", "trailers", "trailers2", "trailers3", "trailers4", "trailersmall", "trailersmall2", "trash", "trash2", "trflat", "tribike", "tribike2", "tribike3", "trophytruck", "trophytruck2", "tropic", "tropic2", "tropos", "tug", "tula", "tulip", "tulip2", "turismo2", "turismo3", "turismor", "tvtrailer", "tyrant", "tyrus", "utillitruck", "utillitruck2", "utillitruck3", "vacca", "vader", "vagner", "vagrant", "valkyrie", "valkyrie2", "vamos", "vectre", "velum", "velum2", "verlierer2", "verus", "vestra", "vetir", "veto", "veto2", "vigero", "vigero2", "vigero3", "vigilante", "vindicator", "virgo", "virgo2", "virgo3", "virtue", "viseris", "visione", "vivanite", "volatol", "volatus", "voltic", "voltic2", "voodoo", "voodoo2", "vortex", "vstr", "warrener", "warrener2", "washington", "wastelander", "weevil", "weevil2", "windsor", "windsor2", "winky", "wolfsbane", "xa21", "xls", "xls2", "yosemite", "yosemite2", "yosemite3", "youga", "youga2", "youga3", "youga4", "z190", "zeno", "zentorno", "zhaba", "zion", "zion2", "zion3", "zombiea", "zombieb", "zorrusso", "zr350", "zr380", "zr3802", "zr3803", "ztype" });

            private static Dictionary<int, string> _vehicleNamesByHash;

            /// <summary>The model name ("adder") of a vehicle hash, null when unknown.</summary>
            public static string VehicleName(int hash)
            {
                // Built once: the worker looks names up every tick, and hashing all ~800 names per
                // lookup made the vehicle and actor pages slow.
                if (_vehicleNamesByHash == null)
                {
                    var map = new Dictionary<int, string>();
                    foreach (string name in Vehiclenames)
                    {
                        int h = unchecked((int)Functions.joaat(name));
                        if (!map.ContainsKey(h))
                            map[h] = name;
                    }
                    _vehicleNamesByHash = map;
                }
                return _vehicleNamesByHash.TryGetValue(hash, out string found) ? found : null;
            }

            public static readonly string[] PropColor = new[] { "Default", "Murica (America)", "Red", "Blue", "Purple", "Black", "White", "Gray", "Yellow", "Orange", "Green", "Pink", "Racing", "Black & Yellow", "Orange & Blue", "Green & Yellow", "Pink & Gray" };
            public static readonly string[] PropBoostSpd = new[] { "Weak", "Normal", "Strong", "Extra Strong", "Ultra Strong" };

            public static readonly string[] rvc = new[] { "None", "Black", "Black Poly", "Silver", "Gunmetal", "Matte Light Gray", "White", "Red", "Matt Dark Red", "Matte Orange", "Matte Yellow", "Dark Green", "Green", "Gasoline Green", "Blue Poly", "Dark Blue", "Blue", "Yellow", "Race Yellow", "Sandy Brown", "Gold", "Bronze", "Hot Pink", "Pfister Pink", "Salmon Pink", "Bright Purple", "Schafter Purple", "Lime Green", "Bright Green", "Ultra Blue", "Grace Red", "Cabernet Red", "Orange", "Bright Orange", "Matte Black", "Matte Gray", "Matte Ice White", "Matte Blue", "Matte Red", "Matte Green", "Matte Lime Green", "Matte Schafter Purple", "Matte Dark Earth", "Matte Desert Tan", "Brushed Steel", "Brushed Aluminum", "Brushed Gold", "Chrome" };
            public static readonly int[] window_value = new[] { -1, 0, 1, 2, 3 };
            // Values -1..3: -1 leaves the tint alone, 0 is no tint, 3 is limo (pure black).
            public static readonly string[] window_name = new[] { "Default", "None", "Light Smoke", "Dark Smoke", "Limo" };

            public static int[] iplopArray = { };
            public static string jobdata;
            public static bool vdm = false;


            public static bool MPropsInitialized = false;
            public static List<ModdedPropSource> ModdedPropSources { get; } = new List<ModdedPropSource>
            {
                new ModdedPropSource("fm_race_creator", "Race"),
                new ModdedPropSource("fm_lts_creator", "LTS"),
                new ModdedPropSource("fm_deathmatch_creator", "Deathmatch"),
                new ModdedPropSource("fm_capture_creator", "Capture"),
                new ModdedPropSource("fm_survival_creator", "Survival")
            };

            public static readonly string moddedpropson = "58E264AC,8791883B,B467C540,4A03746E,0BD8BDA0,745F3383,4C70C83E,B39B99E2,F6FE2EF1,1A2FCEB6,20F32B15,8ACED9EC,DF9841D7,C42C019A,8F2D17AA,8973A868,B4978950,A2E165E4,14E3D6EB,97A58869,1076D97B,36393EA8,73268708,DB69770D,C2BC19CD,4DB7E514,8E8C7A5B,9C762726,5A1A1BD9,D3406E34,07121AC4,42C280E4,5853974F,0426F46E,7A6450F5,ED6065BC,B8D1885F,B6A56F76,9100EA55,D44295DD,FFD7D47D,C3F13FCC,B2CB4D2A,BAFBD223,CAF48C6C,D322A87F,6D9874A0,0C348391,C54C0CD2,26E15E59,28B0CD93,367E07F0,B92C6FA7,B1E5EDC9,3159696B,5376930C,A4D4093E,FAF5AA0C,7EA4A671,6D496CC1,F20B1BDD,662C9D2C,708D300F,9D536896,08DA1C0E,9058A753";
            public static readonly string moddedpropsoff = "2E7C9A23,7C3C9BEA,A085E47C,5687D081,3EA83D4D,306BE0C4,B34BC429,45DFEF67,295B365E,18C49531,B6CACC47,F7752D66,BB188579,4C30B8CF,F724026D,09DDA7E0,65DCD413,6D51EECB,1F319BE4,50C22184,B87E6DE1,E15CA04A,2DA13CC7,DE469BCF,ACF07F3A,CE14C182,7E86A267,B1A00899,7B9FAAA0,A105F56C,8FE85331,8F12D266,A56CFF1A,723E18BD,C7EDC41F,46A74190,D783C7C7,FF374A2B,A1E58F89,BB9B09AC,40D23ECE,7DA7C387,B5DD1656,C689B79B,05972FB1,4ED9C235,B9C69815,CC003C88,1649D11A,673AB38B,532B112B,6558B586,1FCA2A6A,7C9F3E0C,CA0958DF,D84B7563,575CF388,25A7101D,BF741865,09882DA0,2929EE13,2E4DF59F,F676077C,F79A0AF4,292C078E,4C0D000B";
            public static readonly string[] weaponactorArray = new[] { "1B06D571", "13532244", "2BE6766B", "BFEFFF6D", "AF113F99", "9D07F764", "7FD62962", "1D073A89", "7846A318", "05FC3C11", "0C472FE2", "A284510B", "B1CA77B1", "42BF8A85", "99B507EA", "958A4A8F", "A2719263", "DB1AA450", "93E220BD", "2C3731D9", "24B17070", "BA45E8B8", "83BF0278", "84BD7BFD", "4E875F73", "19044EE0", "C0A3098D", "7F229F94", "3AABBBAA", "9D61E50F", "E284C527", "EFE7E2DF", "0A3D4D34" };
            public static readonly string[] ActorWeaponNamesSorted = new[] { "ADVANCEDRIFLE", "ASSAULTRIFLE", "ASSAULTSHOTGUN", "ASSAULTSMG", "BAT", "BULLPUPRIFLE", "BULLPUPSHOTGUN", "CARBINERIFLE", "COMBATMG", "COMBATPDW", "CROWBAR", "GRENADE", "GRENADELAUNCHER", "HAMMER", "HEAVYSHOTGUN", "HEAVYSNIPER", "KNIFE", "MACHINEPISTOL", "MG", "MICROSMG", "MINIGUN", "MOLOTOV", "PIPEBOMB", "PISTOL", "PUMPSHOTGUN", "RPG", "SAWNOFFSHOTGUN", "SMG", "SNIPERRIFLE", "SPECIALCARBINE", "STICKYBOMB", "UNARMED", "WRENCH" };
            public static readonly int[] radioArray = new[] { -1, 1081038572, 749278879, -1205361198, -1364182385, 5712900, 1594321599, 1512393045, -945650630, -1869642782, -1933152170, 1583478223, 2079804834, 1084546764, 1429421331, 165889415, -1243779303, -99099081, 1905986299, -121722346, -145927566 };
            public static readonly string[] RadioNames = new[] { "Searching", "West Coast Talk", "Rebel Radio", "Soulwax FM", "East Los FM", "West Coast Classics", "Blue Ark", "Worldwide FM", "FlyLo FM", "The Lowdown 91.1", "The Lab", "Radio Mirror Park", "Space 103.2", "Vinewood Boulevard", "Blonded Los Santos 97.8 FM", "Los Santos Rock", "Non-Stop-Pop FM", "Radio Los Santos", "Channel X", "Los Santos Underground Radio", "Self Radio" };
            public static readonly List<string> WeaponRespawnTimeDisplay = new List<string> { "10 Seconds", "20 Seconds", "30 Seconds", "40 Seconds", "50 Seconds", "1 Minute", "02:40 Hours" };
            public static readonly int[] actorrule = new[] { 0, 1, 2, 3, 4, 5, 11, 12, 13, 15, 24 };

            //types
            public static string[] race = { };
            public static string[] deathmatch = { };
            public static string[] mission = { };

            //vehicles
            public static string[] vehicles_name = { };
            public static int[] vehicles_value = { };
            public static readonly uint[] vdm_veh = new uint[] { 4154065143, 788045382, 4108429845, 2166734073, 1032823388, 2046537925, 837858166, 788747387, 3013282534, 782665360, 970385471, 1938952078 };

            public static int[] color_ids = { };


            public static string[] country_codes = new[] { "en", "de", "es", "fr", "it", "ja", "ko", "pl", "ru", "zh", "zh-cn", "pt", "pt-pt", "en-gb", "es-mx" };

            public static ObservableCollection<Outfit> Outfits
            {
                get { return JToken.Parse(Properties.Resources.Outfits).ToObject<ObservableCollection<Outfit>>(); }
            }

            public static ObservableCollection<Gang> GangTypes
            {
                get { return JToken.Parse(Properties.Resources.Gangtypes).ToObject<ObservableCollection<Gang>>(); }
            }

            public static ObservableCollection<JobTime> JobTime
            {
                get { return JToken.Parse(Properties.Resources.Jobtime).ToObject<ObservableCollection<JobTime>>(); }
            }

            public static ObservableCollection<Teamname> TeamNames
            {
                get { return JToken.Parse(Properties.Resources.Teamnames).ToObject<ObservableCollection<Teamname>>(); }
            }

            public static ObservableCollection<VehicleColors> VehicleColors
            {
                get
                {
                    var v = JToken.Parse(Properties.Resources.VehicleColors).ToObject<ObservableCollection<VehicleColors>>();
                    return new ObservableCollection<VehicleColors>(v.OrderBy(x => x.Name));
                }
            }

            public static List<GTA.Prop> ProplistNew
            {
                get { return JToken.Parse(Properties.Resources.ProplistNew).ToObject<List<GTA.Prop>>(); }
            }

            public static List<GTA.Weapon> CreateStartWeaponsList()
            {
                var items = new List<string> { "weapon_pistol", "weapon_combatpistol", "weapon_appistol", "weapon_pistol50", "weapon_heavypistol", "weapon_snspistol", "weapon_vintagepistol", "weapon_flaregun", "weapon_marksmanpistol", "weapon_pistol_mk2", "weapon_revolver_mk2", "weapon_snspistol_mk2", "weapon_revolver", "weapon_raypistol", "weapon_gadgetpistol", "weapon_microsmg", "weapon_smg", "weapon_assaultsmg", "weapon_combatpdw", "weapon_minismg", "weapon_machinepistol", "weapon_smg_mk2", "weapon_assaultrifle", "weapon_carbinerifle", "weapon_advancedrifle", "weapon_bullpuprifle", "weapon_marksmanrifle", "weapon_compactrifle", "weapon_gusenberg", "weapon_musket", "weapon_raycarbine", "weapon_specialcarbine", "weapon_assaultrifle_mk2", "weapon_carbinerifle_mk2", "weapon_combatmg_mk2", "weapon_bullpuprifle_mk2", "weapon_marksmanrifle_mk2", "weapon_specialcarbine_mk2", "weapon_militaryrifle", "weapon_mg", "weapon_combatmg", "weapon_pumpshotgun", "weapon_sawnoffshotgun", "weapon_assaultshotgun", "weapon_bullpupshotgun", "weapon_heavyshotgun", "weapon_dbshotgun", "weapon_autoshotgun", "weapon_doubleaction", "weapon_pumpshotgun_mk2", "weapon_combatshotgun", "weapon_sniperrifle", "weapon_heavysniper", "weapon_heavysniper_mk2", "weapon_grenadelauncher", "weapon_rpg", "weapon_minigun", "weapon_rayminigun", "weapon_firework", "weapon_hominglauncher", "weapon_railgun", "weapon_compactlauncher", "weapon_grenade", "weapon_smokegrenade", "weapon_stickybomb", "weapon_molotov", "weapon_proxmine", "weapon_pipebomb", "weapon_stungun_mp", "weapon_petrolcan", "weapon_knife", "weapon_nightstick", "weapon_hammer", "weapon_bat", "weapon_crowbar", "weapon_golfclub", "weapon_bottle", "weapon_dagger", "weapon_knuckle", "weapon_hatchet", "weapon_machete", "weapon_flashlight", "weapon_switchblade", "weapon_battleaxe", "weapon_poolcue", "weapon_wrench", "weapon_stone_hatchet", "weapon_unarmed", "weapon_fertilizercan", "weapon_emplaunchercase", "weapon_tacticalrifle", "weapon_precisionrifle", "weapon_heavyrifle" };
                List<GTA.Weapon> wplist = new List<GTA.Weapon>();
                foreach (var item in items)
                {
                    int var1;
                    if (item.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                        var1 = int.Parse(item.Substring(2), NumberStyles.HexNumber);
                    else
                        var1 = int.Parse(item, CultureInfo.InvariantCulture);
                    uint var2 = unchecked((uint)var1);
                    wplist.Add(new GTA.Weapon(item, "Start Weapon", var1.ToString("X"), var1, var2));
                }
                return wplist;
            }

            public enum JobTypes : int
            {
                Mission = 0,
                Deathmatch = 1,
                Race = 2,
                Survival = 3
            }

            public enum RaceRoundSubtypes : int
            {
                Landrace = 0,
                Seerace = 2,
                Airrace = 4,
                Stuntrace = 6,
                Race = 8,
                Footrace = 10,
                Bikerace = 12,
                TargetAssault = 18,
                Transform = 20,
                SpecialVehicle = 21,
                ArenaWar = 20
            }
            public enum RaceP2PSubtypes : int
            {
                Landrace = 1,
                Seerace = 3,
                Airrace = 5,
                Stuntrace = 7,
                Race = 9,
                Footrace = 11,
                Bikerace = 13,
                TargetAssault = 19,
                Transform = 20,
                SpecialVehicle = 21,
                ArenaWar = 21
            }

            public enum MissionSubtypes : int
            {
                Heist = 1,
                Mission = 2,
                Adversary = 4,
                LastTeamStanding = 5,
                Capture = 6,
                Heist_Setup = 7
            }

            public enum DeathmatchSubtypes : int
            {
                NormalDeathmatch = 0,
                TeamDeathmatch = 1,
                VehicleDeathmatch = 2,
                NormalKOTH = 3,
                TeamKOTH = 4
            }

            public enum SpecialPropCategorys : int
            {
                Special = 16,
                LandingPlaces = 34,
                Targets = 35,
                Drugs = 37,
                Gunrunning = 38,
                Hidden = 15,
                Hidden2 = 39,
                Hidden3 = 49,
                Hidden4 = 50,
                Hidden5 = 51,
                Custom = 52,
                Templates = 58
            }
        }

        public class IPLEntry
        {
            public class IPLEntryBit
            {
                public int bit;
                public long offset;

                public IPLEntryBit(int bit, long offset)
                {
                    this.bit = bit;
                    this.offset = offset;
                }
            }

            public string name;
            public XenVector3 vector3;
            public List<IPLEntryBit> bits;

            public IPLEntry(string name, XenVector3 vector3, List<IPLEntryBit> bits)
            {
                this.name = name;
                this.vector3 = vector3;
                this.bits = bits;
            }
        }

        public class Location
        {
            public static IPLEntry YachtH = new IPLEntry("Dignity Heist Yacht", GTA.Location.Other.YACHT_H, new List<IPLEntry.IPLEntryBit>
            {
                new IPLEntry.IPLEntryBit(12, GTA.Offsets.Editor.iplop)
            });
            public static IPLEntry YachtP = new IPLEntry("Dignity Party Yacht", GTA.Location.Other.YACHT_P, new List<IPLEntry.IPLEntryBit>
            {
                new IPLEntry.IPLEntryBit(2, GTA.Offsets.Editor.iplop)
            });
            public static IPLEntry Carrier = new IPLEntry("Aircraft Carrier", GTA.Location.Other.CARRIER, new List<IPLEntry.IPLEntryBit>
            {
                new IPLEntry.IPLEntryBit(1, GTA.Offsets.Editor.iplop)
            });
            public static IPLEntry Morgue = new IPLEntry("Morgue", GTA.Location.Other.MORGUE, new List<IPLEntry.IPLEntryBit>
            {
                new IPLEntry.IPLEntryBit(0, GTA.Offsets.Editor.intop),
                new IPLEntry.IPLEntryBit(4, GTA.Offsets.Editor.intop)
            });
            // The controller loads v_franklinshouse / v_michael from iplop bits 6 / 5; intop bits 6 / 5
            // are the Bunker and the Union Depository.
            public static IPLEntry Franklin = new IPLEntry("Franklins House", GTA.Location.Other.FRANKLIN, new List<IPLEntry.IPLEntryBit>
            {
                new IPLEntry.IPLEntryBit(6, GTA.Offsets.Editor.iplop)
            });
            public static IPLEntry Michael = new IPLEntry("Michaels House", GTA.Location.Other.MICHEAL, new List<IPLEntry.IPLEntryBit>
            {
                new IPLEntry.IPLEntryBit(5, GTA.Offsets.Editor.iplop)
            });
            public static IPLEntry RockClub = new IPLEntry("Rockclub", GTA.Location.Other.ROCKCLUB, new List<IPLEntry.IPLEntryBit>
            {
                new IPLEntry.IPLEntryBit(8, GTA.Offsets.Editor.iplop)
            });
            public static IPLEntry StripClub = new IPLEntry("Stripclub", GTA.Location.Other.STRIPCLUB, new List<IPLEntry.IPLEntryBit>
            {
                new IPLEntry.IPLEntryBit(9, GTA.Offsets.Editor.iplop)
            });
            public static IPLEntry ONeil = new IPLEntry("O-Neil Farm", GTA.Location.Other.ONEIL, new List<IPLEntry.IPLEntryBit>
            {
                new IPLEntry.IPLEntryBit(3, GTA.Offsets.Editor.intop)
            });
            public static IPLEntry Liveinvader = new IPLEntry("Liveinvader Office", GTA.Location.Other.LIVE_INVADER_OFFICE, new List<IPLEntry.IPLEntryBit>
            {
                new IPLEntry.IPLEntryBit(9, GTA.Offsets.Editor.intop)
            });
            public static IPLEntry Slaughter = new IPLEntry("Race Slaughterhouse", GTA.Location.Other.SLAUGHTER, new List<IPLEntry.IPLEntryBit>
            {
                new IPLEntry.IPLEntryBit(2, GTA.Offsets.Editor.intop)
            });
            public static IPLEntry vrecycle = new IPLEntry("vrecycle", GTA.Location.Other.RECYCLE, new List<IPLEntry.IPLEntryBit>
            {
                new IPLEntry.IPLEntryBit(1, GTA.Offsets.Editor.intop)
            });
            public static IPLEntry Foundry = new IPLEntry("Foundry", GTA.Location.Other.FOUNDRY, new List<IPLEntry.IPLEntryBit>
            {
                new IPLEntry.IPLEntryBit(10, GTA.Offsets.Editor.intop)
            });
            public static IPLEntry ServerFarm = new IPLEntry("Server Farm", GTA.Location.Other.FARM, new List<IPLEntry.IPLEntryBit>
            {
                new IPLEntry.IPLEntryBit(14, GTA.Offsets.Editor.intop)
            });
            public static IPLEntry IAA = new IPLEntry("IAA Base", GTA.Location.Other.IAA_OFFICE, new List<IPLEntry.IPLEntryBit>
            {
                new IPLEntry.IPLEntryBit(14, GTA.Offsets.Editor.iplop),
                // intop2 bit 11 adds the IAA cover points; intop bit 11 is Silo 01.
                new IPLEntry.IPLEntryBit(11, GTA.Offsets.Editor.intop2),
                new IPLEntry.IPLEntryBit(8, GTA.Offsets.Editor.intop)
            });
            public static IPLEntry FIB = new IPLEntry("FIB", GTA.Location.Other.FIB_Floor_Top, new List<IPLEntry.IPLEntryBit>
            {
                new IPLEntry.IPLEntryBit(30, GTA.Offsets.Editor.intop),
                new IPLEntry.IPLEntryBit(31, GTA.Offsets.Editor.intop)
            });
            public static IPLEntry CayoPerico = new IPLEntry("Cayo Perico", GTA.Location.Other.CAYOPREICO, new List<IPLEntry.IPLEntryBit>
            {
                new IPLEntry.IPLEntryBit(19, GTA.Offsets.Editor.iplop)
            });


            public class CEO
            {
                public class ARCADIUS_BUSINESS_CENTRE
                {
                    private static XenVector3 loc_OFFICE = new XenVector3(-138.002F, -629.739F, 170.285F);
                    private static XenVector3 loc_GARAGE_1 = new XenVector3(-186.568F, -576.462F, 135.000F);
                    private static XenVector3 loc_GARAGE_2 = new XenVector3(-113.886F, -564.386F, 135.000F);
                    private static XenVector3 loc_GARAGE_3 = new XenVector3(-134.656F, -635.177F, 135.000F);
                    private static XenVector3 loc_MOD_SHOP = new XenVector3(-146.616F, -596.630F, 166.000F);
                    public static XenVector3 OFFICE
                    {
                        get { return loc_OFFICE; }
                    }
                    public static XenVector3 GARAGE_1
                    {
                        get { return loc_GARAGE_1; }
                    }
                    public static XenVector3 GARAGE_2
                    {
                        get { return loc_GARAGE_2; }
                    }
                    public static XenVector3 GARAGE_3
                    {
                        get { return loc_GARAGE_3; }
                    }
                    public static XenVector3 MOD_SHOP
                    {
                        get { return loc_MOD_SHOP; }
                    }
                }

                public class MAZE_BANK_TOWER
                {
                    private static XenVector3 loc_OFFICE = new XenVector3(-74.889F, -817.688F, 244.850F);
                    private static XenVector3 loc_GARAGE_1 = new XenVector3(-79.047F, -822.639F, 221.000F);
                    private static XenVector3 loc_GARAGE_2 = new XenVector3(-70.308F, -819.578F, 221.000F);
                    private static XenVector3 loc_GARAGE_3 = new XenVector3(-79.986F, -818.425F, 221.000F);
                    private static XenVector3 loc_MOD_SHOP = new XenVector3(-73.904F, -821.620F, 284.000F);

                    public static XenVector3 OFFICE
                    {
                        get { return loc_OFFICE; }
                    }
                    public static XenVector3 GARAGE_1
                    {
                        get { return loc_GARAGE_1; }
                    }
                    public static XenVector3 GARAGE_2
                    {
                        get { return loc_GARAGE_2; }
                    }
                    public static XenVector3 GARAGE_3
                    {
                        get { return loc_GARAGE_3; }
                    }
                    public static XenVector3 MOD_SHOP
                    {
                        get { return loc_MOD_SHOP; }
                    }
                }

                public class LOM_BANK
                {
                    private static XenVector3 loc_OFFICE = new XenVector3(-1572.187F, -570.831F, 109.987F);
                    private static XenVector3 loc_GARAGE_1 = new XenVector3(-1576.571F, -569.759F, 85.500F);
                    private static XenVector3 loc_GARAGE_2 = new XenVector3(-1571.254F, -566.586F, 85.500F);
                    private static XenVector3 loc_GARAGE_3 = new XenVector3(-1568.098F, -571.917F, 85.500F);
                    private static XenVector3 loc_MOD_SHOP = new XenVector3(-1578.022F, -576.425F, 104.200F);
                    public static XenVector3 OFFICE
                    {
                        get { return loc_OFFICE; }
                    }
                    public static XenVector3 GARAGE_1
                    {
                        get { return loc_GARAGE_1; }
                    }
                    public static XenVector3 GARAGE_2
                    {
                        get { return loc_GARAGE_2; }
                    }
                    public static XenVector3 GARAGE_3
                    {
                        get { return loc_GARAGE_3; }
                    }
                    public static XenVector3 MOD_SHOP
                    {
                        get { return loc_MOD_SHOP; }
                    }
                }
                public class MAZE_BANK_WEST
                {
                    private static XenVector3 loc_OFFICE = new XenVector3(-1383.954F, -476.711F, 73.507F);
                    private static XenVector3 loc_GARAGE_1 = new XenVector3(-1384.518F, -475.865F, 56.100F);
                    private static XenVector3 loc_GARAGE_2 = new XenVector3(-1384.538F, -475.882F, 48.100F);
                    private static XenVector3 loc_GARAGE_3 = new XenVector3(-1378.994F, -477.248F, 56.100F);
                    private static XenVector3 loc_MOD_SHOP = new XenVector3(-1391.245F, -473.963F, 77.200F);
                    public static XenVector3 OFFICE
                    {
                        get { return loc_OFFICE; }
                    }
                    public static XenVector3 GARAGE_1
                    {
                        get { return loc_GARAGE_1; }
                    }
                    public static XenVector3 GARAGE_2
                    {
                        get { return loc_GARAGE_2; }
                    }
                    public static XenVector3 GARAGE_3
                    {
                        get { return loc_GARAGE_3; }
                    }
                    public static XenVector3 MOD_SHOP
                    {
                        get { return loc_MOD_SHOP; }
                    }
                }
                public class WAREHOUSE
                {
                    private static XenVector3 loc_Small = new XenVector3(1094.988F, -3101.776F, -39.003F);
                    private static XenVector3 loc_Medium = new XenVector3(1056.486F, -3105.724F, -39.003F);
                    private static XenVector3 loc_Large = new XenVector3(1006.967F, -3102.079F, -39.003F);
                    private static XenVector3 loc_special = new XenVector3(994.5925F, -3002.594F, -39.646F);

                    public static XenVector3 Small
                    {
                        get { return loc_Small; }
                    }
                    public static XenVector3 Medium
                    {
                        get { return loc_Medium; }
                    }
                    public static XenVector3 Large
                    {
                        get { return loc_Large; }
                    }
                    public static XenVector3 Special
                    {
                        get { return loc_special; }
                    }
                }
            }
            public class Other
            {
                private static XenVector3 loc_FIB_burnt = new XenVector3(159.553f, -738.851f, 246.152f);
                private static XenVector3 loc_FIB_Floor_Top = new XenVector3(135.733f, -749.216f, 258.152f);
                private static XenVector3 loc_FIB_Floor_47 = new XenVector3(134.573F, -766.486F, 234.152F);
                private static XenVector3 loc_FIB_Floor_49 = new XenVector3(134.635F, -765.831F, 242.152F);
                private static XenVector3 loc_FIB_LOBBY = new XenVector3(110.400F, -744.200F, 45.749F);
                private static XenVector3 loc_CHARACTER_CREATION_ROOM = new XenVector3(-402.516F, -1002.847F, -99.258F);
                private static XenVector3 loc_MOTEL = new XenVector3(-152.260F, -1004.471F, -98.999F);
                private static XenVector3 loc_MANDRAZOS_RANCH = new XenVector3(-1401.210F, 1146.954F, 114.333F);
                private static XenVector3 loc_LIVE_INVADER_OFFICE = new XenVector3(-1044.193F, -236.953F, 37.964F);
                private static XenVector3 loc_LESTERS_HOUSE = new XenVector3(1274.934F, -1714.726F, 53.7715F);
                private static XenVector3 loc_IAA_OFFICE = new XenVector3(2047f, 2942f, -61.9f);
                private static XenVector3 loc_YACHT_P = new XenVector3(-2017.98F, -1040F, 2.45F);
                private static XenVector3 loc_YACHT_H = new XenVector3(-1363.43F, 6734.07F, 2.45F);
                private static XenVector3 loc_CARRIER = new XenVector3(3080.9F, -4705.28F, 15.26F);
                private static XenVector3 loc_MORGUE = new XenVector3(245.2593f, -1372.178f, 39.534f);
                private static XenVector3 loc_FRANKLIN = new XenVector3(7.025f, 537.307f, 175.028f);
                private static XenVector3 loc_MICHEAL = new XenVector3(-811.267f, 179.334f, 75.740f);
                private static XenVector3 loc_ROCKCLUB = new XenVector3(-556.508f, 286.318f, 81.176f);
                private static XenVector3 loc_STRIPCLUB = new XenVector3(119.6f, -1286.6f, 29.3f);
                private static XenVector3 loc_ONEIL = new XenVector3(-1601.424f, 2808.213f, 16.259f);
                private static XenVector3 loc_SLAUGHTER = new XenVector3(982.233f, -2160.382f, 28.476f);
                private static XenVector3 loc_FOUNDRY = new XenVector3(1087.195f, -1988.445f, 28.649f);
                private static XenVector3 loc_RECYCLE = new XenVector3(-598.637f, -1608.399f, 26.010f);
                private static XenVector3 loc_FARM = new XenVector3(2483f, -404.2f, -85.800f);
                private static XenVector3 loc_BUNKER = new XenVector3(938.307f, -3196.112f, -98f);
                private static XenVector3 loc_CAYOPREICO = new XenVector3(4971.15f, -5704.03f, 20.09f);

                public static XenVector3 FIB_burnt
                {
                    get { return loc_FIB_burnt; }
                }
                public static XenVector3 FIB_Floor_Top
                {
                    get { return loc_FIB_Floor_Top; }
                }
                public static XenVector3 FIB_Floor_47
                {
                    get { return loc_FIB_Floor_47; }
                }
                public static XenVector3 FIB_Floor_49
                {
                    get { return loc_FIB_Floor_49; }
                }
                public static XenVector3 FIB_LOBBY
                {
                    get { return loc_FIB_LOBBY; }
                }
                public static XenVector3 CHARACTER_CREATION_ROOM
                {
                    get { return loc_CHARACTER_CREATION_ROOM; }
                }
                public static XenVector3 MOTEL
                {
                    get { return loc_MOTEL; }
                }
                public static XenVector3 MANDRAZOS_RANCH
                {
                    get { return loc_MANDRAZOS_RANCH; }
                }
                public static XenVector3 LIVE_INVADER_OFFICE
                {
                    get { return loc_LIVE_INVADER_OFFICE; }
                }
                public static XenVector3 LESTERS_HOUSE
                {
                    get { return loc_LESTERS_HOUSE; }
                }
                public static XenVector3 IAA_OFFICE
                {
                    get { return loc_IAA_OFFICE; }
                }
                public static XenVector3 YACHT_P
                {
                    get { return loc_YACHT_P; }
                }
                public static XenVector3 YACHT_H
                {
                    get { return loc_YACHT_H; }
                }
                public static XenVector3 CARRIER
                {
                    get { return loc_CARRIER; }
                }
                public static XenVector3 MORGUE
                {
                    get { return loc_MORGUE; }
                }
                public static XenVector3 FRANKLIN
                {
                    get { return loc_FRANKLIN; }
                }
                public static XenVector3 MICHEAL
                {
                    get { return loc_MICHEAL; }
                }
                public static XenVector3 ROCKCLUB
                {
                    get { return loc_ROCKCLUB; }
                }
                public static XenVector3 STRIPCLUB
                {
                    get { return loc_STRIPCLUB; }
                }
                public static XenVector3 ONEIL
                {
                    get { return loc_ONEIL; }
                }
                public static XenVector3 SLAUGHTER
                {
                    get { return loc_SLAUGHTER; }
                }
                public static XenVector3 FOUNDRY
                {
                    get { return loc_FOUNDRY; }
                }
                public static XenVector3 RECYCLE
                {
                    get { return loc_RECYCLE; }
                }
                public static XenVector3 FARM
                {
                    get { return loc_FARM; }
                }
                public static XenVector3 BUNKER
                {
                    get { return loc_BUNKER; }
                }
                public static XenVector3 CAYOPREICO
                {
                    get { return loc_CAYOPREICO; }
                }
            }
            public class Garage
            {
                private static XenVector3 loc_10car = new XenVector3(228.605F, -992.053F, -99.999F);
                private static XenVector3 loc_6car = new XenVector3(199.971F, -999.667F, -99.999F);
                private static XenVector3 loc_4car = new XenVector3(199.971F, -1018.954F, -99.999F);
                private static XenVector3 loc_2car = new XenVector3(173.117F, -1003.279F, -99.999F);

                public static XenVector3 _10_Car_Garage
                {
                    get { return loc_10car; }
                }
                public static XenVector3 _6_Car_Garage
                {
                    get { return loc_6car; }
                }
                public static XenVector3 _4_Car_Garage
                {
                    get { return loc_4car; }
                }
                public static XenVector3 _2_Car_Garage
                {
                    get { return loc_2car; }
                }
            }
        }

        public class Defaults
        {
            private static List<int> prop = new List<int>(new int[] { -998079770, -987196513, 1095638230, 0, 0, 1116604317, 1116604318, 779917859, -1, -1, 0, 0, 0, 0, -1, 0, -1, -1, -1, -1, 0, 0, 524288, -1, -1, 0, 0, 1, 0, 5, -1, 0, 0, -1, 0, 0, 0, 0, 0, 0, 0, 2, 1092616192, 0, -1, -1, -1, -1, -1, -1, -1, 0, 0, 0, 0, 0, 0, -1, -1082130432, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 4, 0, 0, 0, 0, 1, 0, -1, 0, 0, 0, 0, -1, -1, 0, 0, -1, 0, 0, 0, -1, 0, 0, 0, 1068289229, -1, -1, -1, -1, -1, -1, -1, 3, 0, 0, 0, -1, -1, -1, -1, -1, 0, -1, 0, 0, 20, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, -1, 0, 1065353216, 0, 0, 0, 0, 0, 0, 1132396544, -1, -1, -1, 0, 1065353216, 0, 0, 0, 0, 0, 0, 1132396544, -1, -1, 0 });
            private static List<int> dprop = new List<int>(new int[] { -998013687, -987205004, 1096029030, 0, 0, 1116604317, 1116604317, -757971088, -1, 0, 0, 0, -1, -1, 0, 0, -1, -1, 0, 0, -1, -1, -1, -1, -1, -1, 0, 0, 0, 0, 0, 0, 0, 4, 0, 0, 0, 0, 1073741824, 0, 0, -1, -1, -1, -1, -1, 0, 0, 0, 0, 0, 255, 1067030938, 0, 0, 0, 0, 0, -1, 4, 0, -1, -1, -1, 0, 0, -1, -1, -1, 0, 0, -1, -1, -1, 0, 0, -1, -1, -1, 0, 4, 0, 0, 0, 0, 4, 0, 0, 0, 0, 2, 0, 0, 2, 0, 0, 0, 75, 1120403456, 1148846080, 0, 0, 0, -1, 0, 0, 0, 1065353216, 1077936128, 1082130432, 1077936128, -1, -1, -1, 0, 0, 1065353216, 1082130432, 0, 0, 1, 0, 0, 0, 2, 0, 3, 0, 4, 0, 1084227584, 0, 0, 30, 0, 0, 1, 0, 0, 70, 3000, 250, 1, 3, 0, 0, 0, -1, -1, -1, -1, -1, 0, -1, 0, 0, 20, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, -1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 20, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, -1, -1, -1, 1, 0, 0, -1, 0, 1065353216, 0, 0, 0, 0, 0, 0, 1132396544, -1, -1, -1, 0, 1065353216, 0, 0, 0, 0, 0, 0, 1132396544, -1, -1, -1, 0, 1065353216, 0, 0, 0, 0, 0, 0, 1132396544, -1, -1 });
            private static List<int> actor = new List<int>(new int[] { -998139478, -987180962, 1095528244, 0, 0, 1112014848, 1123024896, 1106247680, 0, 0, -1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 4, 0, 0, 0, 0, 1, 1581098148, 453432689, 0, 4, 0, 0, 0, 0, 4, 2, 2, 2, 2, 4, 99999, 99999, 99999, 99999, 0, 0, 0, -1, 0, 100, 0, -1, -1, -1, 1065353216, 1065353216, 0, -1, -1, 0, 0, 0, -1, -1, 0, -1, -1, 1128857600, 0, -1082130432, -1082130432, -1, -1, -1, 1065353216, -1, 1065353216, 0, 0, 0, 0, 0, 0, 0, 0, -1, -1, -1, 0, 0, -1, 0, 0, 0, 0, 0, 0, -1, -1, 453432689, -1, -1, -1, 0, -1, -1, -1, 0, 0, 0, 20, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 20, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, -1, 0, 0, 0, -1, -1, 1, 0, -1, 0, 0, -1, -1, -1, -1, 12, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 4, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 4, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 4, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 4, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 4, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 4, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 4, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 4, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 4, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 4, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 4, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 4, 0, 0, 0, 0, 0, 0, -1, -1, -1, 0, 0, 0, 0, 0, 0, 0, -1, -1, 0, -1, -1, -1, 0, -1, -1, -1, -1, -1, -1, 0, 0, 0, 0, 0, 0, 0, 0, 0, -1, -1, -1, -1, -1, -1, 4, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, -1, 0, 0, 0, 0, -1, 1065353216, -1, -1, 11, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, -1, 0, -1, -1, 0, 0, -1, -1, 1109393408, -1, 0, 0, -1, 4, -1, -1, -1, -1, 4, -1, -1, -1, -1, -1, 0, 0, 0, 250, 0, -1, 0, -1, 0, 0, 0, 0, 0, 0, 0, -1, -1, -1, -1, 0, 0, 20, 0, 0, 0, 0, 0, 0, 1065353216, -1, 0, -1, -1, -1, 0, -1, 0, -1, -1, 4, 0, 0, 0, 0, -1, 0, 4, 0, 0, 0, 0, -3, 0, 0, 0, 0, 0, 4, 0, 0, 0, 0, 4, 4, 0, 0, 0, 0, 4, 0, 0, 0, 0, 4, 0, 0, 0, 0, 4, 0, 0, 0, 0, 4, 0, 0, 0, 0, -1, -1, -1, -1, -1, -1, -1, -1, 0, 0, 0, -1, -1, -1, -1, -1, 0, 0, 0, 0, 0, 0, 4, -1, 4, 0, 0, 0, 0, -1, -1, -1, -1, -1, -1, -1, -1, 7, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 7, 0, 0, 0, 0, 0, 0, 0, 10, 0, -1, 0, -1, 0, 0, 0, 0, -1, -1, 10, -1, -1, 0, 1, -101, -1, 0, 0, 0, 0, 0, 0, -1, -1, -1, 0, -1, -1082130432, -1, -1, 0, -1, -1, -1, -1, -1, -1, -1, 12, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 12, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, -1, -1, -1, -1, -1, 0, 1065353216, 0, 0, 0, 0, 0, 0, 1132396544, -1, -1, -1, -1, -1, 0, 0, 1107296256, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, -1, -1, -1, -1, -1, 0, 0, 0, 0, 0, 0, 0, 0, 255, 1065353216, 0, 0, 0, 0, 0, -1, 4, 0, -1, -1, -1, 0, 0, -1, -1, -1, 0, 0, -1, -1, -1, 0, 0, -1, -1, -1, 0, 4, 0, 0, 0, 0, 4, 0, 0, 0, 0, 2, 0, 0, 2, 0, 0, 0, 75, 1120403456, 1148846080, 0, 0, 17, -2, -2, -2, -2, -2, -2, -2, -2, -2, -2, -2, -2, -2, -2, -2, -2, -2, 3, 0, 0, 0, -1, 0, 0, -1, -1, 1101004800, 1110704128, 1114636288, 1117126656, 1084227584, 1101004800, 1114636288, 1117126656, 5, 1101004800, 0, 0, 0, 0, 0, 0, 0, -1, -1, -1, 1092616192, 1112014848, 0, 1, 0, -1, 0, -1, 0, 0, 0, 0, 0, 0, 0, 0, -1, -1, 1, 0, 0, -1, 0, 0, -1, -1, 0, 12, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 12, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 12, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 9, 0, 0, 0, 0, 0, 0, 0, 0, 0, 9, 0, 0, 0, 0, 0, 0, 0, 0, 0, -1, -1, -1, -1, -1, -1, -1, 0, -1, 0, 1065353216, 0, 0, 0, 0, 0, 0, 1132396544, -1, -1, -1, 0, 1065353216, 0, 0, 0, 0, 0, 0, 1132396544, -1, -1, -1, 0, 1065353216, 0, 0, 0, 0, 0, 0, 1132396544, -1, -1, 0, 4, 0, 0, 0, 0, -1, -1, 0, -1, 0, -1, -1, 3, 0, 0, -2, -1, -1, 0, 0, -2, -1, -1, 0, 0, -2, -1, -1, -1, 0, 0, 0 });
            private static List<int> vehicle = new List<int>(new int[] { -998181938, -987162779, 1095552076, 0, 1120403456, 0, 0, -1, 0, 0, 0, 0, -1130810103, 4, 0, 0, 0, 0, 4, 99999, 99999, 99999, 99999, -1, -1, -1, -1, -1, -1, -1, -1082130432, 0, 100, 1148862464, 0, -1, -1, 0, 0, 0, -1, 1148862464, 1148862464, 1148862464, 1148862464, 3, 0, 0, 0, 1069547520, 0, 5, 0, 3, 0, 0, 0, -1, -1, 0, 0, -1, -1, 0, 0, 20, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 20, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 536870912, 0, 0, 0, 0, 0, 0, -1, 10, 17, -2, -2, -2, -2, -2, -2, -2, -2, -2, -2, -2, -2, -2, -2, -2, -2, -2, 1, 0, 0, 0, 0, 255, 1060320051, 0, 0, 0, 0, 0, -1, 4, 0, -1, -1, -1, 0, 0, -1, -1, -1, 0, 0, -1, -1, -1, 0, 0, -1, -1, -1, 0, 4, 0, 0, 0, 0, 4, 0, 0, 0, 0, 2, 0, 0, 2, 0, 0, 0, 75, 1120403456, 1148846080, 0, -1, -1, 0, -1, 4, 0, 0, 0, 0, 4, 0, 0, 0, 0, -1, -1, 0, -1, -1, -1, -1, -1, -1, 0, 0, 0, 0, -1, -1, 0, -1, -1, 0, -1, -1, -1, -1, 1, 4, 0, 0, 0, 0, 4, 4, 0, 0, 0, 0, 4, 0, 0, 0, 0, 4, 0, 0, 0, 0, 4, 0, 0, 0, 0, 4, 0, 0, 0, 0, -1, -1, -1, -1, -1, -1, -1, -1, 0, -1, -1, 4, 0, 0, 0, 0, 1120403456, -1, -1, 0, 0, 7, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 7, 0, 0, 0, 0, 0, 0, 0, 7, 0, 0, 0, 0, 0, 0, 0, 0, 0, -1082130432, 10, 0, 0, -1, 0, 0, 0, 0, 0, 0, -1, -1, 3, 0, 0, 0, -1, 0, 4, 0, 0, 0, 0, 2, -1, -1, -1, -1, -1, 0, -1, 3, 3, 3000, -1, 0, 1065353216, 1065353216, 1065353216, 0, -1082130432, 0, -1, -1, 0, -1, -1, 10, -1, -1, 18, 0, -1, 0, 0, -1, -1, -1, -1, 1, 0, 0, 60, 1083179008, 0, 0, -1, 0, 0, -1, 0, -1088646911, 1052049852, -1105001265, 0, -1, -1, 0, 0, -1, -1, 12, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 12, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, -1, -1, -1, -1, -1, 0, 1065353216, 0, 0, 0, 0, 0, 0, 1132396544, -1, -1, -1, -1, 0, -1, -1, 0, 0, -1, 0, -1, -1, -1, -1, 0, 0, 0, 1, 0, 2, 0, 0, -1, -1, -1, 0, -1, -1, 0, -1, -1, -1082130432, 0, -1, -1, -1, -1, -1, -1, 1065353216, 0, 0, 0, 0, 0, -1, -1, -1, -1, 1, 0, 0, -1, -1, -1, -1, 0, 0, 0, -1, 0, 0, -1, -1, -1, -1, -1, -1, 4, 0, 0, 0, 0, 4, 0, 0, 0, 0, 0, -1, -1, -1, -1, -1, -1, -1, -1, -1, 0, -1, -1, -1, -1, -1, -1, 0, 0, 0, 0, 0, 0, 0, 0, -1, 0, 1065353216, 0, 0, 0, 0, 0, 0, 1132396544, -1, -1, -1, 0, 1065353216, 0, 0, 0, 0, 0, 0, 1132396544, -1, -1, -1, 0, 1065353216, 0, 0, 0, 0, 0, 0, 1132396544, -1, -1, -1, 0, -1, -1, 0, 1065353216 });
            private static List<int> weapon = new List<int>(new int[] { -998176860, -987210773, 1096107872, 0, 0, 0, 0, 0, 0, 1065353216, 4, 0, 0, 0, 0, -105925489, 6, 0, 0, 0, 0, 0, 0, -1, 0, -1, 0, -1, -1, 0, -1, -1, 0, -1, -1, -1, -1, -1, -1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 20, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, -1, 3, 0, 0, 0, 0, -1, 0, 0, 0, 0, 0, 0, 21, 0, 76, 76, 76, 76, 76, 76, 76, 76, 76, 76, 76, 76, 76, 76, 76, 76, 76, 76, 76, 76, -1, 256, 0, 0, 0, 0, 255, 1065353216, 0, 0, 0, 0, 0, -1, 4, 0, -1, -1, -1, 0, 0, -1, -1, -1, 0, 0, -1, -1, -1, 0, 0, -1, -1, -1, 0, 4, 0, 0, 0, 0, 4, 0, 0, 0, 0, 2, 0, 0, 2, 0, 0, 0, 75, 1120403456, 1148846080, 0, -1, -1, -1, -1, 0, 1, 0, 0, -1 });
            private static List<int> obj = new List<int>(new int[] { -998137169, -987166431, 1096479222, 0, 0, -2147483648, -2147483648, 1112014848, 0, 0, -1, 0, 0, 0, 0, -1249748547, 4, 1, 1, 1, 1, 4, 0, 0, 0, 0, 13, 5, 0, 0, -1, 0, 1, 0, 1, 0, 0, 0, 255, 1065353216, 0, 0, 0, 0, 0, -1, 4, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 4, 0, 0, 0, 0, 4, 0, 0, 0, 0, 2, 0, 0, 2, 0, 0, 0, 75, 1120403456, 1148846080, 0, -1, 0, 0, 20, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 20, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 4, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, -1, 0, 0, 0, 0, 0, 60, 0, -1, -1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, -1, 0, 0, 0, 0, -1, 0, -1, -1, -1, 0, 0, 0, 0, -1, 0, -1, -1, -1, -1, 0, 0, 0, 0, -1, -1, -1, -1, 0, 0, 0, 0, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, 4, 0, 0, 0, 0, 4, 4, 0, 0, 0, 0, 4, 0, 0, 0, 0, 4, 0, 0, 0, 0, 4, 0, 0, 0, 0, 4, 0, 0, 0, 0, 0, 0, 0, -1, -1, -1, -1, -1, 1112014848, -1, -1, -1, 0, -1, 0, 0, 0, 0, 0, 0, 0, 0, -1, -1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 4, 0, 0, 0, 0, 1000, 0, 0, 0, -1, 0, 0, 0, 1065353216, 1077936128, 1082130432, 1077936128, -1, -1, -1, 0, 0, 1065353216, 1082130432, 0, 0, 1, 0, 0, 0, 2, 0, 3, 0, 4, 0, 1084227584, 0, 0, 30, 0, 0, 1, 0, 0, 70, 3000, 250, 1, -1, -1, -1, -1, -1, -1, -1, -1, 0, 0, 1065353216, 1082130432, 0, 0, 1, 0, 0, 0, 2, 0, 3, 0, 4, 0, 1084227584, 0, 0, 30, 0, 0, 1, 0, 0, 70, 3000, 250, 1, -1, -1, -1, -1, -1, -1, -1, 0, -1, 1084227584, -1, -1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, -1, -1, -1, -1, 0, 0, 0, -1, -1, 3, 0, 0, 0, -1, 0, 0, 4, 0, 0, 0, 0, 0, 0, -1, 0, 12, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 12, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, -1, -1, -1, -1, -1, 0, 1065353216, 0, 0, 0, 0, 0, 0, 1132396544, -1, -1, -1, -1, -1, -1, 0, 0, 0, -1, -1, 4, 0, 0, 0, 0, -1, 1, 4, 0, 0, 0, 0, 4, 0, 0, 0, 0, 2, 0, 0, -1, -1, -1, -1, 0, 0, 0, -1, -1, -1, 0, 1, 0, 0, -1, -1, -1, -1, 1, 0, 0, -1, 0, 0, -1, -1, -1, -1, 18, -1, 40, -1, 4, 0, 0, 0, 0, 4, 0, 0, 0, 0, -1, 0, 0, -1, -1, -1, -1, 0, -1, -1, -1, 4, 0, 0, 0, 0, -1, 0, 1065353216, 0, 0, 0, 0, 0, 0, 1132396544, -1, -1, -1, 0, 1065353216, 0, 0, 0, 0, 0, 0, 1132396544, -1, -1, -1, 0, 1065353216, 0, 0, 0, 0, 0, 0, 1132396544, -1, -1, 0, 0, 0, 0, 1065353216, -1, 4, 0, 0, 0, 0, 4, 0, 0, 0, 0, 4, 0, 0, 0, 0, -1, 0, -1, -1 });
            private static List<int> zone = new List<int>(new int[] { -997972930, -987217489, 1095565952, -998107001, -987300034, 1105101120, 1084227584, 1084227584, -1073741824, 0, 0, 4, -1, -1, -1, -1, 4, 99999, 99999, 99999, 99999, 256, 0, 0, 0, 0, 0, 0, 0, 2, 4, 0, 0, 0, 0, 4, 0, 0, 0, 0, -1, 0, 0, 0, 0, 0, -1, 0, 0, 0, 0, -1, 0, 0, 0, 0, -1, 0, 0, -1, -1, 1, 120, 0, -1, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1101004800, 1119092736, 1, 0, 100, 0, -1, -1, 1073741824, 0, 0, 0, 0, 20, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 3, 0, 0, 0, 0, 0, 0, 0, 0, 0, -1, 12, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 12, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, -1, -1, -1, -1, -1, 0, 1065353216, 0, 0, 0, 0, 0, 0, 1132396544, -1, -1, 0, -1, -1, 2 });
            private static List<int> location = new List<int>(new int[] { 0, 4, -998145122, -987172749, 1095553088, 0, 0, 0, 0, 0, 0, 0, 0, 0, 4, 1073741824, 1073741824, 1073741824, 1073741824, 0, 0, 0, 0, 0, 0, 255, 1065353216, 0, 0, 0, 0, 0, -1, 4, 0, -1, -1, -1, 0, 0, -1, -1, -1, 0, 0, -1, -1, -1, 0, 0, -1, -1, -1, 0, 4, 0, 0, 0, 0, 4, 0, 0, 0, 0, 2, 0, 0, 2, 0, 0, 0, 75, 1120403456, 1148846080, 0, 0, 0, 0, 0, 0, 0, 1065353216, 0, 0, 0, 4, 0, 0, 0, 0, 4, 0, 0, 0, 0, 4, 0, 0, 0, 0, 0, 4, 0, 0, 0, 0, 0, 0, 0, 0, 0, -1, -1, 0, 0, 4, 0, 0, 0, 0, -1, 4, 4, 4, 4, 4, 4, 0, 0, 0, 0, 4, 0, 0, 0, 0, 4, 0, 0, 0, 0, 4, 0, 0, 0, 0, 4, 4, 0, 0, 0, 0, 4, 0, 0, 0, 0, 4, 0, 0, 0, 0, 4, 0, 0, 0, 0, 4, 0, 0, 0, 0, -1, -1, -1, -1, -1, -1, -1, -1, 0, 1093140480, 0, 1065353216, 0, -1, 0, 0, -1, -1082130432, 0, 0, -1, 0, -1, -1, -1, 0, 0, 0, 20, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 20, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 5, 0, 4, 0, 0, 0, 0, -1, -1, -1, -1, 0, 12, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 12, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, -1, -1, -1, -1, -1, 0, 1065353216, 0, 0, 0, 0, 0, 0, 1132396544, -1, -1, 0, -1, 1, 0, 0, -1, 0, -1, -1, -1, -1, 0 });

            public static List<int> Prop { get => prop; }
            public static List<int> DProp { get => dprop; }
            public static List<int> Actor { get => actor; }
            public static List<int> Vehicle { get => vehicle; }
            public static List<int> Weapon { get => weapon; }
            public static List<int> Object { get => obj; }
            public static List<int> Zone { get => zone; }
            public static List<int> Location { get => location; }

        }

        public class ScrPatchValue
        {
            public int id { get; set; }
            public string pattern { get; set; }
            public int offset { get; set; }
            public int bytes_to_read { get; set; }
        }

        public class ScrPatches
        {
            public string patch_name { get; set; }
            public string script_name { get; set; }
            public string pattern { get; set; }
            public int offset { get; set; }
            public string bytes_to_patch { get; set; }
            public byte[] original_bytes { get; set; }
            public List<ScrPatchValue> values { get; set; }
            public bool dev { get; set; }

            // Patches that only belong in the script while a feature needs them; the
            // runner leaves them out unless that feature is active ("templates":
            // PreciseTemplates.Active) and takes them back out afterwards.
            public string trigger { get; set; }

            // A payload for the extra code pages behind the script (ScriptSpace): bytes_to_patch
            // goes to pc page_base + offset, assembled for that address, and no pattern is scanned.
            // It is only written when the script's extra pages start at page_base.
            public bool page { get; set; }
            public int page_base { get; set; }

            // A patch that calls into the extra pages: left out until every page payload of its
            // script is in.
            public bool needs_page { get; set; }

            // Defaults to true so every existing entry keeps working: the field
            // is absent from most of scrpatches.json, and an absent bool would
            // otherwise deserialize to false and silently disable the patch.
            // Set it to false to park a patch whose pattern broke on a game
            // update, without losing the pattern itself.
            public bool enabled { get; set; } = true;
        }

        public class Prop
        {
            public string Native;
            public string Name;
            public string Category;


            // The hash is kept, because lookups compare it for all ~18 500 props; hashing the
            // name on every read made the prop timing list freeze the app. Native is a public
            // field, so the hash is computed again when it changes.
            private uint _hash;
            private string _hashOf;

            public int Integer => unchecked((int)UInt);

            public uint UInt
            {
                get
                {
                    if (!ReferenceEquals(_hashOf, Native))
                    {
                        _hash = joaat(Native ?? "");
                        _hashOf = Native;
                    }
                    return _hash;
                }
            }

            public string Hex => Integer.ToString("X");

            public Prop(string native, string name, string category)
            {
                this.Native = native;
                this.Name = name;
                this.Category = category;
            }

            private uint joaat(string Native)
            {
                uint num1 = 0;

                foreach (uint num2 in Encoding.UTF8.GetBytes(Native))
                {
                    uint num3 = num1 + num2;
                    uint num4 = num3 + (num3 << 10);
                    num1 = num4 ^ num4 >> 6;
                }
                uint num5 = num1 + (num1 << 3);
                uint num6 = num5 ^ num5 >> 11;
                return num6 + (num6 << 15);
            }

            public override string ToString()
            {
                return this.Name;
            }
        }

        public class Weapon
        {
            public string Native;
            public string Category;
            public string Hex;
            public int Int32;
            public uint UInt32;

            public Weapon(string native, string category, string hex, int int32, uint uInt32)
            {
                Native = native;
                Category = category;
                Hex = hex;
                Int32 = int32;
                UInt32 = uInt32;
            }

            public override string ToString()
            {
                return this.Native;
            }

        }

        public class Actor
        {
            public string Name;
            public uint UInt32;
            public string Model;

            public Actor(string name, uint uInt32)
            {
                Name = name;
                UInt32 = uInt32;
            }

            public int Int32
            {
                get => unchecked((int)UInt32);
            }

            public string Hex
            {
                get => UInt32.ToString("X");
            }

            public override string ToString()
            {
                return this.Name;
            }

        }

        public class Vehicle
        {
            public string Native;
            public string Category;
            public string Hex;
            public int Int32;
            public uint Uint32;

            public Vehicle(string native, string hex, uint uint32, int int32, string category)
            {
                Native = native;
                Hex = hex;
                Uint32 = uint32;
                Int32 = int32;
                Category = category;
            }

            public override string ToString()
            {
                return this.Native;
            }
        }

        public class Arena
        {
            public string Theme;
            public string Variation;

            public Arena(string Theme, string Variation)
            {
                this.Theme = Theme;
                this.Variation = Variation;
            }
        }

        public class VehClass : UIElement
        {
            
            public string Name
            {
                get 
                { 
                    return (string)GetValue(NameProperty); 
                }
                set 
                { 
                    SetValue(NameProperty, value);
                }
            }
            public int Index;

            public VehClass(string name, int index)
            {
                Name = name;
                Index = index;
            }

            public static readonly DependencyProperty NameProperty =
                DependencyProperty.Register("Name", typeof(string), typeof(VehClass));

            public override string ToString()
            {
                return this.Name;
            }
        }

        public class MPEntry : INotifyPropertyChanged
        {
            private string name;
            private List<string> address;
            private string displayName;
            private int integerValue;
            private string hexValue;

            public string Name
            {
                get => name;
                set
                {
                    value = (value ?? string.Empty).Trim();
                    if (name == value)
                        return;

                    name = value;
                    UpdateDisplayName();
                    OnPropertyChanged();
                }
            }

            public List<string> Address
            {
                get => address;
                set
                {
                    address = value ?? new List<string>();
                    OnPropertyChanged();
                }
            }

            public string DisplayName => displayName;

            public int IntegerValue
            {
                get => integerValue;
                set
                {
                    if (integerValue == value)
                        return;

                    integerValue = value;
                    HexValue = integerValue.ToString("X8");
                    UpdateDisplayName();
                    OnPropertyChanged();
                }
            }

            public string HexValue
            {
                get => hexValue;
                private set
                {
                    value = (value ?? string.Empty).ToUpperInvariant();
                    if (hexValue == value)
                        return;

                    hexValue = value;
                    OnPropertyChanged();
                }
            }

            public MPEntry(string name, List<string> address)
                : this(name, address, 0)
            {
            }

            public MPEntry(string name, List<string> address, int integerValue)
                : this(name, address, integerValue, integerValue.ToString("X8"))
            {
            }

            public MPEntry(string name, List<string> address, int integerValue, string hexValue)
            {
                this.address = address ?? new List<string>();
                this.integerValue = integerValue;
                this.hexValue = string.IsNullOrEmpty(hexValue) ? integerValue.ToString("X8") : hexValue.ToUpperInvariant();
                this.name = (name ?? string.Empty).Trim();

                UpdateDisplayName();
            }

            private void UpdateDisplayName()
            {
                var label = IsUnknownName() ? "unknown native" : name;
                var composed = $"{label} \u00B7 {integerValue} \u00B7 {HexValue}";
                if (!string.Equals(displayName, composed, StringComparison.Ordinal))
                {
                    displayName = composed;
                    OnPropertyChanged(nameof(DisplayName));
                }
            }

            private bool IsUnknownName()
            {
                if (string.IsNullOrWhiteSpace(name))
                {
                    return true;
                }

                return int.TryParse(name, out var parsedValue) && parsedValue == integerValue;
            }

            public override string ToString()
            {
                return DisplayName;
            }

            public event PropertyChangedEventHandler PropertyChanged;
            protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
            {
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
            }
        }



    }
}
