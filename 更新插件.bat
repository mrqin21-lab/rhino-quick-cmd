@echo off
setlocal
cd /d "%~dp0"
title 更新 RhinoQuickCmd 插件

if not exist "dist\RhinoQuickCmd.new.rhp" (
    if exist "dist\RhinoQuickCmd.rhp" (
        echo 未发现待更新文件（dist\RhinoQuickCmd.new.rhp），当前已是最新版本。
    ) else (
        echo 未找到插件文件 dist\RhinoQuickCmd.rhp 或 dist\RhinoQuickCmd.new.rhp，请检查目录。
    )
    pause
    exit /b 0
)

:retry
tasklist /FI "IMAGENAME eq Rhino.exe" 2>nul | find /I "Rhino.exe" >nul
if not errorlevel 1 (
    echo.
    echo 检测到 Rhino 8 正在运行，请先关闭所有 Rhino 窗口后按任意键继续...
    pause >nul
    goto retry
)

copy /y "dist\RhinoQuickCmd.new.rhp" "dist\RhinoQuickCmd.rhp" >nul
if errorlevel 1 (
    echo.
    echo 插件文件仍被占用，请确认 Rhino 已完全关闭后按任意键重试...
    pause >nul
    goto retry
)

del /f /q "dist\RhinoQuickCmd.new.rhp"
echo.
echo 更新成功！现在可以重新打开 Rhino 8 使用最新版本的 RhinoQuickCmd 插件。
echo.
for %%F in ("dist\RhinoQuickCmd.rhp") do echo 文件: %%~fF  大小: %%~zF 字节  时间: %%~tF
echo.
pause
exit /b 0
