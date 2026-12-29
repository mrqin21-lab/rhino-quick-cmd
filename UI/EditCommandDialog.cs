using System;
using System.Collections.Generic;
using Eto.Drawing;
using Eto.Forms;
using RhinoQuickCmd.Models;
using RhinoQuickCmd.Services;

namespace RhinoQuickCmd.UI
{
    /// <summary>
    /// 添加/编辑常用命令弹窗：含抓取刚用命令、搜索内置命令、智能重复提醒与别名同步
    /// </summary>
    public class EditCommandDialog : Dialog<bool>
    {
        private readonly List<CommandItem> _existingItems;
        private readonly CommandItem _editingItem;
        private readonly bool _isNew;
        private readonly Dictionary<string, string> _rhinoAliases;

        private TextBox _nameBox;
        private TextBox _macroBox;
        private TextBox _aliasBox;
        private CheckBox _syncAliasCheck;
        private DropDown _colorDrop;
        private CheckBox _cancelPrevCheck;

        private Panel _dupBanner;
        private Label _dupLabel;
        private Button _locateBtn;
        private string _duplicateTargetId = "";

        private Panel _aliasBanner;
        private Label _aliasWarnLabel;
        private bool _updatingCancelAuto = false;

        public CommandItem ResultItem { get; private set; }
        public bool ShouldSyncAlias { get; private set; }
        public string LocateRequestedItemId { get; private set; }

        public EditCommandDialog(List<CommandItem> existingItems, CommandItem editingItem)
        {
            _existingItems = existingItems == null ? new List<CommandItem>() : existingItems;
            _editingItem = editingItem;
            _isNew = (editingItem == null);
            _rhinoAliases = AliasSyncService.GetAllAliases();
            LocateRequestedItemId = "";

            Title = _isNew ? "添加常用命令" : "编辑常用命令";
            ClientSize = new Size(490, 390);
            MinimumSize = new Size(430, 350);
            Padding = new Padding(14);
            Resizable = true;

            BuildUI();
            LoadInitialValues();
            RunDuplicateCheck();
            RunAliasCheck();
        }

