using System;
using System.Collections.Generic;

namespace RhinoQuickCmd.Models
{
    /// <summary>
    /// 面板中的单条项目（可以是命令按钮，也可以是极细分隔线）
    /// </summary>
    public class CommandItem
    {
        public string Id { get; set; }
        public bool IsSeparator { get; set; }
        public string Name { get; set; }
        public string Macro { get; set; }
        public string Alias { get; set; }
        public string AccentColor { get; set; }
        public bool CancelPrevious { get; set; }

        public CommandItem()
        {
            Id = Guid.NewGuid().ToString("N");
            IsSeparator = false;
            Name = "";
            Macro = "";
            Alias = "";
            AccentColor = "None";
            CancelPrevious = true;
        }

        public static CommandItem CreateCommand(string name, string macro, string alias, string accentColor, bool cancelPrevious)
        {
            CommandItem item = new CommandItem();
            item.Id = Guid.NewGuid().ToString("N");
            item.IsSeparator = false;
            item.Name = name == null ? "" : name;
            item.Macro = macro == null ? "" : macro;
            item.Alias = alias == null ? "" : alias;
            item.AccentColor = string.IsNullOrEmpty(accentColor) ? "None" : accentColor;
            item.CancelPrevious = cancelPrevious;
            return item;
        }

        public static CommandItem CreateSeparator()
        {
            CommandItem item = new CommandItem();
            item.Id = Guid.NewGuid().ToString("N");
            item.IsSeparator = true;
            item.Name = "";
            item.Macro = "";
            item.Alias = "";
            item.AccentColor = "None";
            item.CancelPrevious = false;
            return item;
        }

        public CommandItem Clone(bool newId)
        {
            CommandItem copy = new CommandItem();
            copy.Id = newId ? Guid.NewGuid().ToString("N") : this.Id;
            copy.IsSeparator = this.IsSeparator;
            copy.Name = this.Name;
            copy.Macro = this.Macro;
            copy.Alias = this.Alias;
            copy.AccentColor = string.IsNullOrEmpty(this.AccentColor) ? "None" : this.AccentColor;
            copy.CancelPrevious = this.CancelPrevious;
            return copy;
        }
    }

    /// <summary>
    /// 插件整体配置模型
    /// </summary>
    public class QuickCmdConfig
    {
        public int Version { get; set; }
        public string Density { get; set; }
        public bool ShowSearchBox { get; set; }
        public bool ShowAliasBadge { get; set; }
        public bool AutoSwitchIme { get; set; }
        public bool SwitchChineseOnLeaveRhino { get; set; }
        public List<CommandItem> Items { get; set; }

        public QuickCmdConfig()
        {
            Version = 1;
            Density = "Normal";
            ShowSearchBox = true;
            ShowAliasBadge = true;
            AutoSwitchIme = true;
            SwitchChineseOnLeaveRhino = true;
            Items = new List<CommandItem>();
        }
    }
}
