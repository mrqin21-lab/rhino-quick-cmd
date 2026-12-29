using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Eto.Drawing;
using Eto.Forms;
using Rhino;
using Rhino.UI;
using RhinoQuickCmd.Models;
using RhinoQuickCmd.Services;

namespace RhinoQuickCmd.UI
{
    /// <summary>
    /// 犀牛原生停靠面板：「常用命令」
    /// </summary>
    [Guid("D8A42C19-3E7B-4F65-91C2-58B04A6E2D73")]
    public class QuickCmdPanel : Panel, IPanel
    {
        public static readonly Guid PanelId = typeof(QuickCmdPanel).GUID;

        private QuickCmdConfig _config;
        private Panel _toolbarHost;
        private TextBox _searchBox;
        private Panel _filterHintBar;
        private Label _filterHintLabel;
        private Scrollable _scrollable;
        private CommandListDrawable _listView;
        private Button _gearBtn;

        public QuickCmdPanel()
        {
            _config = ConfigStorage.Load();
            BuildUI();
            ApplyConfigToUI();
        }

        private void BuildUI()
        {
            Padding = new Padding(0);

            _searchBox = new TextBox();
            _searchBox.PlaceholderText = "搜索命令或别名...";
            _searchBox.TextChanged += delegate
            {
                RefreshDisplayedItems();
            };
            _searchBox.GotFocus += delegate
            {
                ImeAutoSwitchService.Instance.NotifyChineseInputFocused();
            };
            _searchBox.LostFocus += delegate
            {
                ImeAutoSwitchService.Instance.NotifyChineseInputBlurred();
            };
            _searchBox.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Keys.Escape)
                {
                    _searchBox.Text = "";
                    e.Handled = true;
                }
            };

            Button addBtn = new Button();
            addBtn.Text = "+";
            addBtn.Width = 26;
            addBtn.Height = 24;
            addBtn.ToolTip = "添加常用命令";
            addBtn.Click += delegate
            {
                OpenAddCommandDialog();
            };

            _gearBtn = new Button();
            _gearBtn.Text = "⚙";
            _gearBtn.Width = 26;
            _gearBtn.Height = 24;
            _gearBtn.ToolTip = "设置、去重、导入与备份";
            _gearBtn.Click += delegate
            {
                ShowGearMenu();
            };

            TableLayout barLayout = new TableLayout();
            barLayout.Spacing = new Size(4, 0);
            barLayout.Rows.Add(new TableRow(
                new TableCell(_searchBox, true),
                new TableCell(addBtn, false),
                new TableCell(_gearBtn, false)
            ));

            _toolbarHost = new Panel();
            _toolbarHost.Padding = new Padding(5, 5, 5, 3);
            _toolbarHost.Content = barLayout;

            // 搜索过滤提示条
            _filterHintLabel = new Label();
            _filterHintLabel.TextColor = Color.FromArgb(115, 120, 128);
            LinkButton clearFilterLink = new LinkButton();
            clearFilterLink.Text = "清空";
            clearFilterLink.Click += delegate
            {
                _searchBox.Text = "";
            };

            _filterHintBar = new Panel();
            _filterHintBar.Padding = new Padding(6, 2, 6, 3);
            _filterHintBar.Visible = false;
            _filterHintBar.Content = new TableLayout
            {
                Spacing = new Size(6, 0),
                Rows =
                {
                    new TableRow(
                        new TableCell(_filterHintLabel, true),
                        new TableCell(clearFilterLink, false)
                    )
                }
            };

            _scrollable = new Scrollable();
            _scrollable.Border = BorderType.None;
            _scrollable.ExpandContentWidth = true;
            _scrollable.ExpandContentHeight = false;

            _listView = new CommandListDrawable(_scrollable);
            _listView.ItemClicked += OnItemClicked;
            _listView.EditRequested += OnEditRequested;
            _listView.DuplicateRequested += OnDuplicateRequested;
            _listView.DeleteRequested += OnDeleteRequested;
            _listView.AccentColorChanged += OnAccentColorChanged;
            _listView.InsertSeparatorRequested += OnInsertSeparatorRequested;
            _listView.MoveRelativeRequested += OnMoveRelativeRequested;
            _listView.ReorderRequested += OnReorderRequested;
            _listView.AddCommandRequested += OpenAddCommandDialog;
            _listView.AppendSeparatorRequested += OnAppendSeparator;

            _scrollable.Content = _listView;

