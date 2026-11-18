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
        public const string PluginVersion = "1.3.0";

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
        internal static readonly FieldInfo AvatarDisabled = AccessTools.Field(typeof(PlayerAvatar), "isDisabled");
        internal static readonly FieldInfo AvatarSteamId = AccessTools.Field(typeof(PlayerAvatar), "steamID");

        internal static PlayerAvatar LastStanding;
        internal static bool Awarding;

        private Font _font;
        private GUIStyle _hud;
        private GUIStyle _board;
        private Texture2D _white;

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
            if (state == 4 || state == 5) FriendBoard.Tick(race);
        }

        private void OnGUI()
        {
            if (!Enabled.Value) return;
            var race = ArenaRace.instance;
            if (race == null) return;
            int state = RaceState(race);
            if (state != 4 && state != 5) return;

            EnsureHud();
            int alive = GetAliveCount();
            int piece = LocalPiece(race);
            int finish = FinishPieceCount.Value;
            string map = CourseBuilder.DisplayName(CourseBuilder.Resolve(Course != null ? Course.Value : "Vanilla"));
            string line = finish > 0
                ? $"{map}    还在跑 {alive} 人    赛段 {Mathf.Max(0, piece)} / {finish} 终点"
                : $"{map}    还在跑 {alive} 人    赛段 {Mathf.Max(0, piece)}    无终点";

            float w = Screen.width * 0.42f;
            var rect = new Rect((Screen.width - w) * 0.5f, Screen.height * 0.06f, w, 36f);
            GUI.color = new Color(0f, 0f, 0f, 0.45f);
            GUI.DrawTexture(rect, _white);
            GUI.color = Color.white;
            GUI.Label(rect, line, _hud);

            float panelW = Mathf.Clamp(Screen.width * 0.22f, 220f, 360f);
            float y = Screen.height * 0.12f;
            if (ShowLiveBoard != null && ShowLiveBoard.Value)
                DrawLiveBoard(new Rect(16f, y, panelW, Screen.height * 0.42f), finish);
            if (ShowFriendBoard != null && ShowFriendBoard.Value)
                DrawCareerBoard(new Rect(Screen.width - panelW - 16f, y, panelW, Screen.height * 0.42f));
        }

        private void DrawLiveBoard(Rect area, int finish)
        {
            var rows = FriendBoard.Live;
            if (rows == null || rows.Count == 0) return;
            int shown = Mathf.Min(rows.Count, 8);
            float h = 28f + shown * 22f + 10f;
            area.height = Mathf.Min(area.height, h);
            GUI.color = new Color(0f, 0f, 0f, 0.5f);
            GUI.DrawTexture(area, _white);
            GUI.color = Color.white;
            GUI.Label(new Rect(area.x + 10f, area.y + 4f, area.width - 20f, 24f), "本局排行（赛段）", _board);
            for (int i = 0; i < shown; i++)
            {
                var row = rows[i];
                string mark = row.alive ? "跑" : "掉";
                string goal = finish > 0 && row.piece >= finish ? " 完赛" : "";
                string text = $"#{i + 1}  {ShortName(row.name)}   赛段 {Mathf.Max(0, row.piece)}  {mark}{goal}";
                GUI.Label(new Rect(area.x + 10f, area.y + 28f + i * 22f, area.width - 20f, 22f), text, _board);
            }
        }

        private void DrawCareerBoard(Rect area)
        {
            var career = FriendBoard.Career();
            if (career == null || career.Count == 0) return;
            int shown = Mathf.Min(career.Count, 8);
            float h = 28f + shown * 22f + 10f;
            area.height = Mathf.Min(area.height, h);
            GUI.color = new Color(0f, 0f, 0f, 0.5f);
            GUI.DrawTexture(area, _white);
            GUI.color = Color.white;
            GUI.Label(new Rect(area.x + 10f, area.y + 4f, area.width - 20f, 24f), "好友最佳赛段", _board);
            for (int i = 0; i < shown; i++)
            {
                var rec = career[i];
                string text = $"#{i + 1}  {ShortName(rec.name)}   最佳 {rec.bestPiece}  完赛 {rec.finishes}";
                GUI.Label(new Rect(area.x + 10f, area.y + 28f + i * 22f, area.width - 20f, 22f), text, _board);
            }
        }

        private static string ShortName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "?";
            return name.Length <= 12 ? name : name.Substring(0, 12);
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

        internal static int LocalPiece(ArenaRace race)
        {
            var map = VehicleCurrentPiece != null
                ? VehicleCurrentPiece.GetValue(race) as Dictionary<ItemVehicle, int>
                : null;
            if (map == null || map.Count == 0) return 0;
            int best = 0;
            foreach (var pair in map)
            {
                if (pair.Key != null && pair.Value > best) best = pair.Value;
            }
            return best;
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

        internal static PlayerAvatar FirstAlive()
        {
            foreach (var p in SemiFunc.PlayerGetAll())
            {
                if (p != null && !IsDisabled(p)) return p;
            }
            return null;
        }

        internal static void RememberStanding()
        {
            var alive = FirstAlive();
            if (alive != null) LastStanding = alive;
        }

        internal static void AwardIfNeeded(ArenaRace race, PlayerAvatar winner)
        {
            if (!Enabled.Value || race == null || winner == null || Awarding) return;
            if ((bool)CrownGoingToPieceEnd.GetValue(race)) return;
            Awarding = true;
            LastStanding = winner;
            CommitBoard();
            WinnerPlayer.SetValue(race, winner);

            string steam = SteamId(winner);
            if (SessionManager.instance != null)
                SessionManager.instance.crownedPlayerSteamID = steam;
            if (StatsManager.instance != null)
                StatsManager.instance.UpdateCrown(steam);

            var view = PhotonViewField.GetValue(race) as PhotonView;
            int winnerView = winner.photonView != null ? winner.photonView.ViewID : 0;
            if (SemiFunc.IsMultiplayer() && view != null)
            {
                view.RPC("SetWinnerRPC", RpcTarget.All, winnerView);
                view.RPC("CrownGoToPieceEndRPC", RpcTarget.All);
            }
            else
            {
                AccessTools.Method(typeof(ArenaRace), "SetWinnerRPC")
                    .Invoke(race, new object[] { winnerView, default(PhotonMessageInfo) });
                AccessTools.Method(typeof(ArenaRace), "CrownGoToPieceEndRPC")
                    .Invoke(race, new object[] { default(PhotonMessageInfo) });
            }
            Instance.Logger.LogInfo($"[Race] winner steam {steam} piece-end crown.");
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
            if (!Enabled.Value || !SemiFunc.IsMasterClientOrSingleplayer()) return;
            int finish = FinishPieceCount.Value;
            if (finish <= 0) return;
            if (pieceIndex < finish) return;
            if (!IsRaceActive(race)) return;
            var winner = FirstAlive();
            if (winner == null) winner = LastStanding;
            AwardIfNeeded(race, winner);
        }

        private void EnsureHud()
        {
            if (_white == null)
            {
                _white = new Texture2D(1, 1);
                _white.SetPixel(0, 0, Color.white);
                _white.Apply();
            }
            if (_hud != null) return;
            try
            {
                _font = Font.CreateDynamicFontFromOSFont(new[]
                {
                    "Microsoft YaHei UI",
                    "Microsoft YaHei",
                    "SimHei",
                }, 22);
            }
            catch
            {
                _font = null;
            }
            _hud = new GUIStyle
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = Mathf.RoundToInt(Screen.height / 42f),
                font = _font,
                normal = { textColor = Color.white },
            };
            _board = new GUIStyle
            {
                alignment = TextAnchor.MiddleLeft,
                fontSize = Mathf.Max(14, Mathf.RoundToInt(Screen.height / 54f)),
                font = _font,
                normal = { textColor = Color.white },
            };
        }
    }

    [HarmonyPatch(typeof(ArenaRace), "PlayerAliveCheck")]
    internal static class PlayerAliveCheckPatch
    {
        private static void Prefix(ArenaRace __instance, out int __state)
        {
            __state = -1;
            if (!ArenaKeepRacingPlugin.Enabled.Value) return;
            if (ArenaKeepRacingPlugin.NumberOfPlayers == null) return;
            __state = (int)ArenaKeepRacingPlugin.NumberOfPlayers.GetValue(__instance);
            ArenaKeepRacingPlugin.NumberOfPlayers.SetValue(__instance, 1);
        }

        private static void Postfix(ArenaRace __instance, int __state)
        {
            if (__state >= 0)
                ArenaKeepRacingPlugin.NumberOfPlayers.SetValue(__instance, __state);

            if (!ArenaKeepRacingPlugin.Enabled.Value) return;
            int alive = ArenaKeepRacingPlugin.GetAliveCount();
            if (alive >= 1) ArenaKeepRacingPlugin.RememberStanding();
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
            if (ArenaKeepRacingPlugin.Awarding) return true;
            if (!SemiFunc.IsMasterClientOrSingleplayer()) return true;

            var last = ArenaKeepRacingPlugin.LastStanding;
            if (last == null) return true;
            ArenaKeepRacingPlugin.AwardIfNeeded(__instance, last);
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
            ArenaKeepRacingPlugin.TryFinishByPiece(__instance, _pieceIndex);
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
            ArenaKeepRacingPlugin.Log($"[Race] course {course}");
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
        public static bool Prefix(ref IEnumerator __result)
        {
            if (ArenaKeepRacingPlugin.AllowSoloRace == null || !ArenaKeepRacingPlugin.AllowSoloRace.Value)
                return true;
            __result = Empty();
            ArenaKeepRacingPlugin.Log("[Race] skip SaveKeeper solo restore so the race can start.");
            return false;
        }

        private static IEnumerator Empty()
        {
            yield break;
        }
    }
}
