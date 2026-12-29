using System;
using System.Collections.Generic;
using Eto.Drawing;
using Eto.Forms;
using RhinoQuickCmd.Models;

namespace RhinoQuickCmd.UI
{
    /// <summary>
    /// 单列极简命令列表自绘控件：支持防误触拖拽排序、左侧柔和色条、分隔线、别名角标与高亮闪烁定位
    /// </summary>
    public class CommandListDrawable : Drawable
    {
        private readonly Scrollable _hostScroll;
        private List<CommandItem> _displayItems = new List<CommandItem>();
        private List<float> _rowTops = new List<float>();
        private List<float> _rowHeights = new List<float>();
        private float _totalHeight = 200f;

        private ColorPalette _palette;
        private string _density = "Normal";
        private bool _showAliasBadge = true;
        private bool _dragEnabled = true;

        private Font _nameFont;
        private Font _aliasFont;
        private float _commandRowHeight = 29f;
        private float _separatorRowHeight = 12f;

        private int _hoverIndex = -1;
        private int _pressedIndex = -1;
        private bool _leftButtonDown = false;
        private PointF _mouseDownPos = PointF.Empty;
        private bool _isDragging = false;
        private int _dragSourceIndex = -1;
        private int _dragInsertIndex = -1;
        private PointF _currentMousePos = PointF.Empty;

        private string _flashItemId = "";
        private int _flashTicksLeft = 0;
        private UITimer _flashTimer;

        public event Action<CommandItem> ItemClicked;
        public event Action<CommandItem> EditRequested;
        public event Action<CommandItem> DuplicateRequested;
        public event Action<CommandItem> DeleteRequested;
        public event Action<CommandItem, string> AccentColorChanged;
        public event Action<CommandItem, bool> InsertSeparatorRequested;
        public event Action<CommandItem, int> MoveRelativeRequested;
        public event Action<int, int> ReorderRequested;
        public event Action AddCommandRequested;
        public event Action AppendSeparatorRequested;

        public CommandListDrawable(Scrollable hostScroll)
        {
            _hostScroll = hostScroll;
            _palette = ColorPalette.LoadFromRhino();
            CanFocus = false;
            ApplyDensity("Normal");
            BackgroundColor = _palette.Background;
        }

        public void RefreshTheme()
        {
            _palette = ColorPalette.LoadFromRhino();
            BackgroundColor = _palette.Background;
            Invalidate();
        }

        public void ApplyDensity(string density)
        {
            if (density != "Compact" && density != "Normal" && density != "Relaxed")
            {
                density = "Normal";
            }
            _density = density;

            string fontFamily = System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform(System.Runtime.InteropServices.OSPlatform.OSX)
                ? "PingFang SC"
                : "Microsoft YaHei UI";
            float nameSize;
            float aliasSize;

            if (density == "Compact")
            {
                _commandRowHeight = 24f;
                _separatorRowHeight = 10f;
                nameSize = 9.0f;
                aliasSize = 7.5f;
            }
            else if (density == "Relaxed")
            {
                _commandRowHeight = 35f;
                _separatorRowHeight = 14f;
                nameSize = 11.5f;
                aliasSize = 8.5f;
            }
            else
            {
                _commandRowHeight = 29f;
                _separatorRowHeight = 12f;
                nameSize = 10.0f;
                aliasSize = 8.0f;
            }

            if (_nameFont != null)
            {
                _nameFont.Dispose();
            }
            if (_aliasFont != null)
            {
                _aliasFont.Dispose();
            }

            try
            {
                _nameFont = new Font(fontFamily, nameSize);
                _aliasFont = new Font(fontFamily, aliasSize);
            }
            catch
            {
                _nameFont = SystemFonts.Default(nameSize);
                _aliasFont = SystemFonts.Default(aliasSize);
            }

            RecalculateLayout();
            Invalidate();
        }

        public void SetShowAliasBadge(bool show)
        {
            _showAliasBadge = show;
            Invalidate();
        }

