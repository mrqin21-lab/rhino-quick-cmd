using System;
using System.Collections.Generic;
using System.Text;
using RhinoQuickCmd.Models;

namespace RhinoQuickCmd.Services
{
    /// <summary>
    /// 标准化后的命令信息
    /// </summary>
    public class NormalizedCommandInfo
    {
        public string FullKey { get; set; }
        public string PrimaryCommand { get; set; }
        public string ExpandedFromAlias { get; set; }

        public NormalizedCommandInfo()
        {
            FullKey = "";
            PrimaryCommand = "";
            ExpandedFromAlias = "";
        }
    }

    public enum DuplicateMatchKind
    {
        None = 0,
        ExactMatch = 1,
        SamePrimaryDifferentArgs = 2
    }

    /// <summary>
    /// 添加/编辑时的重复检测结果
    /// </summary>
    public class DuplicateCheckResult
    {
        public DuplicateMatchKind Kind { get; set; }
        public List<CommandItem> Matches { get; set; }
        public NormalizedCommandInfo Normalized { get; set; }

        public DuplicateCheckResult()
        {
            Kind = DuplicateMatchKind.None;
            Matches = new List<CommandItem>();
            Normalized = new NormalizedCommandInfo();
        }
    }

    /// <summary>
    /// 一键扫描得到的重复命令分组
    /// </summary>
    public class DuplicateGroup
    {
        public string NormalizedKey { get; set; }
        public List<CommandItem> Items { get; set; }

        public DuplicateGroup()
        {
            NormalizedKey = "";
            Items = new List<CommandItem>();
        }
    }

    /// <summary>
    /// 命令标准化、别名穿透去重与可执行宏拼接服务
    /// </summary>
    public static class CommandNormalizer
    {
        public static NormalizedCommandInfo NormalizeMacro(string raw, Func<string, string> aliasResolver)
        {
            NormalizedCommandInfo info = new NormalizedCommandInfo();
            if (string.IsNullOrWhiteSpace(raw))
            {
                return info;
            }

            string current = raw.Trim();
            string expandedFrom = "";

            // 最多递归展开 2 层纯单词别名，防止别名循环引用
            if (aliasResolver != null)
            {
                for (int depth = 0; depth < 2; depth++)
                {
                    string candidate = StripLeadingModifiers(current);
                    if (string.IsNullOrEmpty(candidate) || HasWhitespace(candidate) || candidate.IndexOf('"') >= 0)
                    {
                        break;
                    }

                    string resolved = aliasResolver(candidate);
                    if (string.IsNullOrWhiteSpace(resolved))
                    {
                        break;
                    }

                    string resolvedClean = resolved.Trim();
                    if (string.Equals(StripLeadingModifiers(resolvedClean), candidate, StringComparison.OrdinalIgnoreCase))
                    {
                        break;
                    }

                    if (string.IsNullOrEmpty(expandedFrom))
                    {
                        expandedFrom = candidate;
                    }
                    current = resolvedClean;
                }
            }

            string core = CollapseWhitespace(StripLeadingModifiers(current)).ToLowerInvariant();
            info.FullKey = core;
            info.ExpandedFromAlias = expandedFrom;

            if (!string.IsNullOrEmpty(core))
            {
                int spaceIdx = core.IndexOf(' ');
                string firstToken = spaceIdx >= 0 ? core.Substring(0, spaceIdx) : core;
                while (firstToken.Length > 0 && (firstToken[0] == '_' || firstToken[0] == '-' || firstToken[0] == '!' || firstToken[0] == '\''))
                {
                    firstToken = firstToken.Substring(1);
                }
                info.PrimaryCommand = firstToken;
            }

            return info;
        }

