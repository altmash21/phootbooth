@echo off
echo ========================================================
echo       Building PhotoBooth Pro (WPF x86 Standalone)
echo ========================================================
taskkill /f /im PhotoBoothPro.exe >nul 2>&1
"C:\Windows\Microsoft.NET\Framework\v4.0.30319\MSBuild.exe" "%~dp0PhotoBoothPro.csproj" /t:Rebuild /p:Configuration=Release /v:minimal
if %errorlevel% neq 0 (
    echo [ERROR] Build failed!
    pause
    exit /b %errorlevel%
)
copy /y "%~dp0Libs\EDSDK.dll" "%~dp0bin\Release\" >nul
copy /y "%~dp0Libs\EdsImage.dll" "%~dp0bin\Release\" >nul
xcopy /e /i /y "%~dp0Overlays" "%~dp0bin\Release\Overlays" >nul
echo [SUCCESS] PhotoBooth Pro built successfully!
echo Binary located at: %~dp0bin\Release\PhotoBoothPro.exe
pause
