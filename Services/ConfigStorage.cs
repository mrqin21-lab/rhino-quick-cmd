using System;
using System.IO;
using System.Text;
using RhinoQuickCmd.Models;
using RhinoQuickCmd.Utils;

namespace RhinoQuickCmd.Services
{
    /// <summary>
    /// JSON 配置文件读写、原子保存、导入导出与默认清单生成
    /// </summary>
    public static class ConfigStorage
    {
        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

        public static string GetConfigDirectory()
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            return Path.Combine(appData, "RhinoQuickCmd");
        }

        public static string GetConfigFilePath()
        {
            return Path.Combine(GetConfigDirectory(), "commands.json");
        }

        public static QuickCmdConfig Load()
        {
            string path = GetConfigFilePath();
            if (!File.Exists(path))
            {
                QuickCmdConfig def = CreateDefaultConfig();
                Save(def);
                return def;
            }

            try
            {
                string json = File.ReadAllText(path, Utf8NoBom);
                QuickCmdConfig cfg = SimpleJson.DeserializeConfig(json);
                if (cfg == null)
                {
                    throw new InvalidOperationException("配置解析结果为空");
                }
                if (cfg.Items == null)
                {
                    cfg.Items = new System.Collections.Generic.List<CommandItem>();
                }
                return cfg;
            }
            catch
            {
                // 若配置文件损坏，自动备份损坏文件后重建默认配置
                try
                {
                    string backupPath = Path.Combine(
                        GetConfigDirectory(),
                        "commands.broken." + DateTime.Now.ToString("yyyyMMddHHmmss") + ".json");
                    File.Copy(path, backupPath, true);
                }
                catch
                {
                }
                QuickCmdConfig def = CreateDefaultConfig();
                Save(def);
                return def;
            }
        }

        public static void Save(QuickCmdConfig config)
        {
            string dir = GetConfigDirectory();
            if (!Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            string path = GetConfigFilePath();
            WriteAtomic(path, SimpleJson.SerializeConfig(config));
        }

        public static void ExportToFile(QuickCmdConfig config, string path)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            WriteAtomic(path, SimpleJson.SerializeConfig(config));
        }

        public static QuickCmdConfig ImportFromFile(string path)
        {
            string json = File.ReadAllText(path, Utf8NoBom);
            return SimpleJson.DeserializeConfig(json);
        }

        private static void WriteAtomic(string targetPath, string content)
        {
            string tempPath = targetPath + ".tmp";
            File.WriteAllText(tempPath, content, Utf8NoBom);
            if (File.Exists(targetPath))
            {
                try
                {
                    File.Replace(tempPath, targetPath, null, true);
                }
                catch
                {
                    File.Copy(tempPath, targetPath, true);
                    File.Delete(tempPath);
                }
            }
            else
            {
                File.Move(tempPath, targetPath);
            }
        }