        public void SetItems(List<CommandItem> items, bool dragEnabled)
        {
            _displayItems = items == null ? new List<CommandItem>() : new List<CommandItem>(items);
            _dragEnabled = dragEnabled;
            _hoverIndex = -1;
            _pressedIndex = -1;
            _isDragging = false;
            _leftButtonDown = false;
            RecalculateLayout();
            Invalidate();
        }

        private void RecalculateLayout()
        {
            _rowTops = new List<float>(_displayItems.Count);
            _rowHeights = new List<float>(_displayItems.Count);

            float y = 4f;
            for (int i = 0; i < _displayItems.Count; i++)
            {
                CommandItem item = _displayItems[i];
                float h = (item != null && item.IsSeparator) ? _separatorRowHeight : _commandRowHeight;
                _rowTops.Add(y);
                _rowHeights.Add(h);
                y += h;
            }
            y += 18f; // 底部留白便于右键空白处新增

            _totalHeight = Math.Max(y, 120f);
            Height = (int)Math.Ceiling(_totalHeight);
        }

        public void FlashAndScrollTo(string itemId)
        {
            if (string.IsNullOrEmpty(itemId))
            {
                return;
            }

            int targetIdx = -1;
            for (int i = 0; i < _displayItems.Count; i++)
            {
                if (_displayItems[i] != null && string.Equals(_displayItems[i].Id, itemId, StringComparison.OrdinalIgnoreCase))
                {
                    targetIdx = i;
                    break;
                }
            }
            if (targetIdx < 0)
            {
                return;
            }

            if (_hostScroll != null)
            {
                float top = _rowTops[targetIdx];
                float viewportH = _hostScroll.ClientSize.Height > 0 ? _hostScroll.ClientSize.Height : 300f;
                int scrollY = (int)Math.Max(0, top - viewportH * 0.35f);
                _hostScroll.ScrollPosition = new Point(0, scrollY);
            }

            _flashItemId = itemId;
            _flashTicksLeft = 8; // 8 * 150ms = 1.2s
            if (_flashTimer == null)
            {
                _flashTimer = new UITimer();
                _flashTimer.Interval = 0.15;
                _flashTimer.Elapsed += OnFlashTimerElapsed;
            }
            _flashTimer.Start();
            Invalidate();
        }

        private void OnFlashTimerElapsed(object sender, EventArgs e)
        {
            _flashTicksLeft--;
            if (_flashTicksLeft <= 0)
            {
                _flashItemId = "";
                if (_flashTimer != null)
                {
                    _flashTimer.Stop();
                }
            }
            Invalidate();
        }

        private int HitTestRow(float y)
        {
            for (int i = 0; i < _displayItems.Count; i++)
            {
                if (y >= _rowTops[i] && y < _rowTops[i] + _rowHeights[i])
                {
                    return i;
                }
            }
            return -1;
        }

