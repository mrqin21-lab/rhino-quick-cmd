using System;
using Rhino;
using Rhino.Commands;
using Rhino.UI;
using RhinoQuickCmd.UI;

namespace RhinoQuickCmd
{
    /// <summary>
    /// 呼出或激活「常用命令」停靠面板的 Rhino 命令
    /// </summary>
    public class QuickCmdCommand : Command
    {
        public static QuickCmdCommand Instance { get; private set; }

        public QuickCmdCommand()
        {
            Instance = this;
        }

        public override string EnglishName
        {
            get { return "QuickCmd"; }
        }

        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            return OpenQuickCmdPanel();
        }

        internal static Result OpenQuickCmdPanel()
        {
            Guid panelId = QuickCmdPanel.PanelId;
            if (Panels.IsPanelVisible(panelId))
            {
                Panels.OpenPanel(panelId, true);
                RhinoApp.WriteLine("「常用命令」面板已打开并激活。");
            }
            else
            {
                Panels.OpenPanel(panelId, true);
                RhinoApp.WriteLine("已打开「常用命令」面板，可将面板拖动停靠到左侧或右侧边栏。");
            }
            return Result.Success;
        }
    }

    /// <summary>
    /// 中文命令入口：在中文版 Rhino 中直接输入「常用命令」呼出面板
    /// </summary>
    public class QuickCmdCnCommand : Command
    {
        public static QuickCmdCnCommand Instance { get; private set; }

        public QuickCmdCnCommand()
        {
            Instance = this;
        }

        public override string EnglishName
        {
            get { return "QuickCmdCN"; }
        }

        public override string LocalName
        {
            get { return "常用命令"; }
        }

        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            return QuickCmdCommand.OpenQuickCmdPanel();
        }
    }
}
