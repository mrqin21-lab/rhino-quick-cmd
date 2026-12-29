using System;
using System.Collections.Generic;
using Rhino.ApplicationSettings;

namespace RhinoQuickCmd.Services
{
    /// <summary>
    /// Rhino 命令别名双向同步服务（所有底层调用均做异常保护以便脱离 Rhino 进行单元测试）
    /// </summary>
    public static class AliasSyncService
    {
        public static Dictionary<string, string> GetAllAliases()
        {
            Dictionary<string, string> result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                Dictionary<string, string> raw = CommandAliasList.ToDictionary();
                if (raw != null)
                {
                    foreach (KeyValuePair<string, string> kv in raw)
                    {
                        if (!string.IsNullOrWhiteSpace(kv.Key))
                        {
                            result[kv.Key.Trim()] = kv.Value == null ? "" : kv.Value;
                        }
                    }
                }
            }
            catch
            {
                // 在非 Rhino 宿主环境测试时安全返回空字典
            }
            return result;
        }

        public static bool TryGetMacro(string alias, out string macro)
        {
            macro = "";
            if (string.IsNullOrWhiteSpace(alias))
            {
                return false;
            }
            string key = alias.Trim();
            try
            {
                if (!CommandAliasList.IsAlias(key))
                {
                    return false;
                }
                string m = CommandAliasList.GetMacro(key);
                macro = m == null ? "" : m;
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static bool IsAliasExists(string alias)
        {
            if (string.IsNullOrWhiteSpace(alias))
            {
                return false;
            }
            try
            {
                return CommandAliasList.IsAlias(alias.Trim());
            }
            catch
            {
                return false;
            }
        }

        public static bool SetAlias(string alias, string macro)
        {
            if (string.IsNullOrWhiteSpace(alias))
            {
                return false;
            }
            string key = alias.Trim();
            string val = macro == null ? "" : macro.Trim();
            try
            {
                if (CommandAliasList.IsAlias(key))
                {
                    return CommandAliasList.SetMacro(key, val);
                }
                return CommandAliasList.Add(key, val);
            }
            catch
            {
                return false;
            }
        }

        public static bool DeleteAlias(string alias)
        {
            if (string.IsNullOrWhiteSpace(alias))
            {
                return false;
            }
            try
            {
                string key = alias.Trim();
                if (!CommandAliasList.IsAlias(key))
                {
                    return false;
                }
                return CommandAliasList.Delete(key);
            }
            catch
            {
                return false;
            }
        }

        public static string FindAliasForMacro(string normalizedCore)
        {
            if (string.IsNullOrWhiteSpace(normalizedCore))
            {
                return "";
            }
            Dictionary<string, string> all = GetAllAliases();
            string bestAlias = "";
            foreach (KeyValuePair<string, string> kv in all)
            {
                NormalizedCommandInfo info = CommandNormalizer.NormalizeMacro(kv.Value, null);
                if (string.Equals(info.FullKey, normalizedCore, StringComparison.OrdinalIgnoreCase))
                {
                    // 优先返回较短、容易敲的别名
                    if (string.IsNullOrEmpty(bestAlias) || kv.Key.Length < bestAlias.Length)
                    {
                        bestAlias = kv.Key;
                    }
                }
            }
            return bestAlias;
        }
    }
}