        private int HitTestInsertIndex(float y)
        {
            if (_displayItems.Count == 0)
            {
                return 0;
            }
            for (int i = 0; i < _displayItems.Count; i++)
            {
                float mid = _rowTops[i] + _rowHeights[i] * 0.5f;
                if (y < mid)
                {
                    return i;
                }
            }
            return _displayItems.Count;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            float w = Math.Max(ClientSize.Width, 60f);
            g.FillRectangle(_palette.Background, 0, 0, w, Math.Max(ClientSize.Height, _totalHeight));

            if (_displayItems.Count == 0)
            {
                string emptyMsg = _dragEnabled ? "列表为空，点击右上角 + 添加命令" : "未找到匹配的命令";
                using (SolidBrush emptyBrush = new SolidBrush(_palette.MutedText))
                {
                    g.DrawText(
                        _nameFont,
                        emptyBrush,
                        new RectangleF(10f, 18f, Math.Max(40f, w - 20f), 40f),
                        emptyMsg,
                        FormattedTextWrapMode.Word,
                        FormattedTextAlignment.Center,
                        FormattedTextTrimming.None);
                }
                return;
            }

            SolidBrush textBrush = new SolidBrush(_palette.Text);
            SolidBrush badgeTextBrush = new SolidBrush(_palette.BadgeText);
            SolidBrush badgeBgBrush = new SolidBrush(_palette.BadgeBackground);
            SolidBrush hoverBrush = new SolidBrush(_palette.HoverBackground);
            SolidBrush pressBrush = new SolidBrush(_palette.PressedBackground);
            Pen dividerPen = new Pen(_palette.Divider, 1f);

            try
            {
                for (int i = 0; i < _displayItems.Count; i++)
                {
                    CommandItem item = _displayItems[i];
                    if (item == null)
                    {
                        continue;
                    }

                    float top = _rowTops[i];
                    float h = _rowHeights[i];

                    if (item.IsSeparator)
                    {
                        if (i == _hoverIndex && !_isDragging)
                        {
                            g.FillRectangle(hoverBrush, 4f, top + 1f, Math.Max(20f, w - 8f), Math.Max(4f, h - 2f));
                        }
                        float midY = (float)Math.Floor(top + h * 0.5f) + 0.5f;
                        g.DrawLine(dividerPen, 8f, midY, Math.Max(12f, w - 8f), midY);
                        continue;
                    }

                    bool isFlashing = !string.IsNullOrEmpty(_flashItemId) &&
                                      string.Equals(item.Id, _flashItemId, StringComparison.OrdinalIgnoreCase) &&
                                      (_flashTicksLeft % 2 == 0);

                    if (isFlashing)
                    {
                        g.FillRectangle(_palette.FlashBackground, 2f, top + 1f, Math.Max(20f, w - 4f), Math.Max(8f, h - 2f));
                    }
                    else if (i == _pressedIndex && !_isDragging)
                    {
                        g.FillRectangle(pressBrush, 2f, top + 1f, Math.Max(20f, w - 4f), Math.Max(8f, h - 2f));
                    }
                    else if (i == _hoverIndex && !_isDragging)
                    {
                        g.FillRectangle(hoverBrush, 2f, top + 1f, Math.Max(20f, w - 4f), Math.Max(8f, h - 2f));
                    }

                    // 左侧 3px 柔和色条
                    float textLeft = 10f;
                    Color accent = ColorPalette.GetAccentColor(item.AccentColor);
                    if (accent.A > 0)
                    {
                        g.FillRectangle(accent, 3f, top + 4f, 3f, Math.Max(8f, h - 8f));
                        textLeft = 11f;
                    }

                    // 右侧命令别名小徽章（面板太窄时自动隐藏，避免挤掉中文名）
                    float reservedRight = 6f;
                    string aliasText = item.Alias == null ? "" : item.Alias.Trim();
                    bool drawAlias = _showAliasBadge && !string.IsNullOrEmpty(aliasText) && w >= 115f;
                    if (drawAlias)
                    {
                        SizeF aliasSize = g.MeasureString(_aliasFont, aliasText);
                        float maxBadgeW = Math.Min(aliasSize.Width + 10f, w * 0.36f);
                        float badgeW = Math.Max(20f, maxBadgeW);
                        float badgeH = Math.Min(h - 8f, aliasSize.Height + 4f);
                        float badgeX = w - badgeW - 6f;
                        float badgeY = top + (h - badgeH) * 0.5f;

                        g.FillRectangle(badgeBgBrush, badgeX, badgeY, badgeW, badgeH);
                        g.DrawText(
                            _aliasFont,
                            badgeTextBrush,
                            new RectangleF(badgeX + 2f, badgeY + (badgeH - aliasSize.Height) * 0.5f - 0.5f, badgeW - 4f, aliasSize.Height + 2f),
                            aliasText,
                            FormattedTextWrapMode.None,
                            FormattedTextAlignment.Center,
                            FormattedTextTrimming.CharacterEllipsis);

                        reservedRight = badgeW + 12f;
                    }

                    // 左侧中文显示名
                    SizeF nameSample = g.MeasureString(_nameFont, "中");
                    float textW = Math.Max(20f, w - textLeft - reservedRight);
                    float textY = top + (h - nameSample.Height) * 0.5f - 0.5f;
                    g.DrawText(
                        _nameFont,
                        textBrush,
                        new RectangleF(textLeft, textY, textW, nameSample.Height + 2f),
                        string.IsNullOrEmpty(item.Name) ? "(未命名)" : item.Name,
                        FormattedTextWrapMode.None,
                        FormattedTextAlignment.Left,
                        FormattedTextTrimming.CharacterEllipsis);

                    // 拖拽中的源行稍微淡出提示
                    if (_isDragging && i == _dragSourceIndex)
                    {
                        g.FillRectangle(Color.FromArgb(_palette.Background.Rb, _palette.Background.Gb, _palette.Background.Bb, 130),
                            0f, top, w, h);
                    }
                }

                // 绘制拖拽插入指示线与跟随提示条
                if (_isDragging && _dragSourceIndex >= 0 && _dragSourceIndex < _displayItems.Count)
                {
                    float lineY = 4f;
                    if (_dragInsertIndex >= 0 && _dragInsertIndex < _displayItems.Count)
                    {
                        lineY = _rowTops[_dragInsertIndex];
                    }
                    else if (_displayItems.Count > 0)
                    {
                        int last = _displayItems.Count - 1;
                        lineY = _rowTops[last] + _rowHeights[last];
                    }

                    using (Pen insertPen = new Pen(_palette.InsertLine, 2f))
                    {
                        g.DrawLine(insertPen, 4f, lineY, Math.Max(10f, w - 4f), lineY);
                    }
                    g.FillRectangle(_palette.InsertLine, 2f, lineY - 3f, 6f, 6f);

                    CommandItem dragItem = _displayItems[_dragSourceIndex];
                    string ghostText = dragItem.IsSeparator ? "— 分隔线 —" : dragItem.Name;
                    float ghostY = Math.Max(0f, Math.Min(_totalHeight - 24f, _currentMousePos.Y - 12f));
                    g.FillRectangle(_palette.DragGhostBackground, 6f, ghostY, Math.Max(30f, w - 12f), 22f);
                    g.DrawText(
                        _nameFont,
                        textBrush,
                        new RectangleF(14f, ghostY + 3f, Math.Max(20f, w - 28f), 18f),
                        ghostText,
                        FormattedTextWrapMode.None,
                        FormattedTextAlignment.Left,
                        FormattedTextTrimming.CharacterEllipsis);
                }
            }
            finally
            {
                textBrush.Dispose();
                badgeTextBrush.Dispose();
                badgeBgBrush.Dispose();
                hoverBrush.Dispose();
                pressBrush.Dispose();
                dividerPen.Dispose();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            int idx = HitTestRow(e.Location.Y);

            if (e.Buttons == MouseButtons.Alternate)
            {
                ShowContextMenu(idx, e.Location);
                e.Handled = true;
                return;
            }

            if (e.Buttons == MouseButtons.Primary)
            {
                _leftButtonDown = true;
                _mouseDownPos = e.Location;
                _currentMousePos = e.Location;
                _isDragging = false;
                _pressedIndex = idx;
                _dragSourceIndex = idx;
                _dragInsertIndex = idx;
                Invalidate();
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            _currentMousePos = e.Location;

            if (_leftButtonDown && _dragEnabled && _dragSourceIndex >= 0 && _dragSourceIndex < _displayItems.Count)
            {
                float dx = Math.Abs(e.Location.X - _mouseDownPos.X);
                float dy = Math.Abs(e.Location.Y - _mouseDownPos.Y);
                if (!_isDragging && (dx > 6f || dy > 6f))
                {
                    _isDragging = true;
                    Cursor = Cursors.Move;
                }

                if (_isDragging)
                {
                    _dragInsertIndex = HitTestInsertIndex(e.Location.Y);
                    AutoScrollDuringDrag(e.Location.Y);
                    Invalidate();
                    return;
                }
            }

            int idx = HitTestRow(e.Location.Y);
            if (idx != _hoverIndex)
            {
                _hoverIndex = idx;
                UpdateTooltip(idx);
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Buttons != MouseButtons.Primary)
            {
                return;
            }

            bool wasDragging = _isDragging;
            int srcIdx = _dragSourceIndex;
            int insIdx = _dragInsertIndex;
            int pressedIdx = _pressedIndex;
            int upIdx = HitTestRow(e.Location.Y);

            _leftButtonDown = false;
            _isDragging = false;
            _pressedIndex = -1;
            _dragSourceIndex = -1;
            _dragInsertIndex = -1;
            Cursor = Cursors.Default;
            Invalidate();

            if (wasDragging)
            {
                if (_dragEnabled && srcIdx >= 0 && srcIdx < _displayItems.Count && insIdx >= 0)
                {
                    if (insIdx != srcIdx && insIdx != srcIdx + 1)
                    {
                        if (ReorderRequested != null)
                        {
                            ReorderRequested(srcIdx, insIdx);
                        }
                    }
                }
                return;
            }

            if (pressedIdx >= 0 && pressedIdx == upIdx && pressedIdx < _displayItems.Count)
            {
                CommandItem item = _displayItems[pressedIdx];
                if (item != null && !item.IsSeparator && ItemClicked != null)
                {
                    ItemClicked(item);
                }
            }
        }

        protected override void OnMouseLeave(MouseEventArgs e)
        {
            base.OnMouseLeave(e);
            if (!_isDragging)
            {
                _hoverIndex = -1;
                _pressedIndex = -1;
                Invalidate();
            }
        }

        private void AutoScrollDuringDrag(float yInControl)
        {
            if (_hostScroll == null)
            {
                return;
            }
            int scrollY = _hostScroll.ScrollPosition.Y;
            int viewH = _hostScroll.ClientSize.Height;
            if (viewH <= 0)
            {
                return;
            }

            float relativeY = yInControl - scrollY;
            if (relativeY < 24f && scrollY > 0)
            {
                _hostScroll.ScrollPosition = new Point(0, Math.Max(0, scrollY - 12));
            }
            else if (relativeY > viewH - 24f && scrollY + viewH < _totalHeight)
            {
                _hostScroll.ScrollPosition = new Point(0, Math.Min((int)_totalHeight, scrollY + 12));
            }
        }

        private void UpdateTooltip(int idx)
        {
            if (idx < 0 || idx >= _displayItems.Count || _displayItems[idx] == null)
            {
                ToolTip = "";
                return;
            }

            CommandItem item = _displayItems[idx];
            if (item.IsSeparator)
            {
                ToolTip = "分隔线（右键可删除，按住可拖动位置）";
                return;
            }

            string tip = item.Name + "\n命令：" + item.Macro;
            if (!string.IsNullOrWhiteSpace(item.Alias))
            {
                tip += "\n别名：" + item.Alias.Trim();
            }
            if (!item.CancelPrevious)
            {
                tip += "\n（透明执行，不打断当前命令）";
            }
            ToolTip = tip;
        }

        private void ShowContextMenu(int idx, PointF location)
        {
            ContextMenu menu = new ContextMenu();

            if (idx >= 0 && idx < _displayItems.Count && _displayItems[idx] != null)
            {
                CommandItem target = _displayItems[idx];
                if (target.IsSeparator)
                {
                    ButtonMenuItem delSep = new ButtonMenuItem();
                    delSep.Text = "删除分隔线";
                    delSep.Click += delegate
                    {
                        if (DeleteRequested != null) DeleteRequested(target);
                    };
                    menu.Items.Add(delSep);
                }
                else
                {
                    ButtonMenuItem editItem = new ButtonMenuItem();
                    editItem.Text = "编辑...";
                    editItem.Click += delegate
                    {
                        if (EditRequested != null) EditRequested(target);
                    };
                    menu.Items.Add(editItem);

                    ButtonMenuItem dupItem = new ButtonMenuItem();
                    dupItem.Text = "复制一条";
                    dupItem.Click += delegate
                    {
                        if (DuplicateRequested != null) DuplicateRequested(target);
                    };
                    menu.Items.Add(dupItem);

                    // 标记颜色子菜单
                    ButtonMenuItem colorMenu = new ButtonMenuItem();
                    colorMenu.Text = "标记颜色";
                    for (int i = 0; i < ColorPalette.AccentOptions.Length; i++)
                    {
                        AccentOption opt = ColorPalette.AccentOptions[i];
                        string optKey = opt.Key;
                        CheckMenuItem cItem = new CheckMenuItem();
                        cItem.Text = opt.Label;
                        cItem.Checked = string.Equals(target.AccentColor, optKey, StringComparison.OrdinalIgnoreCase);
                        cItem.Click += delegate
                        {
                            if (AccentColorChanged != null) AccentColorChanged(target, optKey);
                        };
                        colorMenu.Items.Add(cItem);
                    }
                    menu.Items.Add(colorMenu);

                    menu.Items.Add(new SeparatorMenuItem());

                    ButtonMenuItem sepAbove = new ButtonMenuItem();
                    sepAbove.Text = "在上方插入分隔线";
                    sepAbove.Enabled = _dragEnabled;
                    sepAbove.Click += delegate
                    {
                        if (InsertSeparatorRequested != null) InsertSeparatorRequested(target, false);
                    };
                    menu.Items.Add(sepAbove);

                    ButtonMenuItem sepBelow = new ButtonMenuItem();
                    sepBelow.Text = "在下方插入分隔线";
                    sepBelow.Enabled = _dragEnabled;
                    sepBelow.Click += delegate
                    {
                        if (InsertSeparatorRequested != null) InsertSeparatorRequested(target, true);
                    };
                    menu.Items.Add(sepBelow);

                    menu.Items.Add(new SeparatorMenuItem());

                    ButtonMenuItem moveUp = new ButtonMenuItem();
                    moveUp.Text = "上移";
                    moveUp.Enabled = _dragEnabled && idx > 0;
                    moveUp.Click += delegate
                    {
                        if (MoveRelativeRequested != null) MoveRelativeRequested(target, -1);
                    };
                    menu.Items.Add(moveUp);

                    ButtonMenuItem moveDown = new ButtonMenuItem();
                    moveDown.Text = "下移";
                    moveDown.Enabled = _dragEnabled && idx < _displayItems.Count - 1;
                    moveDown.Click += delegate
                    {
                        if (MoveRelativeRequested != null) MoveRelativeRequested(target, 1);
                    };
                    menu.Items.Add(moveDown);

                    menu.Items.Add(new SeparatorMenuItem());

                    ButtonMenuItem delItem = new ButtonMenuItem();
                    delItem.Text = "删除";
                    delItem.Click += delegate
                    {
                        if (DeleteRequested != null) DeleteRequested(target);
                    };
                    menu.Items.Add(delItem);
                }
            }
            else
            {
                ButtonMenuItem addItem = new ButtonMenuItem();
                addItem.Text = "添加命令...";
                addItem.Click += delegate
                {
                    if (AddCommandRequested != null) AddCommandRequested();
                };
                menu.Items.Add(addItem);

                ButtonMenuItem addSep = new ButtonMenuItem();
                addSep.Text = "插入分隔线";
                addSep.Click += delegate
                {
                    if (AppendSeparatorRequested != null) AppendSeparatorRequested();
                };
                menu.Items.Add(addSep);
            }

            menu.Show(this, location);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_flashTimer != null)
                {
                    _flashTimer.Stop();
                    _flashTimer.Dispose();
                    _flashTimer = null;
                }
                if (_nameFont != null)
                {
                    _nameFont.Dispose();
                    _nameFont = null;
                }
                if (_aliasFont != null)
                {
                    _aliasFont.Dispose();
                    _aliasFont = null;
                }
            }
            base.Dispose(disposing);
        }
    }
}
