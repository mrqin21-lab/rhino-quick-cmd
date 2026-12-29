using System;
using System.Collections.Generic;
using Eto.Drawing;
using Eto.Forms;
using RhinoQuickCmd.Models;
using RhinoQuickCmd.Services;

namespace RhinoQuickCmd.UI
{
    /// <summary>
    /// 从 Rhino 现有命令别名批量导入到面板的弹窗
    /// </summary>
    public class ImportAliasDialog : Dialog<bool>
    {
        private sealed class AliasRow
        {
            public string Alias { get; set; }
            public string Macro { get; set; }
            public bool AlreadyInPanel { get; set; }
            public CheckBox Check { get; set; }
        }

        private readonly List<CommandItem> _existingItems;
        private readonly List<AliasRow> _allRows = new List<AliasRow>();
        private TextBox _filterBox;
        private StackLayout _listContainer;
        private Label _summaryLabel;

        public List<CommandItem> ImportedItems { get; private set; }

        public ImportAliasDialog(List<CommandItem> existingItems)
        {
            _existingItems = existingItems == null ? new List<CommandItem>() : existingItems;
            ImportedItems = new List<CommandItem>();

            Title = "从 Rhino 现有别名导入";
            ClientSize = new Size(540, 460);
            MinimumSize = new Size(420, 320);
            Padding = new Padding(12);
            Resizable = true;

            LoadAliases();
            BuildUI();
            RenderList("");
        }

        private void LoadAliases()
        {
            Dictionary<string, string> all = AliasSyncService.GetAllAliases();
            HashSet<string> existingKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < _existingItems.Count; i++)
            {
                CommandItem item = _existingItems[i];
                if (item != null && !item.IsSeparator)
                {
                    string k = CommandNormalizer.NormalizeMacro(item.Macro, null).FullKey;
                    if (!string.IsNullOrEmpty(k))
                    {
                        existingKeys.Add(k);
                    }
                }
            }

            List<string> sortedKeys = new List<string>(all.Keys);
            sortedKeys.Sort(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < sortedKeys.Count; i++)
            {
                string alias = sortedKeys[i];
                string macro = all[alias];
                string norm = CommandNormalizer.NormalizeMacro(macro, null).FullKey;
                bool exists = !string.IsNullOrEmpty(norm) && existingKeys.Contains(norm);

                CheckBox cb = new CheckBox();
                cb.Checked = false;
                string suffix = exists ? "   [面板已有]" : "";
                cb.Text = alias + "  →  " + macro + suffix;
                if (exists)
                {
                    cb.TextColor = Color.FromArgb(140, 144, 150);
                }

                AliasRow row = new AliasRow();
                row.Alias = alias;
                row.Macro = macro;
                row.AlreadyInPanel = exists;
                row.Check = cb;
                _allRows.Add(row);
            }
        }

        private void BuildUI()
        {
            _filterBox = new TextBox();
            _filterBox.PlaceholderText = "搜索别名或命令宏...";
            _filterBox.TextChanged += delegate
            {
                RenderList(_filterBox.Text);
            };

            _summaryLabel = new Label();
            _summaryLabel.TextColor = Color.FromArgb(120, 124, 130);

            _listContainer = new StackLayout();
            _listContainer.Spacing = 4;
            _listContainer.HorizontalContentAlignment = HorizontalAlignment.Stretch;

            Scrollable scroll = new Scrollable();
            scroll.ExpandContentWidth = true;
            scroll.ExpandContentHeight = false;
            scroll.Border = BorderType.Line;
            scroll.Content = new Panel
            {
                Padding = new Padding(8),
                Content = _listContainer
            };

            Button selectNewBtn = new Button();
            selectNewBtn.Text = "全选可见未添加项";
            selectNewBtn.Click += delegate
            {
                string kw = _filterBox.Text == null ? "" : _filterBox.Text.Trim();
                for (int i = 0; i < _allRows.Count; i++)
                {
                    AliasRow row = _allRows[i];
                    if (!row.AlreadyInPanel && MatchFilter(row, kw))
                    {
                        row.Check.Checked = true;
                    }
                }
            };

            Button clearSelBtn = new Button();
            clearSelBtn.Text = "清空勾选";
            clearSelBtn.Click += delegate
            {
                for (int i = 0; i < _allRows.Count; i++)
                {
                    _allRows[i].Check.Checked = false;
                }
            };

            Button importBtn = new Button();
            importBtn.Text = "导入选中项";
            importBtn.Click += delegate
            {
                OnImport();
            };

            Button cancelBtn = new Button();
            cancelBtn.Text = "取消";
            cancelBtn.Click += delegate
            {
                Close(false);
            };

            DefaultButton = importBtn;
            AbortButton = cancelBtn;

            DynamicLayout layout = new DynamicLayout();
            layout.Spacing = new Size(6, 8);
            layout.AddRow(_filterBox);
            layout.AddRow(new TableLayout
            {
                Spacing = new Size(8, 0),
                Rows =
                {
                    new TableRow(
                        new TableCell(_summaryLabel, true),
                        new TableCell(selectNewBtn, false),
                        new TableCell(clearSelBtn, false)
                    )
                }
            });
            layout.Add(scroll, true, true);
            layout.AddRow(new TableLayout
            {
                Spacing = new Size(8, 0),
                Rows =
                {
                    new TableRow(
                        new TableCell(null, true),
                        new TableCell(cancelBtn, false),
                        new TableCell(importBtn, false)
                    )
                }
            });

            Content = layout;
        }

        private static bool MatchFilter(AliasRow row, string kw)
        {
            if (string.IsNullOrEmpty(kw))
            {
                return true;
            }
            return row.Alias.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0 ||
                   row.Macro.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void RenderList(string keyword)
        {
            string kw = keyword == null ? "" : keyword.Trim();
            _listContainer.Items.Clear();

            int shown = 0;
            int missing = 0;
            for (int i = 0; i < _allRows.Count; i++)
            {
                AliasRow row = _allRows[i];
                if (MatchFilter(row, kw))
                {
                    _listContainer.Items.Add(row.Check);
                    shown++;
                    if (!row.AlreadyInPanel)
                    {
                        missing++;
                    }
                }
            }
            _summaryLabel.Text = "共显示 " + shown + " 条别名（其中 " + missing + " 条面板尚未添加）";
        }

        private void OnImport()
        {
            ImportedItems.Clear();
            for (int i = 0; i < _allRows.Count; i++)
            {
                AliasRow row = _allRows[i];
                if (row.Check.Checked == true)
                {
                    string displayName = DeriveFriendlyName(row.Macro, row.Alias);
                    bool cancelPrev = !row.Macro.Trim().StartsWith("'");
                    ImportedItems.Add(CommandItem.CreateCommand(displayName, row.Macro, row.Alias, "None", cancelPrev));
                }
            }

            if (ImportedItems.Count == 0)
            {
                MessageBox.Show(this, "请先勾选要导入的别名。", "提示");
                return;
            }

            Close(true);
        }

        private static string DeriveFriendlyName(string macro, string fallbackAlias)
        {
            string primary = CommandNormalizer.NormalizeMacro(macro, null).PrimaryCommand;
            if (!string.IsNullOrEmpty(primary))
            {
                try
                {
                    Guid id = Rhino.Commands.Command.LookupCommandId(primary, true);
                    if (id != Guid.Empty)
                    {
                        string local = Rhino.Commands.Command.LookupCommandName(id, false);
                        if (!string.IsNullOrWhiteSpace(local))
                        {
                            return local;
                        }
                    }
                }
                catch
                {
                }
                return primary;
            }
            return fallbackAlias;
        }
    }
}
