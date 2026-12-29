@echo off
cd /d "%~dp0"
dotnet publish Tracker\HorseTracker.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish\Tracker || goto fail
start "" /wait "publish\Tracker\HorseTracker.exe" --test
if errorlevel 1 goto fail
explorer "%CD%\publish\Tracker"
exit /b 0
:fail
echo Build or self-test failed. Check the messages above.
pause
exit /b 1
