using System;
using Rhino.PlugIns;
using Rhino.UI;
using RhinoQuickCmd.Services;
using RhinoQuickCmd.UI;

namespace RhinoQuickCmd
{
    /// <summary>
    /// 犀牛常用命令快捷面板插件入口（Windows &amp; macOS 跨平台版）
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
                if (ImeAutoSwitchService.IsSupportedPlatform)
                {
                    ImeAutoSwitchService.Instance.Start(cfg.AutoSwitchIme, cfg.SwitchChineseOnLeaveRhino);
                }
                RegisterQuickCmdPanel();
                return LoadReturnCode.Success;
            }
            catch (Exception ex)
            {
                errorMessage = "加载「常用命令」面板插件失败：" + ex.Message;
                return LoadReturnCode.ErrorShowDialog;
            }
        }

        private void RegisterQuickCmdPanel()
        {
            try
            {
                Panels.RegisterPanel(
                    this,
                    typeof(QuickCmdPanel),
                    "常用命令",
                    typeof(QuickCmdPlugIn).Assembly,
                    "RhinoQuickCmd.Resources.panel_icon.svg",
                    PanelType.System);
            }
            catch
            {
                Panels.RegisterPanel(this, typeof(QuickCmdPanel), "常用命令", (System.Drawing.Icon)null, PanelType.System);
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
    }
}
