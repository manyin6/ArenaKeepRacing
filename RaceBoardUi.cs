using System.Collections.Generic;
using UnityEngine;

namespace ArenaKeepRacing
{
    internal sealed class RaceBoardUi
    {
        private Font _font;
        private GUIStyle _title;
        private GUIStyle _row;
        private GUIStyle _num;
        private GUIStyle _small;
        private GUIStyle _gold;
        private GUIStyle _silver;
        private GUIStyle _bronze;
        private GUIStyle _rank;
        private GUIStyle _run;
        private GUIStyle _fall;
        private GUIStyle _done;
        private Texture2D _white;
        private Texture2D _checker;
        private Vector2 _liveScroll;
        private Vector2 _careerScroll;
        private int _screenH;

        internal void Ensure()
        {
            if (_white == null)
            {
                _white = Pix(Color.white);
                _checker = Checker();
            }
            if (_title != null && _screenH == Screen.height) return;
            _screenH = Screen.height;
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
            int body = Mathf.Max(15, Mathf.RoundToInt(Screen.height / 52f));
            int head = Mathf.Max(16, Mathf.RoundToInt(Screen.height / 46f));
            _title = Style(head, TextAnchor.MiddleLeft, new Color(0.96f, 0.93f, 0.86f));
            _row = Style(body, TextAnchor.MiddleLeft, Color.white);
            _num = Style(body, TextAnchor.MiddleRight, new Color(0.95f, 0.9f, 0.72f));
            _small = Style(Mathf.Max(13, body - 2), TextAnchor.MiddleLeft, new Color(0.78f, 0.74f, 0.68f));
            _gold = Style(body, TextAnchor.MiddleCenter, new Color(0.95f, 0.78f, 0.22f));
            _silver = Style(body, TextAnchor.MiddleCenter, new Color(0.78f, 0.8f, 0.86f));
            _bronze = Style(body, TextAnchor.MiddleCenter, new Color(0.82f, 0.55f, 0.28f));
            _rank = Style(body, TextAnchor.MiddleCenter, new Color(0.7f, 0.66f, 0.6f));
            _run = Style(body, TextAnchor.MiddleCenter, new Color(0.55f, 0.82f, 0.5f));
            _fall = Style(body, TextAnchor.MiddleCenter, new Color(0.78f, 0.38f, 0.34f));
            _done = Style(body, TextAnchor.MiddleCenter, new Color(0.55f, 0.86f, 0.42f));
        }

