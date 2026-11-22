using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ArenaKeepRacing
{
    internal static class CourseBuilder
    {
        internal const string RootName = "KeepRacingParkour";

        private static readonly FieldInfo PieceIndexField = AccessTools.Field(typeof(ArenaRaceTrackPiece), "pieceIndex");

        internal static int PieceIndex(ArenaRaceTrackPiece piece)
        {
            if (piece == null || PieceIndexField == null) return 0;
            return (int)PieceIndexField.GetValue(piece);
        }

        internal static readonly string[] CourseIds = RaceZh.CourseIds;

        internal static string DisplayName(string id)
        {
            switch (RaceZh.CourseId(id))
            {
                case "Parkour": return "跑酷";
                case "Stairs": return "台阶";
                case "Tight": return "窄道";
                case "Zigzag": return "急弯";
                case "Mix": return "混合跑酷";
                case "Random": return "随机";
                default: return "原版";
            }
        }

        internal static string Resolve(string configured)
        {
            string id = RaceZh.CourseId(configured);
            if (id == "Vanilla") return "Vanilla";
            if (id == "Random")
            {
                if (!string.IsNullOrEmpty(ActiveResolved) && ActiveResolved != "Random")
                    return ActiveResolved;
                string[] pool = { "Parkour", "Stairs", "Tight", "Zigzag" };
                int seed = 0;
                if (Photon.Pun.PhotonNetwork.InRoom && Photon.Pun.PhotonNetwork.CurrentRoom != null)
                    seed = Photon.Pun.PhotonNetwork.CurrentRoom.Name.GetHashCode();
                ActiveResolved = pool[Mathf.Abs(seed) % pool.Length];
                return ActiveResolved;
            }
            return id;
        }

        internal static string ActiveResolved = "";

        internal static void ResetRandom()
        {
            ActiveResolved = "";
        }

        internal static void ApplyRotation(ArenaRace race, string course)
        {
            if (race == null || course == "Vanilla") return;
            switch (course)
            {
                case "Tight":
                    race.trackRotationMin = 0f;
                    race.trackRotationMax = 8f;
                    break;
                case "Zigzag":
                    race.trackRotationMin = -48f;
                    race.trackRotationMax = 48f;
                    break;
                case "Stairs":
                    race.trackRotationMin = -10f;
                    race.trackRotationMax = 10f;
                    break;
                default:
                    race.trackRotationMin = -22f;
                    race.trackRotationMax = 22f;
                    break;
            }
        }

        internal static void Dress(ArenaRaceTrackPiece piece)
        {
            if (piece == null) return;
            int index = PieceIndex(piece);
            if (index <= 0) return;
            if (piece.transform.Find(RootName) != null) return;

            string course = Resolve(ArenaKeepRacingPlugin.Course != null
                ? ArenaKeepRacingPlugin.Course.Value
                : "Vanilla");
            if (course == "Vanilla") return;

            string layout = course;
            if (course == "Mix")
            {
                string[] pool = { "Parkour", "Stairs", "Tight", "Zigzag" };
                layout = pool[Mathf.Abs(index) % pool.Length];
            }

            var root = new GameObject(RootName);
            root.transform.SetParent(piece.transform, false);
            root.layer = piece.gameObject.layer;

            Material mat = FirstMaterial(piece);
            Vector2 ext = LocalExtents(piece);
            float halfW = Mathf.Clamp(ext.x, 2.2f, 6f);
            float halfL = Mathf.Clamp(ext.y, 4f, 14f);

            switch (layout)
            {
                case "Stairs":
                    BuildStairs(root.transform, mat, piece.gameObject.layer, halfW, halfL);
                    break;
                case "Tight":
                    BuildTight(root.transform, mat, piece.gameObject.layer, halfW, halfL);
                    break;
                case "Zigzag":
                    BuildZigzag(root.transform, mat, piece.gameObject.layer, halfW, halfL, index);
                    break;
                default:
                    BuildParkour(root.transform, mat, piece.gameObject.layer, halfW, halfL, index);
                    break;
            }
        }

        // 赛车体量：单块 ≤4.2m，台阶 ≤0.28m，累计抬升 ≤0.85m，通道 ≥1.6m，不伸出本赛段。
        private const float MaxBoxLen = 4.2f;
        private const float LaneMin = 1.6f;
        private const float StepH = 0.22f;

        private static float CapLen(float wanted, float halfL)
        {
            return Mathf.Min(wanted, MaxBoxLen, halfL * 1.9f);
        }

        private static void BuildParkour(Transform parent, Material mat, int layer, float halfW, float halfL, int index)
        {
            float side = (index & 1) == 0 ? -1f : 1f;
            float len = CapLen(Mathf.Min(3.4f, halfL * 0.42f), halfL);
            float pad = halfL * 0.08f;
            float z0 = -halfL + pad + len * 0.5f;
            float z1 = z0 + len * 0.72f;
            if (z1 + len * 0.5f > halfL - pad)
                z1 = halfL - pad - len * 0.5f;

            Box(parent, mat, layer,
                new Vector3(0f, StepH * 0.5f, z0),
                new Vector3(halfW * 1.15f, StepH, len),
                Vector3.zero);
            Box(parent, mat, layer,
                new Vector3(side * halfW * 0.12f, StepH + StepH * 0.5f, z1),
                new Vector3(halfW * 1.05f, StepH, len),
                Vector3.zero);

            float wallLen = CapLen(Mathf.Min(halfL * 0.7f, 3.6f), halfL);
            float wallX = -side * (halfW - 0.28f);
            Box(parent, mat, layer,
                new Vector3(wallX, 0.28f, (z0 + z1) * 0.5f),
                new Vector3(0.4f, 0.56f, wallLen),
                Vector3.zero);
        }

        private static void BuildStairs(Transform parent, Material mat, int layer, float halfW, float halfL)
        {
            const int steps = 4;
            float len = CapLen(Mathf.Min(1.7f, halfL * 0.32f), halfL);
            float overlap = 0.4f;
            float pitch = Mathf.Max(len - overlap, 0.7f);
            float startZ = -halfL * 0.55f;
            float lastEnd = startZ + (steps - 1) * pitch + len * 0.5f;
            if (lastEnd > halfL * 0.9f)
            {
                float span = halfL * 1.4f;
                pitch = span / (steps - 0.2f);
                startZ = -span * 0.5f;
                len = Mathf.Min(len, pitch + overlap);
            }
            for (int i = 0; i < steps; i++)
            {
                float z = startZ + i * pitch;
                float y = StepH * (i + 0.5f);
                Box(parent, mat, layer,
                    new Vector3(0f, y, z),
                    new Vector3(halfW * 1.2f, StepH, len),
                    Vector3.zero);
            }
        }

        private static void BuildTight(Transform parent, Material mat, int layer, float halfW, float halfL)
        {
            float inner = Mathf.Max(LaneMin, Mathf.Min(halfW * 0.7f, halfW * 2f - 0.8f));
            float wallT = 0.4f;
            float x = inner * 0.5f + wallT * 0.5f;
            float len = CapLen(halfL * 1.7f, halfL);
            Box(parent, mat, layer,
                new Vector3(-x, 0.55f, 0f),
                new Vector3(wallT, 1.1f, len),
                Vector3.zero);
            Box(parent, mat, layer,
                new Vector3(x, 0.55f, 0f),
                new Vector3(wallT, 1.1f, len),
                Vector3.zero);
        }

        private static void BuildZigzag(Transform parent, Material mat, int layer, float halfW, float halfL, int index)
        {
            float dir = (index & 1) == 0 ? 1f : -1f;
            float barH = 0.55f;
            float barW = Mathf.Min(halfW * 0.7f, halfW * 2f - LaneMin - 0.2f);
            if (barW < 0.8f) barW = 0.8f;
            float zOff = Mathf.Min(halfL * 0.28f, 2.2f);
            Box(parent, mat, layer,
                new Vector3(dir * (halfW - barW * 0.5f), barH * 0.5f, -zOff),
                new Vector3(barW, barH, 0.5f),
                Vector3.zero);
            Box(parent, mat, layer,
                new Vector3(-dir * (halfW - barW * 0.5f), barH * 0.5f, zOff),
                new Vector3(barW, barH, 0.5f),
                Vector3.zero);
        }

        private static void Box(Transform parent, Material mat, int layer, Vector3 localPos, Vector3 scale, Vector3 euler)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "ParkourBox";
            go.layer = layer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.transform.localEulerAngles = euler;
            var renderer = go.GetComponent<MeshRenderer>();
            if (renderer != null && mat != null) renderer.sharedMaterial = mat;
        }

        private static Material FirstMaterial(ArenaRaceTrackPiece piece)
        {
            var renderers = piece.GetComponentsInChildren<MeshRenderer>();
            foreach (var renderer in renderers)
            {
                if (renderer != null && renderer.sharedMaterial != null)
                    return renderer.sharedMaterial;
            }
            return null;
        }

        private static Vector2 LocalExtents(ArenaRaceTrackPiece piece)
        {
            var t = piece.transform;
            var renderers = piece.GetComponentsInChildren<MeshRenderer>();
            float x = 3f;
            float z = 6f;
            foreach (var renderer in renderers)
            {
                if (renderer == null) continue;
                Bounds b = renderer.bounds;
                Vector3[] corners =
                {
                    new Vector3(b.min.x, b.min.y, b.min.z),
                    new Vector3(b.min.x, b.min.y, b.max.z),
                    new Vector3(b.max.x, b.min.y, b.min.z),
                    new Vector3(b.max.x, b.min.y, b.max.z),
                };
                foreach (var c in corners)
                {
                    Vector3 lp = t.InverseTransformPoint(c);
                    x = Mathf.Max(x, Mathf.Abs(lp.x));
                    z = Mathf.Max(z, Mathf.Abs(lp.z));
                }
            }
            return new Vector2(x, z);
        }
    }
}
