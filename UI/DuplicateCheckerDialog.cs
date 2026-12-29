using System;
using System.Collections.Generic;
using Eto.Drawing;
using Eto.Forms;
using RhinoQuickCmd.Models;
using RhinoQuickCmd.Services;

namespace RhinoQuickCmd.UI
{
    /// <summary>
    /// 一键扫描并清理重复命令弹窗
    /// </summary>
    public class DuplicateCheckerDialog : Dialog<bool>
    {
        private sealed class CheckEntry
        {
            public CommandItem Item { get; set; }
            public CheckBox Box { get; set; }
        }

        private readonly List<DuplicateGroup> _groups;
        private readonly List<CheckEntry> _entries = new List<CheckEntry>();

        public List<string> IdsToRemove { get; private set; }

        public DuplicateCheckerDialog(List<DuplicateGroup> groups)
        {
            _groups = groups == null ? new List<DuplicateGroup>() : groups;
            IdsToRemove = new List<string>();

            Title = "检查重复命令";
            ClientSize = new Size(500, 420);
            MinimumSize = new Size(400, 300);
            Padding = new Padding(12);
            Resizable = true;

            BuildUI();
        }

        private void BuildUI()
        {
            Label intro = new Label();
            intro.Text = "共发现 " + _groups.Count + " 组完全相同的命令。勾选想要保留的项，未勾选项将被清理：";
            intro.Wrap = WrapMode.Word;

            StackLayout listLayout = new StackLayout();
            listLayout.Spacing = 6;
            listLayout.HorizontalContentAlignment = HorizontalAlignment.Stretch;

            for (int g = 0; g < _groups.Count; g++)
            {
                DuplicateGroup grp = _groups[g];
                GroupBox box = new GroupBox();
                box.Text = "命令：" + grp.NormalizedKey;
                box.Padding = new Padding(8, 6);

                StackLayout inner = new StackLayout();
                inner.Spacing = 4;

                for (int i = 0; i < grp.Items.Count; i++)
                {
                    CommandItem item = grp.Items[i];
                    CheckBox cb = new CheckBox();
                    string aliasPart = string.IsNullOrWhiteSpace(item.Alias) ? "" : "  [别名: " + item.Alias.Trim() + "]";
                    cb.Text = "保留：【" + item.Name + "】  —  " + item.Macro + aliasPart;
                    cb.Checked = (i == 0); // 每组默认保留第 1 条

                    CheckEntry entry = new CheckEntry();
                    entry.Item = item;
                    entry.Box = cb;
                    _entries.Add(entry);
                    inner.Items.Add(cb);
                }

                box.Content = inner;
                listLayout.Items.Add(box);
            }

            Scrollable scroll = new Scrollable();
            scroll.ExpandContentWidth = true;
            scroll.ExpandContentHeight = false;
            scroll.Border = BorderType.Line;
            scroll.Content = new Panel
            {
                Padding = new Padding(8),
                Content = listLayout
            };

            Button cleanBtn = new Button();
            cleanBtn.Text = "清理未勾选项";
            cleanBtn.Click += delegate
            {
                IdsToRemove.Clear();
                for (int i = 0; i < _entries.Count; i++)
                {
                    if (_entries[i].Box.Checked != true)
                    {
                        IdsToRemove.Add(_entries[i].Item.Id);
                    }
                }
                if (IdsToRemove.Count == 0)
                {
                    MessageBox.Show(this, "当前没有取消勾选任何项，无需清理。", "提示");
                    return;
                }
                Close(true);
            };

            Button cancelBtn = new Button();
            cancelBtn.Text = "取消";
            cancelBtn.Click += delegate
            {
                Close(false);
            };

            DefaultButton = cleanBtn;
            AbortButton = cancelBtn;

            DynamicLayout layout = new DynamicLayout();
            layout.Spacing = new Size(6, 8);
            layout.AddRow(intro);
            layout.Add(scroll, true, true);
            layout.AddRow(new TableLayout
            {
                Spacing = new Size(8, 0),
                Rows =
                {
                    new TableRow(
                        new TableCell(null, true),
                        new TableCell(cancelBtn, false),
                        new TableCell(cleanBtn, false)
                    )
                }
            });

            Content = layout;
        }
    }
}
