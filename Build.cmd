@echo off
cd /d "%~dp0"
dotnet --list-sdks || goto fail
dotnet publish Desktop\HorseTiming.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish || goto fail
start "" /wait "publish\HorseTiming.exe" --test
if errorlevel 1 goto fail
echo Tests passed. Opening publish folder.
explorer "%CD%\publish"
exit /b 0
:fail
echo Build or self-test failed. Check the messages above and install the .NET 8 SDK for Windows x64.
pause
exit /b 1
