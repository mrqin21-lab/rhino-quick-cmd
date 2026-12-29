using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using Rhino.PlugIns;
using Rhino.UI;
using RhinoQuickCmd.Services;
using RhinoQuickCmd.UI;

namespace RhinoQuickCmd
{
    /// <summary>
    /// 犀牛常用命令快捷面板插件入口
    /// </summary>
    public class QuickCmdPlugIn : PlugIn
    {
        public static QuickCmdPlugIn Instance { get; private set; }

        public QuickCmdPlugIn()
        {
            Instance = this;
        }

        public override PlugInLoadTime LoadTime
        {
            get { return PlugInLoadTime.AtStartup; }
        }

        protected override LoadReturnCode OnLoad(ref string errorMessage)
        {
            try
            {
                RecentCommandTracker.Instance.Start();
                RhinoQuickCmd.Models.QuickCmdConfig cfg = ConfigStorage.Load();
                ImeAutoSwitchService.Instance.Start(cfg.AutoSwitchIme, cfg.SwitchChineseOnLeaveRhino);
                System.Drawing.Icon panelIcon = CreatePanelIcon();
                Panels.RegisterPanel(this, typeof(QuickCmdPanel), "常用命令", panelIcon, PanelType.System);
                return LoadReturnCode.Success;
            }
            catch (Exception ex)
            {
                errorMessage = "加载「常用命令」面板插件失败：" + ex.Message;
                return LoadReturnCode.ErrorShowDialog;
            }
        }

        protected override void OnShutdown()
        {
            try
            {
                ImeAutoSwitchService.Instance.Stop();
                RecentCommandTracker.Instance.Stop();
            }
            catch
            {
            }
            base.OnShutdown();
        }

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool DestroyIcon(IntPtr handle);

        private static System.Drawing.Icon CreatePanelIcon()
        {
            try
            {
                using (Bitmap bmp = new Bitmap(32, 32))
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);

                    // 简洁蓝色圆角背景块 + 三条白色命令列表横线
                    using (SolidBrush bgBrush = new SolidBrush(Color.FromArgb(62, 132, 224)))
                    using (GraphicsPath path = CreateRoundedRect(2, 2, 28, 28, 6))
                    {
                        g.FillPath(bgBrush, path);
                    }

                    using (SolidBrush whiteBrush = new SolidBrush(Color.White))
                    {
                        g.FillRectangle(whiteBrush, 8, 9, 16, 3);
                        g.FillRectangle(whiteBrush, 8, 15, 13, 3);
                        g.FillRectangle(whiteBrush, 8, 21, 16, 3);
                    }

                    IntPtr hIcon = bmp.GetHicon();
                    try
                    {
                        using (System.Drawing.Icon temp = System.Drawing.Icon.FromHandle(hIcon))
                        {
                            return (System.Drawing.Icon)temp.Clone();
                        }
                    }
                    finally
                    {
                        DestroyIcon(hIcon);
                    }
                }
            }
            catch
            {
                return null;
            }
        }

        private static GraphicsPath CreateRoundedRect(int x, int y, int width, int height, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            int d = radius * 2;
            path.AddArc(x, y, d, d, 180, 90);
            path.AddArc(x + width - d, y, d, d, 270, 90);
            path.AddArc(x + width - d, y + height - d, d, d, 0, 90);
            path.AddArc(x, y + height - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