            TableLayout root = new TableLayout();
            root.Rows.Add(new TableRow(_toolbarHost));
            root.Rows.Add(new TableRow(_filterHintBar));
            root.Rows.Add(new TableRow(new TableCell(_scrollable, true)) { ScaleHeight = true });

            Content = root;
        }

        private void ApplyConfigToUI()
        {
            _searchBox.Visible = _config.ShowSearchBox;
            _listView.RefreshTheme();
            _listView.ApplyDensity(_config.Density);
            _listView.SetShowAliasBadge(_config.ShowAliasBadge);
            RefreshDisplayedItems();
        }

        private void RefreshDisplayedItems()
        {
            string kw = (_config.ShowSearchBox && _searchBox.Text != null) ? _searchBox.Text.Trim() : "";
            bool isFiltering = !string.IsNullOrEmpty(kw);

            if (!isFiltering)
            {
                _filterHintBar.Visible = false;
                _listView.SetItems(_config.Items, true);
                return;
            }

            List<CommandItem> matched = new List<CommandItem>();
            for (int i = 0; i < _config.Items.Count; i++)
            {
                CommandItem item = _config.Items[i];
                if (item == null || item.IsSeparator)
                {
                    continue;
                }
                bool hit = (item.Name != null && item.Name.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0) ||
                           (item.Alias != null && item.Alias.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0) ||
                           (item.Macro != null && item.Macro.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0);
                if (hit)
                {
                    matched.Add(item);
                }
            }

            _filterHintLabel.Text = "找到 " + matched.Count + " 项（清空后可拖拽排序）";
            _filterHintBar.Visible = true;
            _listView.SetItems(matched, false);
        }

        private void SaveAndRefresh()
        {
            ConfigStorage.Save(_config);
            RefreshDisplayedItems();
        }

        private void OnItemClicked(CommandItem item)
        {
            string script = CommandNormalizer.BuildExecutableScript(item);
            if (string.IsNullOrEmpty(script))
            {
                return;
            }

            try
            {
                RhinoApp.InvokeOnUiThread((Action)delegate
                {
                    try
                    {
                        RhinoDoc doc = RhinoDoc.ActiveDoc;
                        if (doc != null)
                        {
                            RhinoApp.RunScript(doc.RuntimeSerialNumber, script, true);
                        }
                        else
                        {
                            RhinoApp.RunScript(script, true);
                        }
                    }
                    catch (Exception ex)
                    {
                        RhinoApp.WriteLine("[常用命令] 执行失败：" + ex.Message);
                    }
                });
            }
            catch (Exception ex)
            {
                RhinoApp.WriteLine("[常用命令] 调度执行失败：" + ex.Message);
            }
        }

        private void OpenAddCommandDialog()
        {
            EditCommandDialog dlg = new EditCommandDialog(_config.Items, null);
            bool ok = dlg.ShowModal(RhinoEtoApp.MainWindow);
            if (!ok && !string.IsNullOrEmpty(dlg.LocateRequestedItemId))
            {
                _searchBox.Text = "";
                RefreshDisplayedItems();
                _listView.FlashAndScrollTo(dlg.LocateRequestedItemId);
                return;
            }

            if (ok && dlg.ResultItem != null)
            {
                if (dlg.ShouldSyncAlias && !string.IsNullOrWhiteSpace(dlg.ResultItem.Alias))
                {
                    AliasSyncService.SetAlias(dlg.ResultItem.Alias, dlg.ResultItem.Macro);
                }
                _config.Items.Add(dlg.ResultItem);
                SaveAndRefresh();
                _listView.FlashAndScrollTo(dlg.ResultItem.Id);
            }
        }

        private void OnEditRequested(CommandItem item)
        {
            EditCommandDialog dlg = new EditCommandDialog(_config.Items, item);
            bool ok = dlg.ShowModal(RhinoEtoApp.MainWindow);
            if (!ok && !string.IsNullOrEmpty(dlg.LocateRequestedItemId))
            {
                _searchBox.Text = "";
                RefreshDisplayedItems();
                _listView.FlashAndScrollTo(dlg.LocateRequestedItemId);
                return;
            }

            if (ok && dlg.ResultItem != null)
            {
                if (dlg.ShouldSyncAlias && !string.IsNullOrWhiteSpace(dlg.ResultItem.Alias))
                {
                    AliasSyncService.SetAlias(dlg.ResultItem.Alias, dlg.ResultItem.Macro);
                }
                int idx = FindIndexById(item.Id);
                if (idx >= 0)
                {
                    _config.Items[idx] = dlg.ResultItem;
                }
                SaveAndRefresh();
            }
        }

        private void OnDuplicateRequested(CommandItem item)
        {
            int idx = FindIndexById(item.Id);
            if (idx < 0)
            {
                return;
            }
            CommandItem copy = item.Clone(true);
            copy.Name = item.Name + " (副本)";
            copy.Alias = ""; // 避免复制后产生别名冲突
            _config.Items.Insert(idx + 1, copy);
            SaveAndRefresh();
            _listView.FlashAndScrollTo(copy.Id);
        }

        private void OnDeleteRequested(CommandItem item)
        {
            if (item == null)
            {
                return;
            }

            if (item.IsSeparator)
            {
                int sepIdx = FindIndexById(item.Id);
                if (sepIdx >= 0)
                {
                    _config.Items.RemoveAt(sepIdx);
                    SaveAndRefresh();
                }
                return;
            }

            bool alsoDeleteAlias = false;
            string alias = item.Alias == null ? "" : item.Alias.Trim();

            if (!string.IsNullOrEmpty(alias) && AliasSyncService.IsAliasExists(alias))
            {
                // 若设有 Rhino 别名，弹出带复选框的小确认窗口（默认不删 Rhino 原别名以防误删）
                Dialog<bool> confirmDlg = new Dialog<bool>();
                confirmDlg.Title = "确认删除";
                confirmDlg.ClientSize = new Size(340, 145);
                confirmDlg.Padding = new Padding(14);
                confirmDlg.Resizable = false;

                Label msg = new Label();
                msg.Text = "确定从面板中删除【" + item.Name + "】吗？";
                msg.Wrap = WrapMode.Word;

                CheckBox delAliasCb = new CheckBox();
                delAliasCb.Text = "同时从 Rhino 删除命令别名「" + alias + "」";
                delAliasCb.Checked = false;

                Button okBtn = new Button();
                okBtn.Text = "删除";
                okBtn.Click += delegate
                {
                    alsoDeleteAlias = (delAliasCb.Checked == true);
                    confirmDlg.Close(true);
                };

                Button cancelBtn = new Button();
                cancelBtn.Text = "取消";
                cancelBtn.Click += delegate
                {
                    confirmDlg.Close(false);
                };

                confirmDlg.DefaultButton = okBtn;
                confirmDlg.AbortButton = cancelBtn;

                DynamicLayout dl = new DynamicLayout();
                dl.Spacing = new Size(6, 10);
                dl.AddRow(msg);
                dl.AddRow(delAliasCb);
                dl.Add(null, false, true);
                dl.AddRow(new TableLayout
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
                confirmDlg.Content = dl;

                if (!confirmDlg.ShowModal(RhinoEtoApp.MainWindow))
                {
                    return;
                }
            }
            else
            {
                DialogResult dr = MessageBox.Show(
                    RhinoEtoApp.MainWindow,
                    "确定从面板中删除【" + item.Name + "】吗？",
                    "确认删除",
                    MessageBoxButtons.YesNo,
                    MessageBoxType.Question);
                if (dr != DialogResult.Yes)
                {
                    return;
                }
            }

            int idx = FindIndexById(item.Id);
            if (idx >= 0)
            {
                _config.Items.RemoveAt(idx);
                if (alsoDeleteAlias && !string.IsNullOrEmpty(alias))
                {
                    AliasSyncService.DeleteAlias(alias);
                }
                SaveAndRefresh();
            }
        }

        private void OnAccentColorChanged(CommandItem item, string colorKey)
        {
            int idx = FindIndexById(item.Id);
            if (idx >= 0)
            {
                _config.Items[idx].AccentColor = string.IsNullOrEmpty(colorKey) ? "None" : colorKey;
                SaveAndRefresh();
            }
        }

        private void OnInsertSeparatorRequested(CommandItem anchorItem, bool below)
        {
            int idx = FindIndexById(anchorItem.Id);
            if (idx < 0)
            {
                return;
            }
            int insertAt = below ? idx + 1 : idx;
            _config.Items.Insert(insertAt, CommandItem.CreateSeparator());
            SaveAndRefresh();
        }

        private void OnAppendSeparator()
        {
            _config.Items.Add(CommandItem.CreateSeparator());
            SaveAndRefresh();
        }

        private void OnMoveRelativeRequested(CommandItem item, int delta)
        {
            int idx = FindIndexById(item.Id);
            if (idx < 0)
            {
                return;
            }
            int target = idx + delta;
            if (target < 0 || target >= _config.Items.Count)
            {
                return;
            }
            CommandItem moving = _config.Items[idx];
            _config.Items.RemoveAt(idx);
            _config.Items.Insert(target, moving);
            SaveAndRefresh();
        }

        private void OnReorderRequested(int sourceIndex, int insertIndex)
        {
            if (sourceIndex < 0 || sourceIndex >= _config.Items.Count)
            {
                return;
            }
            if (insertIndex < 0 || insertIndex > _config.Items.Count)
            {
                return;
            }

            CommandItem moving = _config.Items[sourceIndex];
            _config.Items.RemoveAt(sourceIndex);
            if (insertIndex > sourceIndex)
            {
                insertIndex--;
            }
            if (insertIndex < 0) insertIndex = 0;
            if (insertIndex > _config.Items.Count) insertIndex = _config.Items.Count;

            _config.Items.Insert(insertIndex, moving);
            SaveAndRefresh();
        }

        private int FindIndexById(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return -1;
            }
            for (int i = 0; i < _config.Items.Count; i++)
            {
                if (_config.Items[i] != null && string.Equals(_config.Items[i].Id, id, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }
            return -1;
        }

        private void ShowGearMenu()
        {
            ContextMenu menu = new ContextMenu();

            ButtonMenuItem addCmd = new ButtonMenuItem();
            addCmd.Text = "添加命令...";
            addCmd.Click += delegate { OpenAddCommandDialog(); };
            menu.Items.Add(addCmd);

            ButtonMenuItem addSep = new ButtonMenuItem();
            addSep.Text = "插入分隔线";
            addSep.Click += delegate { OnAppendSeparator(); };
            menu.Items.Add(addSep);

            menu.Items.Add(new SeparatorMenuItem());

            ButtonMenuItem dupScan = new ButtonMenuItem();
            dupScan.Text = "检查重复命令...";
            dupScan.Click += delegate { OpenDuplicateChecker(); };
            menu.Items.Add(dupScan);

            ButtonMenuItem importAlias = new ButtonMenuItem();
            importAlias.Text = "从 Rhino 别名导入...";
            importAlias.Click += delegate { OpenImportAliasDialog(); };
            menu.Items.Add(importAlias);

            menu.Items.Add(new SeparatorMenuItem());

            ButtonMenuItem densityMenu = new ButtonMenuItem();
            densityMenu.Text = "显示密度";
            AddDensityItem(densityMenu, "紧凑", "Compact");
            AddDensityItem(densityMenu, "标准", "Normal");
            AddDensityItem(densityMenu, "宽松", "Relaxed");
            menu.Items.Add(densityMenu);

            CheckMenuItem toggleSearch = new CheckMenuItem();
            toggleSearch.Text = "显示搜索框";
            toggleSearch.Checked = _config.ShowSearchBox;
            toggleSearch.Click += delegate
            {
                _config.ShowSearchBox = !_config.ShowSearchBox;
                if (!_config.ShowSearchBox)
                {
                    _searchBox.Text = "";
                }
                ConfigStorage.Save(_config);
                ApplyConfigToUI();
            };
            menu.Items.Add(toggleSearch);

            CheckMenuItem toggleBadge = new CheckMenuItem();
            toggleBadge.Text = "显示别名角标";
            toggleBadge.Checked = _config.ShowAliasBadge;
            toggleBadge.Click += delegate
            {
                _config.ShowAliasBadge = !_config.ShowAliasBadge;
                ConfigStorage.Save(_config);
                ApplyConfigToUI();
            };
            menu.Items.Add(toggleBadge);

            if (ImeAutoSwitchService.IsSupportedPlatform)
            {
                ButtonMenuItem imeMenu = new ButtonMenuItem();
                imeMenu.Text = "输入法自动切换";

                CheckMenuItem imeEnable = new CheckMenuItem();
                imeEnable.Text = "启用（进犀牛英文 / 保存文件中文）";
                imeEnable.Checked = _config.AutoSwitchIme;
                imeEnable.Click += delegate
                {
                    _config.AutoSwitchIme = !_config.AutoSwitchIme;
                    ImeAutoSwitchService.Instance.Enabled = _config.AutoSwitchIme;
                    ConfigStorage.Save(_config);
                };
                imeMenu.Items.Add(imeEnable);

                CheckMenuItem imeLeave = new CheckMenuItem();
                imeLeave.Text = "离开犀牛切去其他软件时自动切中文";
                imeLeave.Checked = _config.SwitchChineseOnLeaveRhino;
                imeLeave.Click += delegate
                {
                    _config.SwitchChineseOnLeaveRhino = !_config.SwitchChineseOnLeaveRhino;
                    ImeAutoSwitchService.Instance.SwitchChineseOnLeave = _config.SwitchChineseOnLeaveRhino;
                    ConfigStorage.Save(_config);
                };
                imeMenu.Items.Add(imeLeave);

                imeMenu.Items.Add(new SeparatorMenuItem());

                ButtonMenuItem testEn = new ButtonMenuItem();
                testEn.Text = "测试切换英文";
                testEn.Click += delegate { ImeAutoSwitchService.Instance.ManualTestSwitch(true); };
                imeMenu.Items.Add(testEn);

                ButtonMenuItem testZh = new ButtonMenuItem();
                testZh.Text = "测试切换中文";
                testZh.Click += delegate { ImeAutoSwitchService.Instance.ManualTestSwitch(false); };
                imeMenu.Items.Add(testZh);

                menu.Items.Add(imeMenu);
            }
            else
            {
                ButtonMenuItem imeHint = new ButtonMenuItem();
                imeHint.Text = "输入法自动切换（仅支持 Windows）";
                imeHint.Enabled = false;
                menu.Items.Add(imeHint);
            }

            menu.Items.Add(new SeparatorMenuItem());

            ButtonMenuItem exportItem = new ButtonMenuItem();
            exportItem.Text = "导出配置备份...";
            exportItem.Click += delegate { ExportConfig(); };
            menu.Items.Add(exportItem);

            ButtonMenuItem importItem = new ButtonMenuItem();
            importItem.Text = "导入配置文件...";
            importItem.Click += delegate { ImportConfig(); };
            menu.Items.Add(importItem);

            ButtonMenuItem resetItem = new ButtonMenuItem();
            resetItem.Text = "恢复默认清单";
            resetItem.Click += delegate { ResetToDefaults(); };
            menu.Items.Add(resetItem);

            ButtonMenuItem openDirItem = new ButtonMenuItem();
            openDirItem.Text = "打开配置文件夹";
            openDirItem.Click += delegate { OpenConfigFolder(); };
            menu.Items.Add(openDirItem);

            menu.Show(_gearBtn);
        }

        private void AddDensityItem(ButtonMenuItem parent, string label, string key)
        {
            CheckMenuItem ci = new CheckMenuItem();
            ci.Text = label;
            ci.Checked = string.Equals(_config.Density, key, StringComparison.OrdinalIgnoreCase);
            ci.Click += delegate
            {
                _config.Density = key;
                ConfigStorage.Save(_config);
                ApplyConfigToUI();
            };
            parent.Items.Add(ci);
        }

        private void OpenDuplicateChecker()
        {
            Dictionary<string, string> aliases = AliasSyncService.GetAllAliases();
            Func<string, string> resolver = delegate(string a)
            {
                string val;
                if (aliases.TryGetValue(a, out val))
                {
                    return val;
                }
                return null;
            };

            List<DuplicateGroup> groups = CommandNormalizer.FindDuplicateGroups(_config.Items, resolver);
            if (groups.Count == 0)
            {
                MessageBox.Show(RhinoEtoApp.MainWindow, "太棒了，当前列表没有重复命令！", "检查完成");
                return;
            }

            DuplicateCheckerDialog dlg = new DuplicateCheckerDialog(groups);
            if (dlg.ShowModal(RhinoEtoApp.MainWindow) && dlg.IdsToRemove.Count > 0)
            {
                HashSet<string> removeSet = new HashSet<string>(dlg.IdsToRemove, StringComparer.OrdinalIgnoreCase);
                int removedCount = 0;
                for (int i = _config.Items.Count - 1; i >= 0; i--)
                {
                    if (_config.Items[i] != null && removeSet.Contains(_config.Items[i].Id))
                    {
                        _config.Items.RemoveAt(i);
                        removedCount++;
                    }
                }
                SaveAndRefresh();
                MessageBox.Show(RhinoEtoApp.MainWindow, "已清理 " + removedCount + " 条重复命令。", "清理完成");
            }
        }

        private void OpenImportAliasDialog()
        {
            ImportAliasDialog dlg = new ImportAliasDialog(_config.Items);
            if (dlg.ShowModal(RhinoEtoApp.MainWindow) && dlg.ImportedItems.Count > 0)
            {
                for (int i = 0; i < dlg.ImportedItems.Count; i++)
                {
                    _config.Items.Add(dlg.ImportedItems[i]);
                }
                SaveAndRefresh();
                MessageBox.Show(RhinoEtoApp.MainWindow, "已成功导入 " + dlg.ImportedItems.Count + " 条别名命令。", "导入完成");
            }
        }

        private void ExportConfig()
        {
            Eto.Forms.SaveFileDialog sfd = new Eto.Forms.SaveFileDialog();
            sfd.Title = "导出常用命令配置备份";
            sfd.FileName = "RhinoQuickCmd_backup.json";
            sfd.Filters.Add(new FileFilter("JSON 配置文件 (*.json)", new string[] { ".json" }));
            if (sfd.ShowDialog(RhinoEtoApp.MainWindow) == DialogResult.Ok && !string.IsNullOrEmpty(sfd.FileName))
            {
                try
                {
                    ConfigStorage.ExportToFile(_config, sfd.FileName);
                    MessageBox.Show(RhinoEtoApp.MainWindow, "导出成功：\n" + sfd.FileName, "备份完成");
                }
                catch (Exception ex)
                {
                    MessageBox.Show(RhinoEtoApp.MainWindow, "导出失败：" + ex.Message, "错误", MessageBoxType.Error);
                }
            }
        }

        private void ImportConfig()
        {
            Eto.Forms.OpenFileDialog ofd = new Eto.Forms.OpenFileDialog();
            ofd.Title = "导入常用命令配置";
            ofd.Filters.Add(new FileFilter("JSON 配置文件 (*.json)", new string[] { ".json" }));
            if (ofd.ShowDialog(RhinoEtoApp.MainWindow) == DialogResult.Ok && !string.IsNullOrEmpty(ofd.FileName))
            {
                try
                {
                    QuickCmdConfig loaded = ConfigStorage.ImportFromFile(ofd.FileName);
                    if (loaded == null || loaded.Items == null)
                    {
                        throw new InvalidOperationException("文件格式不正确");
                    }
                    DialogResult dr = MessageBox.Show(
                        RhinoEtoApp.MainWindow,
                        "共读取到 " + loaded.Items.Count + " 项配置。\n确定用该文件替换当前面板清单吗？",
                        "导入确认",
                        MessageBoxButtons.YesNo,
                        MessageBoxType.Question);
                    if (dr == DialogResult.Yes)
                    {
                        _config = loaded;
                        ConfigStorage.Save(_config);
                        ApplyConfigToUI();
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show(RhinoEtoApp.MainWindow, "导入失败：" + ex.Message, "错误", MessageBoxType.Error);
                }
            }
        }

        private void ResetToDefaults()
        {
            DialogResult dr = MessageBox.Show(
                RhinoEtoApp.MainWindow,
                "确定恢复到默认的 81 条精选常用命令清单吗？\n（建议先使用「导出配置备份」保存当前修改）",
                "恢复默认确认",
                MessageBoxButtons.YesNo,
                MessageBoxType.Question);
            if (dr == DialogResult.Yes)
            {
                _config = ConfigStorage.CreateDefaultConfig();
                ConfigStorage.Save(_config);
                ApplyConfigToUI();
            }
        }

        private void OpenConfigFolder()
        {
            try
            {
                string dir = ConfigStorage.GetConfigDirectory();
                if (!System.IO.Directory.Exists(dir))
                {
                    System.IO.Directory.CreateDirectory(dir);
                }
                if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
                {
                    Process.Start("open", dir);
                }
                else if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                {
                    Process.Start("explorer.exe", dir);
                }
                else
                {
                    ProcessStartInfo psi = new ProcessStartInfo();
                    psi.FileName = dir;
                    psi.UseShellExecute = true;
                    Process.Start(psi);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(RhinoEtoApp.MainWindow, "打开目录失败：" + ex.Message, "错误", MessageBoxType.Error);
            }
        }

        #region IPanel 实现

        public void PanelShown(uint documentSerialNumber, ShowPanelReason reason)
        {
            // 每次显示时刷新主题，确保切换 Rhino 深浅色模式后自动适应
            _listView.RefreshTheme();
        }

        public void PanelHidden(uint documentSerialNumber, ShowPanelReason reason)
        {
        }

        public void PanelClosing(uint documentSerialNumber, bool onCloseDocument)
        {
        }

        #endregion
    }
}
