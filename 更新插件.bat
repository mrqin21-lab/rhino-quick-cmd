@echo off
chcp 65001 >nul
setlocal
set "DIST=%~dp0dist"
set "NEW_RHP=%DIST%\RhinoQuickCmd.new.rhp"
set "TARGET_RHP=%DIST%\RhinoQuickCmd.rhp"

echo ========================================
echo    RhinoQuickCmd 常用命令插件 一键更新
echo ========================================
echo.

if not exist "%NEW_RHP%" (
    echo [提示] 未发现待更新文件 RhinoQuickCmd.new.rhp，当前插件已是最新版本！
    pause
    exit /b 0
)

:retry
copy /y "%NEW_RHP%" "%TARGET_RHP%" >nul 2>&1
if errorlevel 1 (
    echo [等待] 检测到 Rhino 8 正在运行，插件文件被占用。
    echo 请先保存模型并关闭 Rhino 8，然后按任意键继续覆盖更新...
    pause >nul
    goto retry
)

del /f /q "%NEW_RHP%" >nul 2>&1
echo.
echo [成功] 插件已更新完成！
echo 直接重新打开 Rhino 8 即可生效，无需重新拖动安装，原有命令配置全部保留。
echo.
pause
exit /b 0
