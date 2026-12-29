using System;
using System.Collections.Generic;
using Eto.Drawing;
using Eto.Forms;
using Rhino.Commands;

namespace RhinoQuickCmd.UI
{
    /// <summary>
    /// 搜索并选择 Rhino 全部内置命令的弹窗（支持中英文模糊匹配）
    /// </summary>
    public class BuiltinCommandPickerDialog : Dialog<bool>
    {
        private sealed class CmdEntry
        {
            public string EnglishName { get; set; }
            public string LocalName { get; set; }
            public string Display { get; set; }
        }

        private readonly List<CmdEntry> _allCommands = new List<CmdEntry>();
        private readonly List<CmdEntry> _filtered = new List<CmdEntry>();
        private TextBox _searchBox;
        private ListBox _listBox;
        private Label _countLabel;

        public string SelectedEnglishName { get; private set; }
        public string SelectedLocalName { get; private set; }

        public BuiltinCommandPickerDialog()
        {
            Title = "查找 Rhino 内置命令";
            ClientSize = new Size(460, 440);
            MinimumSize = new Size(380, 320);
            Padding = new Padding(12);
            Resizable = true;
            SelectedEnglishName = "";
            SelectedLocalName = "";

            LoadAllCommands();
            BuildUI();
            ApplyFilter("");
        }

        private void LoadAllCommands()
        {
            try
            {
                string[] names = Rhino.Commands.Command.GetCommandNames(true, false);
                if (names != null)
                {
                    Array.Sort(names, StringComparer.OrdinalIgnoreCase);
                    for (int i = 0; i < names.Length; i++)
                    {
                        string eng = names[i];
                        if (string.IsNullOrWhiteSpace(eng))
                        {
                            continue;
                        }
                        string loc = eng;
                        try
                        {
                            Guid id = Rhino.Commands.Command.LookupCommandId(eng, true);
                            if (id != Guid.Empty)
                            {
                                string foundLocal = Rhino.Commands.Command.LookupCommandName(id, false);
                                if (!string.IsNullOrWhiteSpace(foundLocal))
                                {
                                    loc = foundLocal;
                                }
                            }
                        }
                        catch
                        {
                        }

                        CmdEntry entry = new CmdEntry();
                        entry.EnglishName = eng;
                        entry.LocalName = loc;
                        if (string.Equals(eng, loc, StringComparison.OrdinalIgnoreCase))
                        {
                            entry.Display = eng;
                        }
                        else
                        {
                            entry.Display = loc + "  (" + eng + ")";
                        }
                        _allCommands.Add(entry);
                    }
                }
            }
            catch
            {
            }
        }

        private void BuildUI()
        {
            _searchBox = new TextBox();
            _searchBox.PlaceholderText = "输入中文或英文关键词搜索，例如：扫掠 或 Sweep";
            _searchBox.TextChanged += delegate
            {
                ApplyFilter(_searchBox.Text);
            };
            _searchBox.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Keys.Enter)
                {
                    ConfirmSelection();
                    e.Handled = true;
                }
                else if (e.Key == Keys.Escape)
                {
                    Close(false);
                    e.Handled = true;
                }
            };

            _countLabel = new Label();
            _countLabel.TextColor = Color.FromArgb(120, 124, 130);

            _listBox = new ListBox();
            _listBox.MouseDoubleClick += delegate
            {
                ConfirmSelection();
            };

            Button okBtn = new Button();
            okBtn.Text = "确定";
            okBtn.Click += delegate
            {
                ConfirmSelection();
            };

            Button cancelBtn = new Button();
            cancelBtn.Text = "取消";
            cancelBtn.Click += delegate
            {
                Close(false);
            };

            DefaultButton = okBtn;
            AbortButton = cancelBtn;

            DynamicLayout layout = new DynamicLayout();
            layout.Spacing = new Size(6, 8);
            layout.AddRow(_searchBox);
            layout.AddRow(_countLabel);
            layout.Add(_listBox, true, true);
            layout.AddRow(new TableLayout
            {
                Spacing = new Size(8, 0),
                Rows =
                {
                    new TableRow(
                        new TableCell(null, true),
                        new TableCell(cancelBtn, false),
                        new TableCell(okBtn, false)
                    )
                }
            });

            Content = layout;
        }

        private void ApplyFilter(string keyword)
        {
            string kw = keyword == null ? "" : keyword.Trim();
            _filtered.Clear();
            _listBox.Items.Clear();

            int limit = 300;
            int totalMatched = 0;
            for (int i = 0; i < _allCommands.Count; i++)
            {
                CmdEntry entry = _allCommands[i];
                bool matched = string.IsNullOrEmpty(kw) ||
                               entry.EnglishName.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0 ||
                               entry.LocalName.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0;
                if (matched)
                {
                    totalMatched++;
                    if (_filtered.Count < limit)
                    {
                        _filtered.Add(entry);
                        _listBox.Items.Add(entry.Display);
                    }
                }
            }

            if (_filtered.Count > 0)
            {
                _listBox.SelectedIndex = 0;
            }

            if (totalMatched > limit)
            {
                _countLabel.Text = "共匹配 " + totalMatched + " 条命令（仅显示前 " + limit + " 条，请继续输入缩小范围）";
            }
            else
            {
                _countLabel.Text = "共匹配 " + totalMatched + " 条命令";
            }
        }

        private void ConfirmSelection()
        {
            int idx = _listBox.SelectedIndex;
            if (idx < 0 || idx >= _filtered.Count)
            {
                return;
            }
            SelectedEnglishName = _filtered[idx].EnglishName;
            SelectedLocalName = _filtered[idx].LocalName;
            Close(true);
        }
    }
}
