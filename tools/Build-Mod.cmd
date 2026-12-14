@echo off
setlocal DisableDelayedExpansion

for %%I in ("%~dp0..") do set "PROJECT_ROOT=%%~fI"
set "LOG_DIR=%PROJECT_ROOT%\log"
set "BUILD_LOG=%LOG_DIR%\build.log"

if not exist "%LOG_DIR%\" mkdir "%LOG_DIR%"
if not exist "%LOG_DIR%\" exit /b 1

dotnet build "%PROJECT_ROOT%\SilkSongTextModder.csproj" -c Release > "%BUILD_LOG%" 2>&1
set "BUILD_STATUS=%errorlevel%"
type "%BUILD_LOG%"
exit /b %BUILD_STATUS%
