using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using ExitGames.Client.Photon;
using HarmonyLib;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;

namespace ArenaKeepRacing
{
    [Serializable]
    public class FriendRecord
    {
        public string steamId = "";
        public string name = "";
        public int bestPiece;
        public int races;
        public int finishes;
        public string course = "";
    }

    [Serializable]
    public class FriendBoardFile
    {
        public FriendRecord[] records = new FriendRecord[0];
    }

    public class LiveRow
    {
        public string steamId;
        public string name;
        public int piece;
        public bool alive;
    }

    internal static class FriendBoard
    {
        internal const byte EventCode = 175;

        internal static readonly FieldInfo PlayerVehicleMap = AccessTools.Field(typeof(ArenaRace), "playerVehicleMap");
        internal static readonly FieldInfo PlayerNameField = AccessTools.Field(typeof(PlayerAvatar), "playerName");

        internal static readonly List<LiveRow> Live = new List<LiveRow>();
        internal static readonly Dictionary<string, int> SessionBest = new Dictionary<string, int>();
        internal static readonly Dictionary<string, string> SessionNames = new Dictionary<string, string>();

        private static List<FriendRecord> _career = new List<FriendRecord>();
        private static string _path;
        private static float _nextSend;
        private static bool _loaded;
        private static bool _committed;

        internal static void Init(string pluginFolder)
        {
            _path = Path.Combine(pluginFolder, "friend-board.json");
            Load();
        }

        internal static void BeginRace()
        {
            SessionBest.Clear();
            SessionNames.Clear();
            Live.Clear();
            _committed = false;
        }

        internal static string DisplayName(PlayerAvatar player)
        {
            if (player == null) return "?";
            if (PlayerNameField != null)
            {
                string n = PlayerNameField.GetValue(player) as string;
                if (!string.IsNullOrEmpty(n)) return n;
            }
            return player.name;
        }

        internal static void Tick(ArenaRace race)
        {
            BuildLocal(race);
            if (SemiFunc.IsMasterClientOrSingleplayer() && Time.unscaledTime >= _nextSend)
            {
                _nextSend = Time.unscaledTime + 0.4f;
                Send();
            }
        }

        internal static IList<FriendRecord> Career()
        {
            if (!_loaded) Load();
            _career.Sort((a, b) => b.bestPiece.CompareTo(a.bestPiece));
            return _career;
        }

        internal static void CommitRace(string course, int finishPiece)
        {
            if (_committed) return;
            _committed = true;
            if (SessionBest.Count == 0) return;
            if (!_loaded) Load();
            foreach (var pair in SessionBest)
            {
                string id = pair.Key;
                if (string.IsNullOrEmpty(id)) continue;
                FriendRecord rec = null;
                foreach (var existing in _career)
                {
                    if (existing.steamId == id) { rec = existing; break; }
                }
                if (rec == null)
                {
                    rec = new FriendRecord { steamId = id };
                    _career.Add(rec);
                }
                SessionNames.TryGetValue(id, out string name);
                if (!string.IsNullOrEmpty(name)) rec.name = name;
                rec.races++;
                if (pair.Value > rec.bestPiece) rec.bestPiece = pair.Value;
                if (finishPiece > 0 && pair.Value >= finishPiece) rec.finishes++;
                rec.course = course ?? rec.course;
            }
            Save();
            ArenaKeepRacingPlugin.Log($"[Race] friend board saved ({_career.Count} friends).");
        }

        internal static void OnEvent(EventData photonEvent)
        {
            if (photonEvent == null || photonEvent.Code != EventCode) return;
            if (SemiFunc.IsMasterClientOrSingleplayer()) return;
            var data = photonEvent.CustomData as object[];
            if (data == null || data.Length < 4) return;
            var names = data[0] as string[];
            var pieces = data[1] as int[];
            var alives = data[2] as bool[];
            var steams = data[3] as string[];
            if (names == null || pieces == null || alives == null || steams == null) return;
            Live.Clear();
            int n = Mathf.Min(names.Length, Mathf.Min(pieces.Length, Mathf.Min(alives.Length, steams.Length)));
            for (int i = 0; i < n; i++)
            {
                Live.Add(new LiveRow
                {
                    name = names[i] ?? "?",
                    piece = pieces[i],
                    alive = alives[i],
                    steamId = steams[i] ?? "",
                });
                RememberSession(steams[i], names[i], pieces[i]);
            }
            Live.Sort(CompareLive);
        }

