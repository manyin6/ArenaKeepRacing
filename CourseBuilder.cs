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

        internal static readonly string[] CourseIds =
        {
            "Vanilla", "Parkour", "Stairs", "Tight", "Zigzag", "Mix", "Random"
        };

        internal static string DisplayName(string id)
        {
            switch (id)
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
            if (string.IsNullOrEmpty(configured) || configured == "Vanilla") return "Vanilla";
            if (configured == "Random")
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
            return configured;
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

        private static void BuildParkour(Transform parent, Material mat, int layer, float halfW, float halfL, int index)
        {
            float side = (index & 1) == 0 ? -1f : 1f;
            Box(parent, mat, layer,
                new Vector3(0f, 0.12f, -halfL * 0.35f),
                new Vector3(halfW * 1.3f, 0.28f, halfL * 0.55f),
                new Vector3(-16f, 0f, 0f));
            Box(parent, mat, layer,
                new Vector3(side * halfW * 0.15f, 0.85f, halfL * 0.12f),
                new Vector3(halfW * 1.15f, 0.32f, halfL * 0.55f),
                Vector3.zero);
            Box(parent, mat, layer,
                new Vector3(-side * halfW * 0.55f, 0.45f, 0f),
                new Vector3(0.45f, 0.9f, halfL * 0.7f),
                Vector3.zero);
        }

        private static void BuildStairs(Transform parent, Material mat, int layer, float halfW, float halfL)
        {
            float step = halfL * 0.55f;
            for (int i = 0; i < 3; i++)
            {
                float z = -halfL * 0.45f + i * step * 0.7f;
                Box(parent, mat, layer,
                    new Vector3(0f, 0.28f + i * 0.42f, z),
                    new Vector3(halfW * 1.35f, 0.28f, step * 0.65f),
                    Vector3.zero);
            }
        }

        private static void BuildTight(Transform parent, Material mat, int layer, float halfW, float halfL)
        {
            float gap = halfW * 0.55f;
            Box(parent, mat, layer,
                new Vector3(-gap, 0.7f, 0f),
                new Vector3(0.4f, 1.5f, halfL * 1.5f),
                Vector3.zero);
            Box(parent, mat, layer,
                new Vector3(gap, 0.7f, 0f),
                new Vector3(0.4f, 1.5f, halfL * 1.5f),
                Vector3.zero);
        }

        private static void BuildZigzag(Transform parent, Material mat, int layer, float halfW, float halfL, int index)
        {
            float dir = (index & 1) == 0 ? 1f : -1f;
            Box(parent, mat, layer,
                new Vector3(dir * halfW * 0.45f, 0.55f, -halfL * 0.25f),
                new Vector3(halfW * 0.9f, 1.1f, 0.55f),
                Vector3.zero);
            Box(parent, mat, layer,
                new Vector3(-dir * halfW * 0.45f, 0.55f, halfL * 0.25f),
                new Vector3(halfW * 0.9f, 1.1f, 0.55f),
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
