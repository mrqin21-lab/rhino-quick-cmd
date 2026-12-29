using System;
using System.Collections.Generic;
using Rhino.Commands;

namespace RhinoQuickCmd.Services
{
    /// <summary>
    /// 最近执行的命令记录条目
    /// </summary>
    public class RecentCommandEntry
    {
        public string EnglishName { get; set; }
        public string LocalName { get; set; }
        public string Macro { get; set; }

        public RecentCommandEntry()
        {
            EnglishName = "";
            LocalName = "";
            Macro = "";
        }

        public string GetDisplayText()
        {
            string title = string.IsNullOrEmpty(LocalName) ? EnglishName : LocalName;
            if (!string.IsNullOrEmpty(EnglishName) && !string.Equals(title, EnglishName, StringComparison.OrdinalIgnoreCase))
            {
                return title + " (" + EnglishName + ")";
            }
            return title;
        }
    }

    /// <summary>
    /// 监听并记录用户在 Rhino 中最近执行过的命令，便于一键抓取收藏
    /// </summary>
    public sealed class RecentCommandTracker
    {
        private const int MaxHistory = 15;
        private static readonly RecentCommandTracker _instance = new RecentCommandTracker();

        private readonly object _lockObj = new object();
        private readonly List<RecentCommandEntry> _history = new List<RecentCommandEntry>();
        private bool _started;

        public static RecentCommandTracker Instance
        {
            get { return _instance; }
        }

        private RecentCommandTracker()
        {
            _started = false;
        }

        public void Start()
        {
            lock (_lockObj)
            {
                if (_started)
                {
                    return;
                }
                try
                {
                    Command.BeginCommand += OnBeginCommand;
                    _started = true;
                }
                catch
                {
                    // 在非 Rhino 宿主环境安全忽略
                }
            }
        }

        public void Stop()
        {
            lock (_lockObj)
            {
                if (!_started)
                {
                    return;
                }
                try
                {
                    Command.BeginCommand -= OnBeginCommand;
                }
                catch
                {
                }
                _started = false;
            }
        }

        private void OnBeginCommand(object sender, CommandEventArgs e)
        {
            if (e == null)
            {
                return;
            }

            try
            {
                string english = e.CommandEnglishName == null ? "" : e.CommandEnglishName.Trim();
                if (ShouldIgnoreCommand(english))
                {
                    return;
                }

                string local = "";
                try
                {
                    local = Command.LookupCommandName(e.CommandId, false);
                    if (local == null) local = "";
                    local = local.Trim();
                }
                catch
                {
                    local = english;
                }

                RecentCommandEntry entry = new RecentCommandEntry();
                entry.EnglishName = english;
                entry.LocalName = string.IsNullOrEmpty(local) ? english : local;
                entry.Macro = "! _" + english;

                lock (_lockObj)
                {
                    for (int i = _history.Count - 1; i >= 0; i--)
                    {
                        if (string.Equals(_history[i].EnglishName, english, StringComparison.OrdinalIgnoreCase))
                        {
                            _history.RemoveAt(i);
                        }
                    }
                    _history.Insert(0, entry);
                    if (_history.Count > MaxHistory)
                    {
                        _history.RemoveRange(MaxHistory, _history.Count - MaxHistory);
                    }
                }
            }
            catch
            {
            }
        }

        public List<RecentCommandEntry> GetRecentCommands()
        {
            List<RecentCommandEntry> result = new List<RecentCommandEntry>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            lock (_lockObj)
            {
                for (int i = 0; i < _history.Count; i++)
                {
                    RecentCommandEntry e = _history[i];
                    if (string.IsNullOrEmpty(e.Macro))
                    {
                        continue;
                    }
                    string key = CommandNormalizer.NormalizeMacro(e.Macro, null).FullKey;
                    if (!string.IsNullOrEmpty(key) && seen.Add(key))
                    {
                        result.Add(e);
                    }
                }
            }

            // 融合 Rhino 内置的最近使用命令列表
            try
            {
                MostRecentCommandDescription[] mru = Command.GetMostRecentCommands();
                if (mru != null)
                {
                    for (int i = mru.Length - 1; i >= 0; i--)
                    {
                        MostRecentCommandDescription item = mru[i];
                        if (item == null || string.IsNullOrWhiteSpace(item.Macro))
                        {
                            continue;
                        }
                        string display = item.DisplayString == null ? "" : item.DisplayString.Trim();
                        string macro = item.Macro.Trim();
                        if (ShouldIgnoreCommand(display) || macro.IndexOf("QuickCmd", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            continue;
                        }
                        string key = CommandNormalizer.NormalizeMacro(macro, null).FullKey;
                        if (string.IsNullOrEmpty(key) || !seen.Add(key))
                        {
                            continue;
                        }

                        RecentCommandEntry entry = new RecentCommandEntry();
                        entry.EnglishName = display;
                        entry.LocalName = display;
                        entry.Macro = macro;
                        result.Add(entry);
                        if (result.Count >= MaxHistory)
                        {
                            break;
                        }
                    }
                }
            }
            catch
            {
            }

            return result;
        }

        private static bool ShouldIgnoreCommand(string englishName)
        {
            if (string.IsNullOrWhiteSpace(englishName))
            {
                return true;
            }
            if (string.Equals(englishName, "QuickCmd", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(englishName, "常用命令", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(englishName, "Undo", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(englishName, "Redo", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(englishName, "Enter", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(englishName, "Cancel", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            return false;
        }
    }
}