        private void BuildUI()
        {
            _nameBox = new TextBox();
            _nameBox.PlaceholderText = "例如：双轨扫掠、挤出成实体";

            _macroBox = new TextBox();
            _macroBox.PlaceholderText = "例如：! _Sweep2 或脚本命令宏";
            _macroBox.TextChanged += delegate
            {
                AutoAdjustCancelPrev();
                RunDuplicateCheck();
                RunAliasCheck();
            };

            Button grabBtn = new Button();
            grabBtn.Text = "抓取刚用";
            grabBtn.ToolTip = "读取你刚才在犀牛里执行过的命令";
            grabBtn.Click += delegate
            {
                OnGrabRecentCommand(grabBtn);
            };

            Button pickBtn = new Button();
            pickBtn.Text = "查找命令";
            pickBtn.ToolTip = "从 Rhino 全部内置命令中搜索选择";
            pickBtn.Click += delegate
            {
                OnPickBuiltinCommand();
            };

            // 重复命令提醒黄条
            _dupLabel = new Label();
            _dupLabel.Wrap = WrapMode.Word;
            _dupLabel.TextColor = Color.FromArgb(135, 86, 10);

            _locateBtn = new Button();
            _locateBtn.Text = "定位到已有项";
            _locateBtn.Click += delegate
            {
                if (!string.IsNullOrEmpty(_duplicateTargetId))
                {
                    LocateRequestedItemId = _duplicateTargetId;
                    Close(false);
                }
            };

            _dupBanner = new Panel();
            _dupBanner.BackgroundColor = Color.FromArgb(255, 245, 214);
            _dupBanner.Padding = new Padding(8, 6);
            _dupBanner.Visible = false;
            _dupBanner.Content = new TableLayout
            {
                Spacing = new Size(8, 0),
                Rows =
                {
                    new TableRow(
                        new TableCell(_dupLabel, true),
                        new TableCell(_locateBtn, false)
                    )
                }
            };

            _aliasBox = new TextBox();
            _aliasBox.PlaceholderText = "可选，例如：2g、HH（留空则不设置别名）";
            _aliasBox.TextChanged += delegate
            {
                RunAliasCheck();
            };

            _syncAliasCheck = new CheckBox();
            _syncAliasCheck.Text = "保存时同步写入 Rhino 命令别名";
            _syncAliasCheck.Checked = true;

            _aliasWarnLabel = new Label();
            _aliasWarnLabel.Wrap = WrapMode.Word;
            _aliasWarnLabel.TextColor = Color.FromArgb(135, 86, 10);

            _aliasBanner = new Panel();
            _aliasBanner.BackgroundColor = Color.FromArgb(255, 245, 214);
            _aliasBanner.Padding = new Padding(8, 5);
            _aliasBanner.Visible = false;
            _aliasBanner.Content = _aliasWarnLabel;

            _colorDrop = new DropDown();
            for (int i = 0; i < ColorPalette.AccentOptions.Length; i++)
            {
                _colorDrop.Items.Add(ColorPalette.AccentOptions[i].Label);
            }
            _colorDrop.SelectedIndex = 0;

            _cancelPrevCheck = new CheckBox();
            _cancelPrevCheck.Text = "执行前取消上一个命令（推荐；透明选择/缩放命令会自动取消勾选）";
            _cancelPrevCheck.Checked = true;

            Button saveBtn = new Button();
            saveBtn.Text = _isNew ? "添加" : "保存";
            saveBtn.Click += delegate
            {
                OnSave();
            };

            Button cancelBtn = new Button();
            cancelBtn.Text = "取消";
            cancelBtn.Click += delegate
            {
                Close(false);
            };

            DefaultButton = saveBtn;
            AbortButton = cancelBtn;

            DynamicLayout layout = new DynamicLayout();
            layout.Spacing = new Size(6, 7);

            layout.AddRow(MakeFieldLabel("显示名称（必填）"));
            layout.AddRow(_nameBox);

            layout.AddRow(MakeFieldLabel("Rhino 命令 / 宏（必填）"));
            layout.AddRow(new TableLayout
            {
                Spacing = new Size(6, 0),
                Rows =
                {
                    new TableRow(
                        new TableCell(_macroBox, true),
                        new TableCell(grabBtn, false),
                        new TableCell(pickBtn, false)
                    )
                }
            });
            layout.AddRow(_dupBanner);

            layout.AddRow(MakeFieldLabel("命令别名（可选）"));
            layout.AddRow(_aliasBox);
            layout.AddRow(_syncAliasCheck);
            layout.AddRow(_aliasBanner);

            layout.AddRow(MakeFieldLabel("左侧柔和色条（可选视觉区分）"));
            layout.AddRow(_colorDrop);
            layout.AddRow(_cancelPrevCheck);

            layout.Add(null, false, true);
            layout.AddRow(new TableLayout
            {
                Spacing = new Size(8, 0),
                Rows =
                {
                    new TableRow(
                        new TableCell(null, true),
                        new TableCell(cancelBtn, false),
                        new TableCell(saveBtn, false)
                    )
                }
            });

            Content = layout;
        }

        private static Label MakeFieldLabel(string text)
        {
            Label lbl = new Label();
            lbl.Text = text;
            return lbl;
        }

        private void LoadInitialValues()
        {
            if (_editingItem != null)
            {
                _nameBox.Text = _editingItem.Name == null ? "" : _editingItem.Name;
                _macroBox.Text = _editingItem.Macro == null ? "" : _editingItem.Macro;
                _aliasBox.Text = _editingItem.Alias == null ? "" : _editingItem.Alias;
                _cancelPrevCheck.Checked = _editingItem.CancelPrevious;

                int selIdx = 0;
                for (int i = 0; i < ColorPalette.AccentOptions.Length; i++)
                {
                    if (string.Equals(ColorPalette.AccentOptions[i].Key, _editingItem.AccentColor, StringComparison.OrdinalIgnoreCase))
                    {
                        selIdx = i;
                        break;
                    }
                }
                _colorDrop.SelectedIndex = selIdx;
            }
        }

        private void AutoAdjustCancelPrev()
        {
            if (_updatingCancelAuto)
            {
                return;
            }
            string raw = _macroBox.Text == null ? "" : _macroBox.Text.Trim();
            if (raw.StartsWith("'"))
            {
                _updatingCancelAuto = true;
                _cancelPrevCheck.Checked = false;
                _updatingCancelAuto = false;
            }
        }

        private string ResolveAlias(string alias)
        {
            if (string.IsNullOrWhiteSpace(alias))
            {
                return null;
            }
            string val;
            if (_rhinoAliases.TryGetValue(alias.Trim(), out val))
            {
                return val;
            }
            return null;
        }