        private static void BuildLocal(ArenaRace race)
        {
            var players = SemiFunc.PlayerGetAll();
            if (players == null || players.Count == 0) return;

            var vehicles = PlayerVehicleMap != null
                ? PlayerVehicleMap.GetValue(race) as Dictionary<PlayerAvatar, ItemVehicle>
                : null;
            var pieces = ArenaKeepRacingPlugin.VehicleCurrentPiece != null
                ? ArenaKeepRacingPlugin.VehicleCurrentPiece.GetValue(race) as Dictionary<ItemVehicle, int>
                : null;

            var rows = new List<LiveRow>();
            foreach (var player in players)
            {
                if (player == null) continue;
                int piece = 0;
                if (vehicles != null && pieces != null && vehicles.TryGetValue(player, out var vehicle) && vehicle != null)
                    pieces.TryGetValue(vehicle, out piece);
                string name = DisplayName(player);
                string steam = ArenaKeepRacingPlugin.SteamId(player);
                bool alive = !ArenaKeepRacingPlugin.IsDisabled(player);
                rows.Add(new LiveRow { name = name, steamId = steam, piece = piece, alive = alive });
                RememberSession(steam, name, piece);
            }
            if (rows.Count == 0) return;
            rows.Sort(CompareLive);
            Live.Clear();
            Live.AddRange(rows);
        }

        private static void RememberSession(string steam, string name, int piece)
        {
            if (string.IsNullOrEmpty(steam)) return;
            SessionNames[steam] = name ?? "";
            if (!SessionBest.TryGetValue(steam, out int best) || piece > best)
                SessionBest[steam] = piece;
        }

        private static int CompareLive(LiveRow a, LiveRow b)
        {
            int d = b.piece.CompareTo(a.piece);
            if (d != 0) return d;
            if (a.alive != b.alive) return a.alive ? -1 : 1;
            return string.CompareOrdinal(a.name, b.name);
        }

        private static void Send()
        {
            if (!PhotonNetwork.InRoom || Live.Count == 0) return;
            var names = new string[Live.Count];
            var pieces = new int[Live.Count];
            var alives = new bool[Live.Count];
            var steams = new string[Live.Count];
            for (int i = 0; i < Live.Count; i++)
            {
                names[i] = Live[i].name;
                pieces[i] = Live[i].piece;
                alives[i] = Live[i].alive;
                steams[i] = Live[i].steamId;
            }
            PhotonNetwork.RaiseEvent(
                EventCode,
                new object[] { names, pieces, alives, steams },
                new RaiseEventOptions { Receivers = ReceiverGroup.Others },
                SendOptions.SendUnreliable);
        }

        private static void Load()
        {
            _loaded = true;
            _career.Clear();
            if (string.IsNullOrEmpty(_path) || !File.Exists(_path)) return;
            try
            {
                var file = JsonUtility.FromJson<FriendBoardFile>(File.ReadAllText(_path));
                if (file != null && file.records != null)
                    _career.AddRange(file.records);
            }
            catch (Exception e)
            {
                ArenaKeepRacingPlugin.Log("[Race] friend board load failed: " + e.Message);
            }
        }

        private static void Save()
        {
            if (string.IsNullOrEmpty(_path)) return;
            try
            {
                var file = new FriendBoardFile { records = _career.ToArray() };
                File.WriteAllText(_path, JsonUtility.ToJson(file, true));
            }
            catch (Exception e)
            {
                ArenaKeepRacingPlugin.Log("[Race] friend board save failed: " + e.Message);
            }
        }
    }
}
