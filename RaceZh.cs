using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ArenaKeepRacing
{
    internal static class RaceZh
    {
        internal static readonly string[] CourseIds =
        {
            "原版", "跑酷", "台阶", "窄道", "急弯", "混合", "随机"
        };

        private static readonly FieldInfo PlacementSuffixes =
            AccessTools.Field(typeof(ArenaRaceTimerUI), "placementSuffixes");
        internal static readonly FieldInfo AllPlacementsField =
            AccessTools.Field(typeof(ArenaRaceTimerUI), "allPlacementsText");

        internal static void ApplyStatic()
        {
            if (PlacementSuffixes == null) return;
            PlacementSuffixes.SetValue(null, new[] { "1名", "2名", "3名", "4名", "5名", "6名" });
        }

        internal static string CourseId(string configured)
        {
            if (string.IsNullOrEmpty(configured)) return "Vanilla";
            switch (configured)
            {
                case "原版":
                case "Vanilla":
                    return "Vanilla";
                case "跑酷":
                case "Parkour":
                    return "Parkour";
                case "台阶":
                case "Stairs":
                    return "Stairs";
                case "窄道":
                case "Tight":
                    return "Tight";
                case "急弯":
                case "Zigzag":
                    return "Zigzag";
                case "混合":
                case "Mix":
                    return "Mix";
                case "随机":
                case "Random":
                    return "Random";
                default:
                    return configured;
            }
        }

        internal static string CourseSetting(string englishOrChinese)
        {
            switch (CourseId(englishOrChinese))
            {
                case "Parkour": return "跑酷";
                case "Stairs": return "台阶";
                case "Tight": return "窄道";
                case "Zigzag": return "急弯";
                case "Mix": return "混合";
                case "Random": return "随机";
                default: return "原版";
            }
        }

        internal static string Banner(string message)
        {
            if (string.IsNullOrEmpty(message)) return message;
            switch (message)
            {
                case "KING OF THE LOSERS!":
                    return "失败者之王！";
                case "EVERYONE'S A LOSER!":
                    return "每个人都是失败者！";
                case "Last Loser Standing":
                    return "最后的失败者";
                case "Game Over":
                    return "游戏结束";
                case "LOSER":
                    return "失败者";
                default:
                    return message;
            }
        }

        internal static string RankLine(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            return text
                .Replace("1st", "1名")
                .Replace("2nd", "2名")
                .Replace("3rd", "3名")
                .Replace("4th", "4名")
                .Replace("5th", "5名")
                .Replace("6th", "6名")
                .Replace("7th", "7名")
                .Replace("8th", "8名")
                .Replace("9th", "9名")
                .Replace("10th", "10名");
        }
    }

    [HarmonyPatch(typeof(ArenaMessageUI), "ArenaText")]
    internal static class ArenaMessageZhPatch
    {
        private static void Prefix(ref string message)
        {
            message = RaceZh.Banner(message);
        }
    }

    [HarmonyPatch(typeof(ArenaMessageWinUI), "ArenaText")]
    internal static class ArenaWinMessageZhPatch
    {
        private static void Prefix(ref string message)
        {
            message = RaceZh.Banner(message);
        }
    }

    [HarmonyPatch(typeof(ArenaRaceTimerUI), "GetOrdinalSuffix")]
    internal static class OrdinalZhPatch
    {
        private static bool Prefix(ref string __result)
        {
            __result = "名";
            return false;
        }
    }

    [HarmonyPatch(typeof(ArenaRaceTimerUI), "RebuildPlacementText")]
    internal static class PlacementListZhPatch
    {
        private static void Postfix(ArenaRaceTimerUI __instance)
        {
            if (RaceZh.AllPlacementsField == null) return;
            object tmp = RaceZh.AllPlacementsField.GetValue(__instance);
            if (tmp == null) return;
            var prop = AccessTools.Property(tmp.GetType(), "text");
            if (prop == null) return;
            string text = prop.GetValue(tmp, null) as string;
            if (string.IsNullOrEmpty(text)) return;
            string zh = RaceZh.RankLine(text);
            if (zh != text) prop.SetValue(tmp, zh, null);
        }
    }

    [HarmonyPatch(typeof(ArenaRaceTimerUI), "Awake")]
    internal static class PlacementSuffixZhPatch
    {
        private static void Postfix()
        {
            RaceZh.ApplyStatic();
        }
    }
}