        private void RunDuplicateCheck()
        {
            string macro = _macroBox.Text == null ? "" : _macroBox.Text.Trim();
            string excludeId = _editingItem == null ? "" : _editingItem.Id;
            DuplicateCheckResult res = CommandNormalizer.CheckDuplicate(_existingItems, macro, excludeId, ResolveAlias);

            if (res.Kind == DuplicateMatchKind.None || res.Matches.Count == 0)
            {
                _dupBanner.Visible = false;
                _duplicateTargetId = "";
                return;
            }

            CommandItem first = res.Matches[0];
            _duplicateTargetId = first.Id;

            List<string> names = new List<string>();
            for (int i = 0; i < Math.Min(3, res.Matches.Count); i++)
            {
                names.Add("【" + res.Matches[i].Name + "】");
            }
            string namesStr = string.Join("、", names.ToArray());

            if (res.Kind == DuplicateMatchKind.ExactMatch)
            {
                string extra = string.IsNullOrEmpty(res.Normalized.ExpandedFromAlias)
                    ? ""
                    : "（别名 " + res.Normalized.ExpandedFromAlias + " 对应同一命令）";
                _dupLabel.Text = "⚠ 列表中已有相同命令：" + namesStr + extra + "。你可以直接定位，或点击保存仍然保留。";
                _dupBanner.BackgroundColor = Color.FromArgb(255, 240, 200);
            }
            else
            {
                _dupLabel.Text = "提示：已有同主命令但参数不同的项：" + namesStr + "，可按需共存。";
                _dupBanner.BackgroundColor = Color.FromArgb(232, 244, 255);
            }
            _dupBanner.Visible = true;
        }

        private void RunAliasCheck()
        {
            string alias = _aliasBox.Text == null ? "" : _aliasBox.Text.Trim();
            if (string.IsNullOrEmpty(alias))
            {
                _aliasBanner.Visible = false;
                return;
            }

            List<string> warnings = new List<string>();
            string excludeId = _editingItem == null ? "" : _editingItem.Id;

            // 检查面板内部别名冲突
            for (int i = 0; i < _existingItems.Count; i++)
            {
                CommandItem item = _existingItems[i];
                if (item == null || item.IsSeparator) continue;
                if (!string.IsNullOrEmpty(excludeId) && string.Equals(item.Id, excludeId, StringComparison.OrdinalIgnoreCase)) continue;
                if (!string.IsNullOrWhiteSpace(item.Alias) && string.Equals(item.Alias.Trim(), alias, StringComparison.OrdinalIgnoreCase))
                {
                    warnings.Add("面板中【" + item.Name + "】已使用别名 " + alias);
                    break;
                }
            }

            // 检查 Rhino 已有别名是否指向不同命令
            string existingRhinoMacro;
            if (_rhinoAliases.TryGetValue(alias, out existingRhinoMacro))
            {
                string curNorm = CommandNormalizer.NormalizeMacro(_macroBox.Text, null).FullKey;
                string rhinoNorm = CommandNormalizer.NormalizeMacro(existingRhinoMacro, null).FullKey;
                if (!string.IsNullOrEmpty(curNorm) && !string.Equals(curNorm, rhinoNorm, StringComparison.OrdinalIgnoreCase))
                {
                    warnings.Add("Rhino 现有别名 " + alias + " 指向：" + existingRhinoMacro + "（保存同步将覆盖它）");
                }
            }

            if (warnings.Count > 0)
            {
                _aliasWarnLabel.Text = "⚠ " + string.Join("；", warnings.ToArray());
                _aliasBanner.Visible = true;
            }
            else
            {
                _aliasBanner.Visible = false;
            }
        }

        private void OnGrabRecentCommand(Control anchor)
        {
            List<RecentCommandEntry> recents = RecentCommandTracker.Instance.GetRecentCommands();
            if (recents.Count == 0)
            {
                MessageBox.Show(this, "暂时没有抓到最近执行过的命令。\n你可以先在犀牛里点一下想收藏的原生图标，再回来点「抓取刚用」。", "提示");
                return;
            }

            if (recents.Count == 1)
            {
                ApplyPickedRecent(recents[0]);
                return;
            }

            ContextMenu menu = new ContextMenu();
            for (int i = 0; i < Math.Min(12, recents.Count); i++)
            {
                RecentCommandEntry entry = recents[i];
                ButtonMenuItem mi = new ButtonMenuItem();
                mi.Text = entry.GetDisplayText() + "   [" + entry.Macro + "]";
                mi.Click += delegate
                {
                    ApplyPickedRecent(entry);
                };
                menu.Items.Add(mi);
            }
            menu.Show(anchor);
        }