        public static DuplicateCheckResult CheckDuplicate(
            List<CommandItem> items,
            string rawMacro,
            string excludeItemId,
            Func<string, string> aliasResolver)
        {
            DuplicateCheckResult result = new DuplicateCheckResult();
            NormalizedCommandInfo target = NormalizeMacro(rawMacro, aliasResolver);
            result.Normalized = target;

            if (items == null || string.IsNullOrEmpty(target.FullKey))
            {
                return result;
            }

            List<CommandItem> exactMatches = new List<CommandItem>();
            List<CommandItem> primaryMatches = new List<CommandItem>();

            for (int i = 0; i < items.Count; i++)
            {
                CommandItem item = items[i];
                if (item == null || item.IsSeparator)
                {
                    continue;
                }
                if (!string.IsNullOrEmpty(excludeItemId) && string.Equals(item.Id, excludeItemId, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                NormalizedCommandInfo other = NormalizeMacro(item.Macro, aliasResolver);
                if (string.IsNullOrEmpty(other.FullKey))
                {
                    continue;
                }

                if (string.Equals(other.FullKey, target.FullKey, StringComparison.OrdinalIgnoreCase))
                {
                    exactMatches.Add(item);
                }
                else if (!string.IsNullOrEmpty(target.PrimaryCommand) &&
                         string.Equals(other.PrimaryCommand, target.PrimaryCommand, StringComparison.OrdinalIgnoreCase))
                {
                    primaryMatches.Add(item);
                }
            }

            if (exactMatches.Count > 0)
            {
                result.Kind = DuplicateMatchKind.ExactMatch;
                result.Matches = exactMatches;
            }
            else if (primaryMatches.Count > 0)
            {
                result.Kind = DuplicateMatchKind.SamePrimaryDifferentArgs;
                result.Matches = primaryMatches;
            }

            return result;
        }

        public static List<DuplicateGroup> FindDuplicateGroups(
            List<CommandItem> items,
            Func<string, string> aliasResolver)
        {
            List<DuplicateGroup> groups = new List<DuplicateGroup>();
            if (items == null || items.Count == 0)
            {
                return groups;
            }

            Dictionary<string, DuplicateGroup> map = new Dictionary<string, DuplicateGroup>(StringComparer.OrdinalIgnoreCase);
            List<DuplicateGroup> ordered = new List<DuplicateGroup>();

            for (int i = 0; i < items.Count; i++)
            {
                CommandItem item = items[i];
                if (item == null || item.IsSeparator)
                {
                    continue;
                }
                NormalizedCommandInfo info = NormalizeMacro(item.Macro, aliasResolver);
                if (string.IsNullOrEmpty(info.FullKey))
                {
                    continue;
                }

                DuplicateGroup group;
                if (!map.TryGetValue(info.FullKey, out group))
                {
                    group = new DuplicateGroup();
                    group.NormalizedKey = info.FullKey;
                    map[info.FullKey] = group;
                    ordered.Add(group);
                }
                group.Items.Add(item);
            }

            for (int i = 0; i < ordered.Count; i++)
            {
                if (ordered[i].Items.Count >= 2)
                {
                    groups.Add(ordered[i]);
                }
            }

            return groups;
        }

        public static string BuildExecutableScript(CommandItem item)
        {
            if (item == null || item.IsSeparator || string.IsNullOrWhiteSpace(item.Macro))
            {
                return "";
            }

            string macro = item.Macro.Trim();

            // 透明命令（以 ' 开头）直接原样执行，不打断上一个命令
            if (macro.StartsWith("'"))
            {
                return macro;
            }

            // 如果是单个纯 ASCII 标识符（不含空格和前缀符号），自动补 _ 以兼容中文版 Rhino
            if (IsSimpleAsciiIdentifier(macro))
            {
                macro = "_" + macro;
            }

            if (item.CancelPrevious && !macro.StartsWith("!"))
            {
                return "! " + macro;
            }

            return macro;
        }

        private static string StripLeadingModifiers(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return "";
            }
            int idx = 0;
            while (idx < text.Length)
            {
                char c = text[idx];
                if (char.IsWhiteSpace(c) || c == '!' || c == '\'' || c == '-' || c == '_')
                {
                    idx++;
                }
                else
                {
                    break;
                }
            }
            return text.Substring(idx).Trim();
        }

        private static bool HasWhitespace(string text)
        {
            for (int i = 0; i < text.Length; i++)
            {
                if (char.IsWhiteSpace(text[i]))
                {
                    return true;
                }
            }
            return false;
        }

        private static string CollapseWhitespace(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return "";
            }
            StringBuilder sb = new StringBuilder(text.Length);
            bool inSpace = false;
            bool inQuotes = false;

            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '"')
                {
                    inQuotes = !inQuotes;
                    inSpace = false;
                    sb.Append(c);
                }
                else if (!inQuotes && char.IsWhiteSpace(c))
                {
                    if (!inSpace && sb.Length > 0)
                    {
                        sb.Append(' ');
                        inSpace = true;
                    }
                }
                else
                {
                    inSpace = false;
                    sb.Append(c);
                }
            }

            return sb.ToString().Trim();
        }

        private static bool IsSimpleAsciiIdentifier(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }
            char first = text[0];
            if (first == '_' || first == '!' || first == '\'' || first == '-' || first == '"')
            {
                return false;
            }
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                bool ok = (c >= 'a' && c <= 'z') ||
                          (c >= 'A' && c <= 'Z') ||
                          (c >= '0' && c <= '9') ||
                          c == '.';
                if (!ok)
                {
                    return false;
                }
            }
            return true;
        }
    }
}
