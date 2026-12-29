# RhinoQuickCmd — 犀牛 8 常用命令快捷面板

[![Build & Release](https://github.com/mrqin21-lab/rhino-quick-cmd/actions/workflows/release.yml/badge.svg)](https://github.com/mrqin21-lab/rhino-quick-cmd/actions/workflows/release.yml)

专为“**记不住 Rhino 英文命令、想点一下就用**”打造的 **Rhino 8 原生可停靠中文命令面板插件**，支持 **Windows & macOS（Apple Silicon M 系列 / Intel）双平台**，零第三方依赖。

## 支持平台

| 平台 | Rhino 版本 | 状态 |
| :--- | :--- | :--- |
| **Windows** | Rhino 8 (`net7.0`) | ✅ 完整支持（含中英文输入法自动切换） |
| **macOS (M1/M2/M3/M4 & Intel)** | Rhino 8 (`net7.0`) | ✅ 面板、拖拽、去重、别名同步、搜索完整支持（输入法自动切换仅支持 Windows） |

## 核心特性

- **单列极简中文面板 + 自适应深浅色主题**：原生 `IPanel` 停靠面板，自动适配浅色/深色主题与系统字体（Windows `Microsoft YaHei UI` / macOS `PingFang SC`）；右侧淡色徽章显示命令别名。
- **防误触拖拽排序 & 轻量视觉区分**：单击执行、拖动超过 6px 排序；支持**极细分隔线 + 左侧 3px 柔和色条**（6 色可选）；右键菜单支持编辑、复制、标色、插分隔线、上下移与删除。
- **智能去重提醒 & 一键扫描去重**：自动忽略大小写、`!`、`_` 并**穿透别名**识别真实命令；重复时黄条提醒并支持一键定位高亮；齿轮菜单内置「检查重复命令」。
- **专为“记不住命令”设计的小帮手**：内置「抓取刚用」和「查找命令」（中英文模糊搜索 Rhino 全部内置命令），支持命令别名安全双向同步与一键导入。
- **中英文输入法自动切换（Windows）**：进 Rhino 主窗口自动切纯英文键盘（`0x0409`）；弹出保存/另存为/导出/打开/导入等文件弹窗、搜索框/中文窗口以及离开 Rhino 时自动切回中文（兼容微信输入法、搜狗、微软拼音）。

## 安装方法（Win & Mac 通用）

1. 前往 [Releases](https://github.com/mrqin21-lab/rhino-quick-cmd/releases) 下载最新的安装包：
   - **推荐（Win + Mac 通用）**：**`rhinoquickcmd-1.1.0-rh8_0-any.yak`**（Rhino 官方跨平台包）
   - **备用单文件**：**`RhinoQuickCmd.rhp`**（`net7.0`）
2. **直接把文件拖进 Rhino 8 窗口**完成安装（Mac 用户若提示未签名/需要重启 Rhino，重启 Rhino 8 即可生效）。
3. 在 Rhino 命令行输入 **`QuickCmd`** 或 **`常用命令`** 回车，即可打开面板并拖动停靠到侧边。

> 首次打开会自动预置一套去重精校后的 81 条常用命令清单 + 5 条分隔线，**不会改动你原有的 Rhino 别名表**。

## 配置文件与备份

- **Windows**：`%APPDATA%\RhinoQuickCmd\commands.json`
- **macOS**：`~/.config/RhinoQuickCmd/commands.json`（或点击齿轮菜单 `⚙ → 打开配置文件夹` 一键直达）
- 支持导出配置备份、导入配置文件、调整显示密度（紧凑/标准/宽松）和恢复默认清单。

## 从源码编译

```bash
# 任意安装了 .NET 8 SDK 的 Windows / macOS / Linux 机器均可编译
dotnet build RhinoQuickCmd.csproj -c Release
```

Windows 无 Visual Studio / .NET SDK 时，也可直接运行 `powershell -ExecutionPolicy Bypass -File .\build.ps1` 使用系统自带 `csc.exe` 编译。

## 联动推荐

- [**rhino-board-tools（板材拆块与放平排版工具箱 · Win & Mac 双平台）**](https://github.com/mrqin21-lab/rhino-board-tools)

## 开源协议

本项目采用 [MIT License](LICENSE) 开源。