        private void ApplyPickedRecent(RecentCommandEntry entry)
        {
            _macroBox.Text = entry.Macro;
            if (string.IsNullOrWhiteSpace(_nameBox.Text))
            {
                _nameBox.Text = string.IsNullOrEmpty(entry.LocalName) ? entry.EnglishName : entry.LocalName;
            }
            if (string.IsNullOrWhiteSpace(_aliasBox.Text))
            {
                string core = CommandNormalizer.NormalizeMacro(entry.Macro, null).FullKey;
                string autoAlias = AliasSyncService.FindAliasForMacro(core);
                if (!string.IsNullOrEmpty(autoAlias))
                {
                    _aliasBox.Text = autoAlias;
                }
            }
        }

        private void OnPickBuiltinCommand()
        {
            BuiltinCommandPickerDialog dlg = new BuiltinCommandPickerDialog();
            if (dlg.ShowModal(this))
            {
                _macroBox.Text = "! _" + dlg.SelectedEnglishName;
                if (string.IsNullOrWhiteSpace(_nameBox.Text))
                {
                    _nameBox.Text = string.IsNullOrEmpty(dlg.SelectedLocalName) ? dlg.SelectedEnglishName : dlg.SelectedLocalName;
                }
                if (string.IsNullOrWhiteSpace(_aliasBox.Text))
                {
                    string core = CommandNormalizer.NormalizeMacro(_macroBox.Text, null).FullKey;
                    string autoAlias = AliasSyncService.FindAliasForMacro(core);
                    if (!string.IsNullOrEmpty(autoAlias))
                    {
                        _aliasBox.Text = autoAlias;
                    }
                }
            }
        }

        private void OnSave()
        {
            string name = _nameBox.Text == null ? "" : _nameBox.Text.Trim();
            string macro = _macroBox.Text == null ? "" : _macroBox.Text.Trim();
            string alias = _aliasBox.Text == null ? "" : _aliasBox.Text.Trim();

            if (string.IsNullOrEmpty(name))
            {
                MessageBox.Show(this, "请填写显示名称。", "提示", MessageBoxType.Warning);
                _nameBox.Focus();
                return;
            }
            if (string.IsNullOrEmpty(macro))
            {
                MessageBox.Show(this, "请填写 Rhino 命令或宏。", "提示", MessageBoxType.Warning);
                _macroBox.Focus();
                return;
            }

            bool syncAlias = (_syncAliasCheck.Checked == true) && !string.IsNullOrEmpty(alias);

            // 若勾选同步且 Rhino 中该别名已指向其他不同宏，给出二次确认
            if (syncAlias)
            {
                string existingRhinoMacro;
                if (_rhinoAliases.TryGetValue(alias, out existingRhinoMacro))
                {
                    string curNorm = CommandNormalizer.NormalizeMacro(macro, null).FullKey;
                    string rhinoNorm = CommandNormalizer.NormalizeMacro(existingRhinoMacro, null).FullKey;
                    if (!string.Equals(curNorm, rhinoNorm, StringComparison.OrdinalIgnoreCase))
                    {
                        DialogResult confirm = MessageBox.Show(
                            this,
                            "Rhino 中已有别名「" + alias + "」，当前指向：\n" + existingRhinoMacro + "\n\n确定要将其覆盖为：\n" + macro + " ？",
                            "别名冲突确认",
                            MessageBoxButtons.YesNo,
                            MessageBoxType.Question);
                        if (confirm != DialogResult.Yes)
                        {
                            return;
                        }
                    }
                }
            }

            string colorKey = "None";
            int selIdx = _colorDrop.SelectedIndex;
            if (selIdx >= 0 && selIdx < ColorPalette.AccentOptions.Length)
            {
                colorKey = ColorPalette.AccentOptions[selIdx].Key;
            }

            CommandItem result = _editingItem == null ? new CommandItem() : _editingItem.Clone(false);
            result.IsSeparator = false;
            result.Name = name;
            result.Macro = macro;
            result.Alias = alias;
            result.AccentColor = colorKey;
            result.CancelPrevious = (_cancelPrevCheck.Checked == true);

            ResultItem = result;
            ShouldSyncAlias = syncAlias;
            Close(true);
        }
    }
}
