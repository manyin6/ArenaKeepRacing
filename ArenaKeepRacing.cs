using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using ExitGames.Client.Photon;
using HarmonyLib;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;

namespace ArenaKeepRacing
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class ArenaKeepRacingPlugin : BaseUnityPlugin, IOnEventCallback
    {
        public const string PluginGuid = "yue.ArenaKeepRacing";
        public const string PluginName = "败者赛车";
        public const string PluginVersion = "1.4.2";

        internal static ArenaKeepRacingPlugin Instance;
        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<int> FinishPieceCount;
        internal static ConfigEntry<bool> AlwaysRace;
        internal static ConfigEntry<bool> AllowSoloRace;
        internal static ConfigEntry<string> Course;
        internal static ConfigEntry<bool> ShowLiveBoard;
        internal static ConfigEntry<bool> ShowFriendBoard;

        internal static readonly FieldInfo NumberOfPlayers = AccessTools.Field(typeof(ArenaRace), "numberOfPlayers");
        internal static readonly FieldInfo PlayersAlive = AccessTools.Field(typeof(ArenaRace), "playersAlive");
        internal static readonly FieldInfo CurrentState = AccessTools.Field(typeof(ArenaRace), "currentState");
        internal static readonly FieldInfo WinnerPlayer = AccessTools.Field(typeof(ArenaRace), "winnerPlayer");
        internal static readonly FieldInfo PhotonViewField = AccessTools.Field(typeof(ArenaRace), "photonView");
        internal static readonly FieldInfo VehicleCurrentPiece = AccessTools.Field(typeof(ArenaRace), "vehicleCurrentPiece");
        internal static readonly FieldInfo CrownGoingToPieceEnd = AccessTools.Field(typeof(ArenaRace), "crownGoingToPieceEnd");
        internal static readonly FieldInfo CrownActivated = AccessTools.Field(typeof(ArenaRace), "crownActivated");
        internal static readonly FieldInfo AvatarDisabled = AccessTools.Field(typeof(PlayerAvatar), "isDisabled");
        internal static readonly FieldInfo AvatarSteamId = AccessTools.Field(typeof(PlayerAvatar), "steamID");
        internal static readonly MethodInfo ActivateCrownMethod = AccessTools.Method(typeof(ArenaRace), "ActivateCrown", new[] { typeof(int) });
        internal static readonly MethodInfo CrownGoToPieceEndMethod = AccessTools.Method(typeof(ArenaRace), "CrownGoToPieceEndRPC", new[] { typeof(PhotonMessageInfo) });

        internal static PlayerAvatar LastStanding;
        internal static bool Awarding;

        private readonly RaceBoardUi _boardUi = new RaceBoardUi();

        private void Awake()
        {
            Instance = this;
            bool enabled = TakeOld("Race", "Enabled", true);
            int finish = TakeOld("Race", "Finish Piece Count", 10);
            bool always = TakeOld("Race", "Always Race", true);
            bool solo = TakeOld("Race", "Allow Solo Race", true);
            string course = RaceZh.CourseSetting(TakeOld("Race", "Course", "混合"));
            bool live = TakeOld("Race", "Show Live Ranking", true);
            bool board = TakeOld("Race", "Show Friend Board", true);

            Enabled = Config.Bind("赛车", "启用", enabled, "败者赛车里，别人掉下去之后剩下的人继续跑，直到自己掉下去或跑到终点赛段。");
            FinishPieceCount = Config.Bind("赛车", "终点赛段", finish,
                new ConfigDescription(
                    "终点赛段。跑过这个编号就算到终点。0 = 没有终点，只跑到最后一人掉下去。",
                    new AcceptableValueRange<int>(0, 40)));
            AlwaysRace = Config.Bind("赛车", "总是赛车", always,
                "团灭后 100% 进赛车，不再随机皇冠擂台。");
            AllowSoloRace = Config.Bind("赛车", "单人也可赛车", solo,
                "单人团灭也进赛车。会暂时跳过 SaveKeeper 的「单人死后回档」，打完赛车再回档。");
            Course = Config.Bind("赛车", "赛道", course,
                new ConfigDescription(
                    "赛道布局。原版 / 跑酷 / 台阶 / 窄道 / 急弯 / 混合 / 随机。用游戏里的赛段，在上面加跑酷块。",
                    new AcceptableValueList<string>(CourseBuilder.CourseIds)));
            ShowLiveBoard = Config.Bind("赛车", "显示本局排行", live, "比赛中按当前赛段显示好友排行。");
            ShowFriendBoard = Config.Bind("赛车", "显示好友榜", board, "显示装了本模组的好友历史最佳赛段。");
            RaceZh.ApplyStatic();

            string folder = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? Paths.PluginPath;
            FriendBoard.Init(folder);

            new Harmony(PluginGuid).PatchAll();
            Logger.LogInfo($"{PluginName} {PluginVersion} loaded.");
        }

        internal static void Log(string message)
        {
            if (Instance != null) Instance.Logger.LogInfo(message);
        }

        private T TakeOld<T>(string section, string key, T fallback)
        {
            var def = new ConfigDefinition(section, key);
            if (!Config.ContainsKey(def)) return fallback;
            ConfigEntry<T> entry = Config.Bind(section, key, fallback);
            T value = entry.Value;
            Config.Remove(def);
            return value;
        }

        private void Start()
        {
            try { PhotonNetwork.AddCallbackTarget(this); } catch { }
            var saveKeeper = AccessTools.TypeByName("ZichenSaveKeeperPlugin");
            var restore = saveKeeper != null
                ? AccessTools.Method(saveKeeper, "RestoreSingleplayerSaveAfterDeathLater")
                : null;
            if (restore == null)
            {
                Logger.LogInfo("[Race] SaveKeeper restore not found; solo race still uses SetArenaLevel.");
                return;
            }
            new Harmony(PluginGuid + ".savekeeper").Patch(
                restore,
                new HarmonyMethod(typeof(SkipSaveKeeperSoloRestorePatch), nameof(SkipSaveKeeperSoloRestorePatch.Prefix)));
            Logger.LogInfo("[Race] hooked SaveKeeper solo restore.");
        }

        private void OnDestroy()
        {
            try { PhotonNetwork.RemoveCallbackTarget(this); } catch { }
        }

        public void OnEvent(EventData photonEvent)
        {
            FriendBoard.OnEvent(photonEvent);
        }

        private void Update()
        {
            var race = ArenaRace.instance;
            if (race == null) return;
            int state = RaceState(race);
            if (state == 4)
            {
                RememberStanding(race);
                if (SemiFunc.IsMasterClientOrSingleplayer())
                    TryFinishByPiece(race, BestPiece(race));
            }
            if (state == 4 || state == 5) FriendBoard.Tick(race);
        }

        private void OnGUI()
        {
            if (!Enabled.Value) return;
            var race = ArenaRace.instance;
            if (race == null) return;
            int state = RaceState(race);
            if (state != 4 && state != 5) return;

            _boardUi.Ensure();
            int alive = GetAliveCount();
            int piece = LocalPiece(race);
            int finish = FinishPieceCount.Value;
            string map = CourseBuilder.DisplayName(CourseBuilder.Resolve(Course != null ? Course.Value : "Vanilla"));
            string line = finish > 0
                ? $"{map}   还在跑 {alive} 人   我的赛段 {Mathf.Max(0, piece)} / {finish}"
                : $"{map}   还在跑 {alive} 人   我的赛段 {Mathf.Max(0, piece)}   无终点";
            float progress = finish > 0 ? Mathf.Clamp01(Mathf.Max(0, piece) / (float)finish) : -1f;
            _boardUi.DrawTopBar(line, progress);

            float panelW = Mathf.Clamp(Screen.width * 0.28f, 320f, 460f);
            float y = Screen.height * 0.12f;
            float panelH = Screen.height * 0.5f;
            string me = SteamId(SemiFunc.PlayerGetLocal());
            if (ShowLiveBoard != null && ShowLiveBoard.Value)
                _boardUi.DrawLive(new Rect(16f, y, panelW, panelH), FriendBoard.Live, finish, me);
            if (ShowFriendBoard != null && ShowFriendBoard.Value)
                _boardUi.DrawCareer(new Rect(Screen.width - panelW - 16f, y, panelW, panelH), FriendBoard.Career(), me);
        }

        internal static int RaceState(ArenaRace race)
        {
            if (race == null || CurrentState == null) return -1;
            object state = CurrentState.GetValue(race);
            return state == null ? -1 : (int)state;
        }

        internal static bool IsRaceActive(ArenaRace race)
        {
            return RaceState(race) == 4;
        }

        internal static void CommitBoard()
        {
            string course = CourseBuilder.Resolve(Course != null ? Course.Value : "Vanilla");
            FriendBoard.CommitRace(course, FinishPieceCount != null ? FinishPieceCount.Value : 0);
        }

        internal static int GetAliveCount()
        {
            var list = SemiFunc.PlayerGetAll();
            int n = 0;
            foreach (var p in list)
            {
                if (p != null && !IsDisabled(p)) n++;
            }
            return n;
        }

        internal static int BestPiece(ArenaRace race)
        {
            var pieces = VehicleCurrentPiece != null
                ? VehicleCurrentPiece.GetValue(race) as Dictionary<ItemVehicle, int>
                : null;
            if (pieces == null || pieces.Count == 0) return 0;
            int best = 0;
            foreach (var pair in pieces)
            {
                if (pair.Key != null && pair.Value > best) best = pair.Value;
            }
            return best;
        }

        internal static int LocalPiece(ArenaRace race)
        {
            var pieces = VehicleCurrentPiece != null
                ? VehicleCurrentPiece.GetValue(race) as Dictionary<ItemVehicle, int>
                : null;
            if (pieces == null || pieces.Count == 0) return 0;

            var local = SemiFunc.PlayerGetLocal();
            var vehicles = FriendBoard.PlayerVehicleMap != null
                ? FriendBoard.PlayerVehicleMap.GetValue(race) as Dictionary<PlayerAvatar, ItemVehicle>
                : null;
            if (local != null && vehicles != null && vehicles.TryGetValue(local, out var mine) && mine != null
                && pieces.TryGetValue(mine, out int minePiece))
                return minePiece;

            return BestPiece(race);
        }

        internal static bool IsDisabled(PlayerAvatar player)
        {
            return player == null || AvatarDisabled == null || (bool)AvatarDisabled.GetValue(player);
        }

        internal static string SteamId(PlayerAvatar player)
        {
            if (player == null || AvatarSteamId == null) return "";
            return AvatarSteamId.GetValue(player) as string ?? "";
        }

        internal static bool AvatarOk(PlayerAvatar player)
        {
            return player != null;
        }

        internal static PlayerAvatar FirstAlive()
        {
            foreach (var p in SemiFunc.PlayerGetAll())
            {
                if (p != null && !IsDisabled(p)) return p;
            }
            return null;
        }

        internal static PlayerAvatar LeadDriver(ArenaRace race)
        {
            if (race == null) return null;
            var vehicles = FriendBoard.PlayerVehicleMap != null
                ? FriendBoard.PlayerVehicleMap.GetValue(race) as Dictionary<PlayerAvatar, ItemVehicle>
                : null;
            var pieces = VehicleCurrentPiece != null
                ? VehicleCurrentPiece.GetValue(race) as Dictionary<ItemVehicle, int>
                : null;
            PlayerAvatar lead = null;
            int best = int.MinValue;
            if (vehicles != null)
            {
                foreach (var pair in vehicles)
                {
                    if (pair.Key == null || pair.Value == null) continue;
                    int piece = 0;
                    if (pieces != null) pieces.TryGetValue(pair.Value, out piece);
                    if (lead == null || piece > best)
                    {
                        lead = pair.Key;
                        best = piece;
                    }
                }
            }
            return lead;
        }

        internal static PlayerAvatar PickWinner(ArenaRace race)
        {
            var alive = FirstAlive();
            if (AvatarOk(alive)) return alive;
            if (AvatarOk(LastStanding)) return LastStanding;
            var lead = LeadDriver(race);
            if (AvatarOk(lead)) return lead;
            var local = SemiFunc.PlayerGetLocal();
            if (AvatarOk(local)) return local;
            foreach (var p in SemiFunc.PlayerGetAll())
            {
                if (AvatarOk(p)) return p;
            }
            return null;
        }

        internal static void RememberStanding(ArenaRace race = null)
        {
            var alive = FirstAlive();
            if (AvatarOk(alive))
            {
                LastStanding = alive;
                return;
            }
            if (AvatarOk(LastStanding)) return;
            var fallback = PickWinner(race ?? ArenaRace.instance);
            if (AvatarOk(fallback)) LastStanding = fallback;
        }

        internal static bool CrownIsGoing(ArenaRace race)
        {
            return race != null && CrownGoingToPieceEnd != null && (bool)CrownGoingToPieceEnd.GetValue(race);
        }

        internal static void AwardIfNeeded(ArenaRace race, PlayerAvatar winner)
        {
            if (!Enabled.Value || race == null) return;
            if (CrownIsGoing(race)) return;
            if (Awarding) return;
            if (!AvatarOk(winner))
            {
                Log("[Race] award skipped: no winner");
                return;
            }

            Awarding = true;
            LastStanding = winner;
            try
            {
                CommitBoard();
                WinnerPlayer.SetValue(race, winner);

                string steam = SteamId(winner);
                if (SessionManager.instance != null)
                    SessionManager.instance.crownedPlayerSteamID = steam;
                if (StatsManager.instance != null)
                    StatsManager.instance.UpdateCrown(steam);

                if (CrownActivated != null && !(bool)CrownActivated.GetValue(race) && ActivateCrownMethod != null)
                    ActivateCrownMethod.Invoke(race, new object[] { Math.Max(0, BestPiece(race)) });

                var view = PhotonViewField.GetValue(race) as PhotonView;
                int winnerView = winner.photonView != null ? winner.photonView.ViewID : 0;
                if (SemiFunc.IsMultiplayer() && view != null)
                {
                    view.RPC("SetWinnerRPC", RpcTarget.All, winnerView);
                    view.RPC("CrownGoToPieceEndRPC", RpcTarget.All);
                }
                else if (CrownGoToPieceEndMethod != null)
                {
                    CrownGoToPieceEndMethod.Invoke(race, new object[] { default(PhotonMessageInfo) });
                }
                Log($"[Race] winner steam {steam} piece-end crown.");
            }
            catch (Exception ex)
            {
                Awarding = false;
                Log("[Race] award failed: " + ex);
            }
        }

        internal static Level FindRaceLevel(IList<Level> list)
        {
            if (list == null || list.Count == 0) return null;
            foreach (var level in list)
            {
                if (level == null) continue;
                string name = (level.name ?? "") + " " + (level.NarrativeName ?? "");
                if (name.IndexOf("race", StringComparison.OrdinalIgnoreCase) >= 0) return level;
            }
            return list.Count > 1 ? list[1] : list[0];
        }

        internal static void TryFinishByPiece(ArenaRace race, int pieceIndex)
        {
            if (!Enabled.Value || race == null) return;
            if (!SemiFunc.IsMasterClientOrSingleplayer()) return;
            int finish = FinishPieceCount.Value;
            if (finish <= 0) return;
            int crossed = Math.Max(pieceIndex, BestPiece(race));
            if (crossed < finish) return;
            if (!IsRaceActive(race)) return;
            var winner = PickWinner(race);
            AwardIfNeeded(race, winner);
        }

    }

    [HarmonyPatch(typeof(ArenaRace), "PlayerAliveCheck")]
    internal static class PlayerAliveCheckPatch
    {
        private static void Prefix(ArenaRace __instance, out int __state)
        {
            __state = -1;
            if (!ArenaKeepRacingPlugin.Enabled.Value) return;
            ArenaKeepRacingPlugin.RememberStanding(__instance);
            if (ArenaKeepRacingPlugin.NumberOfPlayers == null) return;
            __state = (int)ArenaKeepRacingPlugin.NumberOfPlayers.GetValue(__instance);
            ArenaKeepRacingPlugin.NumberOfPlayers.SetValue(__instance, 1);
        }

        private static void Postfix(ArenaRace __instance, int __state)
        {
            if (__state >= 0)
                ArenaKeepRacingPlugin.NumberOfPlayers.SetValue(__instance, __state);

            if (!ArenaKeepRacingPlugin.Enabled.Value) return;
            ArenaKeepRacingPlugin.RememberStanding(__instance);
        }
    }

    [HarmonyPatch(typeof(ArenaRace), "StateSet")]
    internal static class StateSetPatch
    {
        private static bool Prefix(ArenaRace __instance, object _state)
        {
            if (!ArenaKeepRacingPlugin.Enabled.Value) return true;
            if (_state == null) return true;
            int value = (int)_state;
            if (value != 6) return true;
            if (!SemiFunc.IsMasterClientOrSingleplayer()) return true;

            if (ArenaKeepRacingPlugin.CrownIsGoing(__instance))
            {
                ArenaKeepRacingPlugin.Log("[Race] skip everyone-loser; crown already going.");
                return false;
            }
            if (ArenaKeepRacingPlugin.Awarding)
            {
                ArenaKeepRacingPlugin.Awarding = false;
                ArenaKeepRacingPlugin.Log("[Race] retry crown after failed award.");
            }

            ArenaKeepRacingPlugin.RememberStanding(__instance);
            var winner = ArenaKeepRacingPlugin.PickWinner(__instance);
            if (winner == null)
            {
                ArenaKeepRacingPlugin.Log("[Race] everyone-loser: no racer to crown.");
                return true;
            }
            ArenaKeepRacingPlugin.AwardIfNeeded(__instance, winner);
            return false;
        }

        private static void Postfix(object _state)
        {
            if (_state == null) return;
            int value = (int)_state;
            if (value == 5 || value == 6) ArenaKeepRacingPlugin.CommitBoard();
        }
    }

    [HarmonyPatch(typeof(ArenaRace), "PiecePassedByPlayer")]
    internal static class PiecePassedPatch
    {
        private static void Postfix(ArenaRace __instance, int _pieceIndex)
        {
            // VehiclePieceAdvancementCheck 传入的是刚离开的赛段，当前赛段是 +1。
            ArenaKeepRacingPlugin.TryFinishByPiece(__instance, _pieceIndex + 1);
        }
    }

    [HarmonyPatch(typeof(ArenaRace), "VehiclePieceAdvancementCheck")]
    internal static class AdvancementPatch
    {
        private static void Postfix(ArenaRace __instance)
        {
            if (!ArenaKeepRacingPlugin.Enabled.Value) return;
            int finish = ArenaKeepRacingPlugin.FinishPieceCount.Value;
            if (finish <= 0) return;
            var map = ArenaKeepRacingPlugin.VehicleCurrentPiece.GetValue(__instance) as Dictionary<ItemVehicle, int>;
            if (map == null) return;
            int best = 0;
            foreach (var pair in map)
            {
                if (pair.Key != null && pair.Value > best) best = pair.Value;
            }
            ArenaKeepRacingPlugin.TryFinishByPiece(__instance, best);
        }
    }

    [HarmonyPatch(typeof(ArenaRace), "StartRace")]
    internal static class StartRacePatch
    {
        private static void Postfix(ArenaRace __instance)
        {
            ArenaKeepRacingPlugin.LastStanding = null;
            ArenaKeepRacingPlugin.Awarding = false;
            FriendBoard.BeginRace();
            string course = CourseBuilder.Resolve(ArenaKeepRacingPlugin.Course != null
                ? ArenaKeepRacingPlugin.Course.Value
                : "Vanilla");
            int finish = ArenaKeepRacingPlugin.FinishPieceCount != null
                ? ArenaKeepRacingPlugin.FinishPieceCount.Value
                : 0;
            ArenaKeepRacingPlugin.Log($"[Race] course {course} finish={finish}");
        }
    }

    [HarmonyPatch(typeof(ArenaRace), "Start")]
    internal static class ArenaRaceStartPatch
    {
        private static void Prefix(ArenaRace __instance)
        {
            CourseBuilder.ResetRandom();
            string course = CourseBuilder.Resolve(ArenaKeepRacingPlugin.Course != null
                ? ArenaKeepRacingPlugin.Course.Value
                : "Vanilla");
            CourseBuilder.ApplyRotation(__instance, course);
        }
    }

    [HarmonyPatch(typeof(ArenaRace), "RegisterTrackPiece")]
    internal static class RegisterTrackPiecePatch
    {
        private static void Postfix(ArenaRaceTrackPiece _trackPiece)
        {
            CourseBuilder.Dress(_trackPiece);
        }
    }

    [HarmonyPatch(typeof(RunManager), "SetArenaLevel")]
    internal static class SetArenaLevelPatch
    {
        private static bool Prefix(RunManager __instance)
        {
            bool always = ArenaKeepRacingPlugin.AlwaysRace != null && ArenaKeepRacingPlugin.AlwaysRace.Value;
            bool soloOk = ArenaKeepRacingPlugin.AllowSoloRace != null && ArenaKeepRacingPlugin.AllowSoloRace.Value;
            if (!always && !soloOk) return true;

            var list = __instance.levelArena;
            if (list == null || list.Count == 0) return true;

            int players = 0;
            var all = SemiFunc.PlayerGetAll();
            if (all != null) players = all.Count;
            bool solo = players <= 1;
            if (solo && !soloOk) return true;
            if (!solo && !always) return true;

            var race = ArenaKeepRacingPlugin.FindRaceLevel(list);
            if (race == null) return true;
            __instance.levelCurrent = race;
            ArenaKeepRacingPlugin.Log($"[Race] arena -> {race.name} (solo={solo})");
            return false;
        }
    }

    internal static class SkipSaveKeeperSoloRestorePatch
    {
        private static int _skips;
        private static float _lastLog = -999f;

        public static bool Prefix(ref IEnumerator __result)
        {
            if (ArenaKeepRacingPlugin.AllowSoloRace == null || !ArenaKeepRacingPlugin.AllowSoloRace.Value)
                return true;
            __result = Empty();
            _skips++;
            // PlayerDeath 在进场时可能连打上百次；每次 LogInfo 写盘会把开局卡死。
            if (_skips == 1 || Time.unscaledTime - _lastLog > 15f)
            {
                ArenaKeepRacingPlugin.Log($"[Race] skip SaveKeeper solo restore (x{_skips}) so the race can start.");
                _lastLog = Time.unscaledTime;
            }
            return false;
        }

        private static IEnumerator Empty()
        {
            yield break;
        }
    }
}
