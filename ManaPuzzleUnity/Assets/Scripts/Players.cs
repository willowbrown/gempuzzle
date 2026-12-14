#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace GemPuzzle
{
    /// <summary>One finished level: which level, how long it took, and when.</summary>
    [Serializable]
    public class LevelClear
    {
        public int level;
        public float seconds;
        public int score;
        public string when = "";
    }

    /// <summary>Everything we remember about one player. Saved as stats.json in the player's own folder.</summary>
    [Serializable]
    public class PlayerStats
    {
        public string name = "";
        public string created = "";
        public string lastPlayed = "";
        public int highestLevel = 1;      // highest level unlocked
        public int bestScore;
        public long totalScore;
        public int levelsPlayed;          // levels started
        public int levelsCompleted;       // levels finished (replays count)
        public int moves;                 // swaps that made a match
        public int matches;               // groups of 3+ cleared
        public int gems;                  // gems cleared
        public int goldTiles;             // tiles turned gold
        public int biggestCombo;
        public int longestMatch;
        public int hints;                 // times the Hint button was pressed
        public double playSeconds;
        public List<LevelClear> clears = new List<LevelClear>();   // every level finished, with its time
    }

    // Player profiles: each player has a folder in %AppData%\ManaPuzzle\players\<name> holding
    // their own save.txt, progress.txt and stats.json. Sound / auto-hint settings are shared.
    public partial class GameController
    {
        private string _root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ManaPuzzle");
        private string Dir => _root;
        private string F(string n) => Path.Combine(_root, n);
        private string PlayersDir => Path.Combine(_root, "players");
        private string P(string n) => Path.Combine(PlayersDir, _player ?? "_none", n);

        private string? _player;                  // folder name of the current player
        private PlayerStats? _st;                 // current player's stats
        private bool _playersShow, _playersStartup;
        private List<PlayerStats> _plist = new List<PlayerStats>();
        private string _hiName = "", _newName = "", _plMsg = "", _pendingNote = "";
        private Vector2 _plScroll;
        private GUIStyle? _sField, _sLeft;
        private double _saveStatsAt;

        // ---------- names ----------

        private static string CleanName(string raw)
        {
            var sb = new System.Text.StringBuilder();
            foreach (char ch in raw ?? "")
                if (char.IsLetterOrDigit(ch) || ch == ' ' || ch == '-' || ch == '_' || ch == '\'' || ch == '.') sb.Append(ch);
            var s = System.Text.RegularExpressions.Regex.Replace(sb.ToString(), @"\s+", " ").Trim(' ', '.');
            return s.Length > 16 ? s.Substring(0, 16).Trim(' ', '.') : s;
        }

        private static readonly string[] Reserved = { "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9" };
        private static string DirNameFor(string name) => Reserved.Contains(name.ToUpperInvariant()) ? name + "_" : name;

        // ---------- loading / saving ----------

        private PlayerStats ReadStats(string dirName)
        {
            var folder = Path.Combine(PlayersDir, dirName);
            PlayerStats st;
            try
            {
                var f = Path.Combine(folder, "stats.json");
                st = File.Exists(f) ? JsonUtility.FromJson<PlayerStats>(File.ReadAllText(f)) ?? new PlayerStats() : new PlayerStats();
            }
            catch { st = new PlayerStats(); }
            if (string.IsNullOrEmpty(st.name)) st.name = dirName;
            try
            {
                var pf = Path.Combine(folder, "progress.txt");
                if (File.Exists(pf) && int.TryParse(File.ReadAllText(pf), out var u)) st.highestLevel = Math.Max(st.highestLevel, u);
            }
            catch { }
            return st;
        }

        private void RefreshPlayerList()
        {
            _plist = new List<PlayerStats>();
            try
            {
                if (Directory.Exists(PlayersDir))
                    foreach (var d in Directory.GetDirectories(PlayersDir)) _plist.Add(ReadStats(Path.GetFileName(d)));
            }
            catch { }
            _plist = _plist.OrderByDescending(p => p.lastPlayed ?? "").ThenBy(p => p.name, StringComparer.OrdinalIgnoreCase).ToList();
        }

        private void SaveStats()
        {
            if (_st == null || _player == null) return;
            try
            {
                _st.highestLevel = Math.Max(_st.highestLevel, _unlocked);
                _st.bestScore = Math.Max(_st.bestScore, _best);
                Directory.CreateDirectory(Path.Combine(PlayersDir, _player));
                File.WriteAllText(P("stats.json"), JsonUtility.ToJson(_st, true));
            }
            catch { }
        }

        private void Stat(Action<PlayerStats> f) { if (_st != null) f(_st); }

        // ---------- flow ----------

        /// <summary>Called once at startup: ask who is playing.</summary>
        private void BeginPlayers()
        {
            RefreshPlayerList();
            string last = "";
            try { if (File.Exists(F("lastplayer.txt"))) last = File.ReadAllText(F("lastplayer.txt")).Trim(); } catch { }
            _hiName = _plist.Any(p => p.name == last) ? last : (_plist.Count > 0 ? _plist[0].name : "");
            _playersStartup = true; _playersShow = true; _plMsg = "";
        }

        private void OpenPlayers()
        {
            if (_busy && !_ovShow) return;
            RefreshPlayerList();
            _hiName = _st?.name ?? (_plist.Count > 0 ? _plist[0].name : "");
            _playersStartup = false; _playersShow = true; _selShow = false; _plMsg = "";
        }

        /// <summary>Creates a new player (null on success, otherwise a message to show).</summary>
        private string? AddPlayer(string raw)
        {
            var name = CleanName(raw);
            if (name.Length == 0) return "Type a name first.";
            RefreshPlayerList();
            var existing = _plist.FirstOrDefault(p => string.Equals(p.name, name, StringComparison.OrdinalIgnoreCase));
            if (existing != null) { _hiName = existing.name; return $"{existing.name} is already a player. Select the name and press Play."; }
            try
            {
                var dir = DirNameFor(name);
                var folder = Path.Combine(PlayersDir, dir);
                Directory.CreateDirectory(folder);
                var st = new PlayerStats { name = name, created = DateTime.Now.ToString("yyyy-MM-dd HH:mm"), lastPlayed = DateTime.Now.ToString("yyyy-MM-dd HH:mm") };
                // the very first player inherits any progress saved before profiles existed
                if (_plist.Count == 0)
                {
                    bool moved = false;
                    foreach (var f in new[] { "save.txt", "progress.txt" })
                        if (File.Exists(F(f))) { File.Move(F(f), Path.Combine(folder, f)); moved = true; }
                    if (File.Exists(F("best.txt")))
                    {
                        if (int.TryParse(File.ReadAllText(F("best.txt")), out var b)) st.bestScore = b;
                        File.Delete(F("best.txt")); moved = true;
                    }
                    if (moved) _pendingNote = "Your earlier saved progress now belongs to " + name + ".\n\n";
                }
                File.WriteAllText(Path.Combine(folder, "stats.json"), JsonUtility.ToJson(st, true));
            }
            catch (Exception ex) { Debug.LogException(ex); return "Could not create that player: " + ex.Message; }
            _hiName = name;
            return null;
        }

        /// <summary>Switch to a player and show their welcome / continue screen.</summary>
        private void ChoosePlayer(string name)
        {
            RefreshPlayerList();
            var pick = _plist.FirstOrDefault(p => p.name == name);
            if (pick == null) return;
            // keep the outgoing player's game and stats safe first
            if (_player != null && _st != null)
            {
                if (!_ovShow && !_busy) SaveGame();
                SaveStats();
            }
            _player = DirNameFor(pick.name);
            _st = ReadStats(_player);
            _st.lastPlayed = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            _best = _st.bestScore; _unlocked = Math.Max(1, _st.highestLevel); _score = 0; _level = 1; _levelStartScore = 0;
            try { Directory.CreateDirectory(_root); File.WriteAllText(F("lastplayer.txt"), pick.name); } catch { }
            SaveStats();

            _playersShow = false; _selShow = false;
            Array.Clear(_flash, 0, _flash.Length); ClearFx();
            _sel = null; _hint = null; _busy = true; _lastAct = Now;
            _b.LoadLevel(1);
            var note = _pendingNote; _pendingNote = "";
            ShowOverlay("Welcome, " + _st.name,
                note + "Swap neighbouring jewels to match three or more.\nClear jewels sitting on a dark tile to turn it gold. Turn every tile gold to finish the level.\n\nTiles with a blue frame need two passes.\nClick or drag to swap.",
                _unlocked > 1 ? "Play level " + _unlocked : "Play", () => StartLevel(_testDir != null ? _testLevel : Math.Max(1, _unlocked)));
            TryOfferContinue();
        }

        /// <summary>Clock style m:ss (h:mm:ss over an hour), for level times.</summary>
        private static string FmtClock(float s)
        {
            int t = Math.Max(0, (int)s);
            return t >= 3600 ? $"{t / 3600}:{t / 60 % 60:00}:{t % 60:00}" : $"{t / 60}:{t % 60:00}";
        }

        private static string FormatTime(double secs)
        {
            var t = TimeSpan.FromSeconds(secs);
            return t.TotalHours >= 1 ? $"{(int)t.TotalHours} h {t.Minutes} min" : $"{t.Minutes} min {t.Seconds} s";
        }

        private static string FastestText(List<LevelClear> clears)
        {
            var f = clears.OrderBy(c => c.seconds).First();
            return $"{FmtClock(f.seconds)} (level {f.level})";
        }

        // ---------- drawing ----------

        private void LabelLeft(Rect r, string t, int size, Color c, FontStyle fs = FontStyle.Normal)
        {
            _sLeft ??= new GUIStyle(_sLabel) { alignment = TextAnchor.MiddleLeft, wordWrap = false };
            _sLeft.fontSize = size; _sLeft.fontStyle = fs; _sLeft.normal.textColor = c;
            GUI.Label(r, t, _sLeft);
        }

        private void DrawPlayerTag(float W)
        {
            LabelLeft(new Rect(16, 8, W / 2 - 150, 30), _st != null ? "Player: " + _st.name : "", 18, new Color(.9f, .86f, 1f), FontStyle.Bold);
        }

        private void DrawPlayers(float W, float H)
        {
            var vr = ViewRect(W, H);
            GUI.Box(vr, GUIContent.none, _sPanel);
            Label(new Rect(vr.x, vr.y + 12, vr.width, 50), _playersStartup ? "WHO'S PLAYING?" : "PLAYERS", 38, new Color(.96f, .75f, .29f));

            float pad = 24, lw = Mathf.Min(270, vr.width * .42f);
            float lx = vr.x + pad, ly = vr.y + 70, lh = vr.height - 70 - 132;
            var sc = new Color(.9f, .86f, 1f);

            // --- player list ---
            float rowH = 44;
            _plScroll = GUI.BeginScrollView(new Rect(lx, ly, lw, lh), _plScroll, new Rect(0, 0, lw - 20, Mathf.Max(lh, _plist.Count * rowH)));
            for (int i = 0; i < _plist.Count; i++)
            {
                var p = _plist[i];
                if (Button(new Rect(0, i * rowH, lw - 20, 38), p.name, p.name == _hiName, 18)) _hiName = p.name;
            }
            GUI.EndScrollView();
            if (_plist.Count == 0) Label(new Rect(lx, ly + 10, lw, 80), "No players yet.\nType your name below.", 17, sc, FontStyle.Normal);

            // --- add player ---
            if (_sField == null)
                _sField = new GUIStyle(GUI.skin.textField)
                {
                    font = _font, fontSize = 20, alignment = TextAnchor.MiddleLeft,
                    normal = { background = _tBox, textColor = Color.white }, focused = { background = _tBox, textColor = Color.white },
                    hover = { background = _tBox, textColor = Color.white }, border = new RectOffset(14, 14, 14, 14),
                    padding = new RectOffset(12, 12, 4, 4),
                };
            float fy = vr.yMax - 112;
            Label(new Rect(lx, fy - 24, lw, 22), "New player name", 14, new Color(.73f, .66f, .88f), FontStyle.Normal);
            GUI.SetNextControlName("newname");
            _newName = GUI.TextField(new Rect(lx, fy, lw - 96, 42), _newName, 16, _sField);
            bool enter = Event.current.type == EventType.KeyDown && (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter)
                         && GUI.GetNameOfFocusedControl() == "newname";
            if (enter) Event.current.Use();
            if (Button(new Rect(lx + lw - 90, fy, 90, 42), "Add", true, 18) || enter)
            {
                var err = AddPlayer(_newName);
                if (err == null) { var n = _hiName; _newName = ""; _plMsg = ""; ChoosePlayer(n); return; }
                _plMsg = err;
            }
            if (_plMsg.Length > 0) Label(new Rect(lx, fy + 44, vr.width - 2 * pad, 26), _plMsg, 15, new Color(1f, .6f, .55f), FontStyle.Normal);

            // --- stats of the highlighted player ---
            float rx = lx + lw + 30, rw = vr.xMax - pad - rx;
            var hp = _plist.FirstOrDefault(p => p.name == _hiName);
            if (hp == null)
            {
                Label(new Rect(rx, ly + 10, rw, 120), "Press Add to start as a new player.\nEach player keeps their own progress, saved game and statistics on this computer.", 18, sc, FontStyle.Normal);
                return;
            }
            // show live numbers for the player who is in the middle of a game
            if (_st != null && _player != null && DirNameFor(hp.name) == _player) hp = _st;
            LabelLeft(new Rect(rx, ly - 4, rw, 40), hp.name, 28, new Color(1f, .87f, .45f), FontStyle.Bold);
            var rows = new (string k, string v)[]
            {
                ("Levels completed", Math.Max(0, hp.highestLevel - 1).ToString()),
                ("Highest level unlocked", hp.highestLevel.ToString()),
                ("Best score", hp.bestScore.ToString("N0")),
                ("Total score", hp.totalScore.ToString("N0")),
                ("Levels played", hp.levelsPlayed.ToString()),
                ("Moves", hp.moves.ToString("N0")),
                ("Gems cleared", hp.gems.ToString("N0")),
                ("Tiles turned gold", hp.goldTiles.ToString("N0")),
                ("Biggest combo", hp.biggestCombo > 0 ? "x" + hp.biggestCombo : "-"),
                ("Longest match", hp.longestMatch > 0 ? hp.longestMatch + " gems" : "-"),
                ("Fastest level", hp.clears != null && hp.clears.Count > 0 ? FastestText(hp.clears) : "-"),
                ("Average level time", hp.clears != null && hp.clears.Count > 0 ? FmtClock(hp.clears.Average(c => c.seconds)) : "-"),
                ("Time played", FormatTime(hp.playSeconds)),
                ("Last played", string.IsNullOrEmpty(hp.lastPlayed) ? "-" : hp.lastPlayed),
            };
            float rowY = ly + 40, rh = Mathf.Min(27, (vr.yMax - 140 - rowY) / rows.Length);
            for (int i = 0; i < rows.Length; i++)
            {
                LabelLeft(new Rect(rx, rowY + i * rh, rw * .6f, rh), rows[i].k, 17, new Color(.73f, .66f, .88f));
                LabelLeft(new Rect(rx + rw * .55f, rowY + i * rh, rw * .45f, rh), rows[i].v, 17, Color.white, FontStyle.Bold);
            }
            float by = vr.yMax - 66;
            if (Button(new Rect(vr.xMax - pad - 250, by, 250, 50), "Play as " + hp.name, true, 20)) { ChoosePlayer(hp.name); return; }
            if (!_playersStartup && Button(new Rect(vr.xMax - pad - 250 - 130, by, 120, 50), "Close", false, 18)) _playersShow = false;
        }

        // ---------- test hooks ----------

        private void TestPlayers()
        {
            double now = Now;
            if (now < 700) return;
            if (_testShowPlayers)
            {
                if (!_testPlayersMade)
                {
                    _testPlayersMade = true;
                    AddPlayer("Alice");
                    _hiName = "Alice"; ChoosePlayer("Alice");
                    _st!.bestScore = 8420; _st.totalScore = 31250; _st.levelsPlayed = 14; _st.moves = 612; _st.gems = 2380; _st.goldTiles = 540;
                    _st.biggestCombo = 6; _st.longestMatch = 5; _st.playSeconds = 8420; _st.highestLevel = 13; SaveStats();
                    AddPlayer("Bob"); ChoosePlayer("Bob");
                    OpenPlayers(); _hiName = "Alice";
                    return;
                }
                if (now > 2200 && !_testPlayersShot)
                {
                    ScreenCapture.CaptureScreenshot(Path.Combine(_testDir!, "players.png"));
                    TestLog("players screenshot");
                    StartCoroutine(QuitSoon());
                    _testPlayersShot = true;
                }
                return;
            }
            AddPlayer("Tester"); ChoosePlayer("Tester");
            TestLog("player Tester chosen");
        }
    }
}