        /// <summary>
        /// 创建用户整理并去重精校后的 81 条默认命令 + 5 条极细分隔线
        /// </summary>
        public static QuickCmdConfig CreateDefaultConfig()
        {
            QuickCmdConfig cfg = new QuickCmdConfig();
            cfg.Version = 1;
            cfg.Density = "Normal";
            cfg.ShowSearchBox = true;
            cfg.ShowAliasBadge = true;

            // 1. 曲线组（淡蓝） - 15 条
            cfg.Items.Add(CommandItem.CreateCommand("画直线", "! _Polyline", "ZX", "Blue", true));
            cfg.Items.Add(CommandItem.CreateCommand("单段直线(半径线)", "! _Line", "", "Blue", true));
            cfg.Items.Add(CommandItem.CreateCommand("曲线", "! _Curve", "SX", "Blue", true));
            cfg.Items.Add(CommandItem.CreateCommand("曲面上绘制曲线", "! _InterpCrvOnSrf", "SXXX", "Blue", true));
            cfg.Items.Add(CommandItem.CreateCommand("圆角矩形", "! _Rectangle _Rounded _Pause _Pause _Corner=_Arc _Pause", "OI", "Blue", true));
            cfg.Items.Add(CommandItem.CreateCommand("倒角", "! _FilletSrf", "F", "Blue", true));
            cfg.Items.Add(CommandItem.CreateCommand("混接曲线", "! _BlendCrv", "DH", "Blue", true));
            cfg.Items.Add(CommandItem.CreateCommand("偏移曲线", "! _Offset", "DP", "Blue", true));
            cfg.Items.Add(CommandItem.CreateCommand("延长曲线", "! _Extend _Enter _Type=_Smooth", "DY", "Blue", true));
            cfg.Items.Add(CommandItem.CreateCommand("重建曲线", "! _Rebuild", "CJ", "Blue", true));
            cfg.Items.Add(CommandItem.CreateCommand("闭合曲线", "! _CloseCrv", "", "Blue", true));
            cfg.Items.Add(CommandItem.CreateCommand("投影到面", "! _Project", "VB", "Blue", true));
            cfg.Items.Add(CommandItem.CreateCommand("复制边缘", "! _DupEdge", "CV", "Blue", true));
            cfg.Items.Add(CommandItem.CreateCommand("复制边界(网格/曲面)", "! _DupBorder", "", "Blue", true));
            cfg.Items.Add(CommandItem.CreateCommand("抽离结构线", "! _ExtractIsocurve", "VC", "Blue", true));

            cfg.Items.Add(CommandItem.CreateSeparator());

            // 2. 曲面实体组（淡绿） - 18 条
            cfg.Items.Add(CommandItem.CreateCommand("矩形平面", "! _Plane", "JXPM", "Green", true));
            cfg.Items.Add(CommandItem.CreateCommand("平面曲面(平面封面)", "! _PlanarSrf", "A", "Green", true));
            cfg.Items.Add(CommandItem.CreateCommand("曲面封面(边缘成面)", "! _EdgeSrf", "AAAA", "Green", true));
            cfg.Items.Add(CommandItem.CreateCommand("嵌面", "! _Patch", "AAA", "Green", true));
            cfg.Items.Add(CommandItem.CreateCommand("补面(xNURBS)", "xNURBS", "XN", "Green", true));
            cfg.Items.Add(CommandItem.CreateCommand("放样", "! _Loft", "I", "Green", true));
            cfg.Items.Add(CommandItem.CreateCommand("单轨扫掠", "! _Sweep1", "H", "Green", true));
            cfg.Items.Add(CommandItem.CreateCommand("双轨扫掠(轨道截面)", "! _Sweep2", "HH", "Green", true));
            cfg.Items.Add(CommandItem.CreateCommand("旋转成形", "! _Revolve", "W", "Green", true));
            cfg.Items.Add(CommandItem.CreateCommand("挤出曲线(实体)", "! _ExtrudeCrv _Pause _Solid=_Yes", "HJ", "Green", true));
            cfg.Items.Add(CommandItem.CreateCommand("挤出曲线(开放面)", "! _ExtrudeCrv", "JC", "Green", true));
            cfg.Items.Add(CommandItem.CreateCommand("挤出曲面", "! _ExtrudeSrf", "HJJ", "Green", true));
            cfg.Items.Add(CommandItem.CreateCommand("加板厚(偏移曲面)", "! _OffsetSrf", "JH", "Green", true));
            cfg.Items.Add(CommandItem.CreateCommand("加盖", "! _Cap", "JG", "Green", true));
            cfg.Items.Add(CommandItem.CreateCommand("球体", "! _Sphere", "BQ", "Green", true));
            cfg.Items.Add(CommandItem.CreateCommand("边缘圆角", "! _FilletEdge", "U", "Green", true));
            cfg.Items.Add(CommandItem.CreateCommand("抽离曲面(保留外表面)", "! _ExtractSrf", "GJ", "Green", true));
            cfg.Items.Add(CommandItem.CreateCommand("灰度图", "! _Heightfield", "HDT", "Green", true));

            cfg.Items.Add(CommandItem.CreateSeparator());

            // 3. 修剪分割与网格组（淡橙） - 10 条
            cfg.Items.Add(CommandItem.CreateCommand("修剪", "! _Trim", "Y", "Orange", true));
            cfg.Items.Add(CommandItem.CreateCommand("分割", "! _Split", "FG", "Orange", true));
            cfg.Items.Add(CommandItem.CreateCommand("切割平面(剖切面)", "! _CutPlane", "QGPM", "Orange", true));
            cfg.Items.Add(CommandItem.CreateCommand("布尔运算分割", "! _BooleanSplit", "LLL", "Orange", true));
            cfg.Items.Add(CommandItem.CreateCommand("组合", "! _Join", "R", "Orange", true));
            cfg.Items.Add(CommandItem.CreateCommand("实体转网格", "! _Mesh", "", "Orange", true));
            cfg.Items.Add(CommandItem.CreateCommand("网格分割", "! _MeshSplit", "WGFG", "Orange", true));
            cfg.Items.Add(CommandItem.CreateCommand("网格裁切", "! _MeshTrim", "", "Orange", true));
            cfg.Items.Add(CommandItem.CreateCommand("翻转法线", "! _Flip", "DS", "Orange", true));
            cfg.Items.Add(CommandItem.CreateCommand("方向检查与翻转", "! _Dir", "SD", "Orange", true));

            cfg.Items.Add(CommandItem.CreateSeparator());

            // 4. 变换定位流动组（淡青） - 12 条
            cfg.Items.Add(CommandItem.CreateCommand("移动", "! _Move", "ZZ", "Teal", true));
            cfg.Items.Add(CommandItem.CreateCommand("平面旋转", "! _Rotate", "XZ", "Teal", true));
            cfg.Items.Add(CommandItem.CreateCommand("镜像", "! _Mirror", "DC", "Teal", true));
            cfg.Items.Add(CommandItem.CreateCommand("X轴镜像", "_Mirror _pause _X", "DV", "Teal", true));
            cfg.Items.Add(CommandItem.CreateCommand("等比例缩放", "! _Scale", "DFFF", "Teal", true));
            cfg.Items.Add(CommandItem.CreateCommand("定位(对齐)", "! _Orient", "DQ", "Teal", true));
            cfg.Items.Add(CommandItem.CreateCommand("三点定位", "! _Orient3Pt", "FD", "Teal", true));
            cfg.Items.Add(CommandItem.CreateCommand("路径阵列", "! _ArrayCrv", "ZL", "Teal", true));
            cfg.Items.Add(CommandItem.CreateCommand("环形阵列", "! _ArrayPolar", "AR", "Teal", true));
            cfg.Items.Add(CommandItem.CreateCommand("沿曲线流动", "! _Flow", "LDD", "Teal", true));
            cfg.Items.Add(CommandItem.CreateCommand("沿曲面流动", "! _FlowAlongSrf", "LD", "Teal", true));
            cfg.Items.Add(CommandItem.CreateCommand("笼子编辑", "! _CageEdit", "BX", "Teal", true));

            cfg.Items.Add(CommandItem.CreateSeparator());

            // 5. 选择显示测量组（无色） - 20 条
            cfg.Items.Add(CommandItem.CreateCommand("全部曲线(选中线)", "'_SelCrv", "SW", "None", false));
            cfg.Items.Add(CommandItem.CreateCommand("全选所有物件", "'_SelAll", "", "None", false));
            cfg.Items.Add(CommandItem.CreateCommand("选择文字", "'_SelText", "", "None", false));
            cfg.Items.Add(CommandItem.CreateCommand("选择所有注解点", "'_SelDot", "", "None", false));
            cfg.Items.Add(CommandItem.CreateCommand("全选标注", "'_SelDim", "", "None", false));
            cfg.Items.Add(CommandItem.CreateCommand("群组", "! _Group", "RR", "None", true));
            cfg.Items.Add(CommandItem.CreateCommand("解组(炸开群组)", "! _Ungroup", "EE", "None", true));
            cfg.Items.Add(CommandItem.CreateCommand("锁定", "! _Lock", "LK", "None", true));
            cfg.Items.Add(CommandItem.CreateCommand("解锁", "! _Unlock", "KL", "None", true));
            cfg.Items.Add(CommandItem.CreateCommand("隐藏", "! _Hide", "G", "None", true));
            cfg.Items.Add(CommandItem.CreateCommand("显示", "! _Show", "GG", "None", true));
            cfg.Items.Add(CommandItem.CreateCommand("显示全部模型", "'_Zoom _Extents", "ZE", "None", false));
            cfg.Items.Add(CommandItem.CreateCommand("边界框", "! _BoundingBox", "BOO", "None", true));
            cfg.Items.Add(CommandItem.CreateCommand("显示裸露边缘", "_ShowEdges", "BY", "None", true));
            cfg.Items.Add(CommandItem.CreateCommand("长度", "! _Length", "", "None", true));
            cfg.Items.Add(CommandItem.CreateCommand("面积", "! _Area", "MJ", "None", true));
            cfg.Items.Add(CommandItem.CreateCommand("测距离", "! _Distance", "CL", "None", true));
            cfg.Items.Add(CommandItem.CreateCommand("尺寸标注", "! _Dim", "MK", "None", true));
            cfg.Items.Add(CommandItem.CreateCommand("对齐尺寸标注", "! _DimAligned", "MKK", "None", true));
            cfg.Items.Add(CommandItem.CreateCommand("注解点", "! _Dot", "AD", "None", true));

            cfg.Items.Add(CommandItem.CreateSeparator());

            // 6. 脚本插件组（淡紫） - 6 条
            cfg.Items.Add(CommandItem.CreateCommand("放平排版(BoardTools)", "! _BT_FlattenManual", "FP", "Purple", true));
            cfg.Items.Add(CommandItem.CreateCommand("立体厚度编号(BoardTools)", "! _BT_SolidNumber", "BH", "Purple", true));
            cfg.Items.Add(CommandItem.CreateCommand("电池组(Grasshopper)", "! _Grasshopper", "dcz", "Purple", true));
            cfg.Items.Add(CommandItem.CreateCommand("AI插件(reer)", "reer", "", "Purple", true));
            cfg.Items.Add(CommandItem.CreateCommand("脚本编辑器", "! _EditPythonScript", "", "Purple", true));
            cfg.Items.Add(CommandItem.CreateCommand("运行脚本", "! _RunPythonScript", "", "Purple", true));

            return cfg;
        }
    }
}