        internal void DrawTopBar(string line, float progress)
        {
            float w = Mathf.Clamp(Screen.width * 0.52f, 420f, 860f);
            var rect = new Rect((Screen.width - w) * 0.5f, Screen.height * 0.045f, w, 44f);
            DrawAsphalt(rect);
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 7f), _checker);
            var label = new Rect(rect.x + 12f, rect.y + 8f, rect.width - 24f, 22f);
            GUI.Label(label, line, _title);
            if (progress >= 0f)
            {
                var bar = new Rect(rect.x + 12f, rect.yMax - 8f, rect.width - 24f, 4f);
                GUI.color = new Color(0.18f, 0.16f, 0.13f, 0.9f);
                GUI.DrawTexture(bar, _white);
                GUI.color = new Color(0.86f, 0.62f, 0.18f, 1f);
                GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(progress), bar.height), _white);
                GUI.color = Color.white;
            }
        }

        internal void DrawLive(Rect area, IList<LiveRow> rows, int finish, string mySteam)
        {
            if (rows == null || rows.Count == 0) return;
            float rowH = Mathf.Max(24f, _row.fontSize + 10f);
            float header = 34f;
            float inner = header + rows.Count * rowH + 8f;
            area.height = Mathf.Min(area.height, Mathf.Max(inner, header + rowH * 3f));
            DrawAsphalt(area);
            GUI.DrawTexture(new Rect(area.x, area.y, area.width, 7f), _checker);
            GUI.Label(new Rect(area.x + 12f, area.y + 8f, area.width - 24f, 22f), "本局排行", _title);

            var view = new Rect(area.x + 8f, area.y + header, area.width - 16f, area.height - header - 8f);
            var content = new Rect(0f, 0f, view.width - 16f, rows.Count * rowH);
            _liveScroll = GUI.BeginScrollView(view, _liveScroll, content, false, content.height > view.height);
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                var r = new Rect(0f, i * rowH, content.width, rowH - 2f);
                bool mine = !string.IsNullOrEmpty(mySteam) && row.steamId == mySteam;
                DrawRowBg(r, i, row.alive, mine);
                string mark = row.alive ? "跑" : "掉";
                if (finish > 0 && row.piece >= finish) mark = "完";
                float nameW = r.width - 118f;
                string name = Fit(_row, row.name, nameW);
                GUI.Label(new Rect(r.x + 8f, r.y, 28f, r.height), Rank(i), RankStyle(i));
                GUI.Label(new Rect(r.x + 38f, r.y, nameW, r.height), name, _row);
                GUI.Label(new Rect(r.xMax - 78f, r.y, 42f, r.height), Mathf.Max(0, row.piece).ToString(), _num);
                GUI.Label(new Rect(r.xMax - 34f, r.y, 30f, r.height), mark, StatusStyle(row.alive, mark == "完"));
            }
            GUI.EndScrollView();
        }

        internal void DrawCareer(Rect area, IList<FriendRecord> career, string mySteam)
        {
            if (career == null || career.Count == 0) return;
            float rowH = Mathf.Max(24f, _row.fontSize + 10f);
            float header = 52f;
            float inner = header + career.Count * rowH + 8f;
            area.height = Mathf.Min(area.height, Mathf.Max(inner, header + rowH * 3f));
            DrawAsphalt(area);
            GUI.DrawTexture(new Rect(area.x, area.y, area.width, 7f), _checker);
            GUI.Label(new Rect(area.x + 12f, area.y + 8f, area.width - 24f, 22f), "好友生涯", _title);
            GUI.Label(new Rect(area.x + 12f, area.y + 28f, area.width - 24f, 18f), "名次   名字              最佳   场   完", _small);

            var view = new Rect(area.x + 8f, area.y + header, area.width - 16f, area.height - header - 8f);
            var content = new Rect(0f, 0f, view.width - 16f, career.Count * rowH);
            _careerScroll = GUI.BeginScrollView(view, _careerScroll, content, false, content.height > view.height);
            for (int i = 0; i < career.Count; i++)
            {
                var rec = career[i];
                var r = new Rect(0f, i * rowH, content.width, rowH - 2f);
                bool mine = !string.IsNullOrEmpty(mySteam) && rec.steamId == mySteam;
                DrawRowBg(r, i, true, mine);
                float nameW = r.width - 148f;
                string name = Fit(_row, rec.name, nameW);
                GUI.Label(new Rect(r.x + 6f, r.y, 28f, r.height), Rank(i), RankStyle(i));
                GUI.Label(new Rect(r.x + 36f, r.y, nameW, r.height), name, _row);
                GUI.Label(new Rect(r.xMax - 108f, r.y, 36f, r.height), rec.bestPiece.ToString(), _num);
                GUI.Label(new Rect(r.xMax - 70f, r.y, 32f, r.height), rec.races.ToString(), _num);
                GUI.Label(new Rect(r.xMax - 36f, r.y, 32f, r.height), rec.finishes.ToString(), _num);
            }
            GUI.EndScrollView();
        }

        private void DrawAsphalt(Rect r)
        {
            GUI.color = new Color(0.102f, 0.09f, 0.078f, 0.88f);
            GUI.DrawTexture(r, _white);
            GUI.color = new Color(0.86f, 0.22f, 0.18f, 0.95f);
            GUI.DrawTexture(new Rect(r.x, r.y, 4f, r.height), _white);
            GUI.color = Color.white;
        }

        private void DrawRowBg(Rect r, int i, bool alive, bool mine)
        {
            Color c;
            if (mine) c = new Color(0.32f, 0.24f, 0.08f, 0.7f);
            else if (!alive) c = new Color(0.22f, 0.08f, 0.07f, 0.55f);
            else if (i == 0) c = new Color(0.42f, 0.32f, 0.08f, 0.45f);
            else if (i == 1) c = new Color(0.28f, 0.3f, 0.34f, 0.4f);
            else if (i == 2) c = new Color(0.32f, 0.2f, 0.1f, 0.4f);
            else c = new Color(1f, 1f, 1f, i % 2 == 0 ? 0.04f : 0.08f);
            GUI.color = c;
            GUI.DrawTexture(r, _white);
            GUI.color = Color.white;
        }

        private GUIStyle RankStyle(int i)
        {
            if (i == 0) return _gold;
            if (i == 1) return _silver;
            if (i == 2) return _bronze;
            return _rank;
        }

        private GUIStyle StatusStyle(bool alive, bool finished)
        {
            if (finished) return _done;
            if (alive) return _run;
            return _fall;
        }

        private GUIStyle Style(int size, TextAnchor align, Color color)
        {
            return new GUIStyle
            {
                alignment = align,
                fontSize = size,
                font = _font,
                clipping = TextClipping.Clip,
                wordWrap = false,
                normal = { textColor = color },
            };
        }

        private static string Rank(int i) => (i + 1).ToString();

        internal static string Fit(GUIStyle style, string name, float maxW)
        {
            if (string.IsNullOrEmpty(name)) return "?";
            if (style.CalcSize(new GUIContent(name)).x <= maxW) return name;
            const string ell = "…";
            for (int n = name.Length - 1; n >= 1; n--)
            {
                string s = name.Substring(0, n) + ell;
                if (style.CalcSize(new GUIContent(s)).x <= maxW) return s;
            }
            return ell;
        }

        private static Texture2D Pix(Color c)
        {
            var t = new Texture2D(1, 1) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        private static Texture2D Checker()
        {
            const int n = 16;
            var t = new Texture2D(n, 4)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Point,
            };
            var red = new Color32(196, 48, 40, 255);
            var cream = new Color32(236, 228, 214, 255);
            for (int y = 0; y < 4; y++)
                for (int x = 0; x < n; x++)
                    t.SetPixel(x, y, ((x + y) & 1) == 0 ? (Color)red : cream);
            t.Apply();
            return t;
        }
    }
}
