@echo off
setlocal
cd /d "%~dp0"

rem Optional alternate output folder: publish.cmd publish-test
set "OUT=%~1"
if not defined OUT set "OUT=publish"
for %%I in ("%OUT%") do set "OUT=%%~fI"
set "WORKBENCH_EXE=%OUT%\SPlusWorkbench.exe"

rem The IDE and the separate F1 help host both run from this executable.
rem Do not force-close either process or delete a previously published build.
if exist "%WORKBENCH_EXE%" (
    powershell.exe -NoProfile -NonInteractive -Command "try { $f = [IO.File]::Open($env:WORKBENCH_EXE, 'Open', 'ReadWrite', 'None'); $f.Dispose(); exit 0 } catch { Write-Host $_.Exception.Message; exit 1 }"
    if errorlevel 1 (
        echo.
        echo Cannot replace "%WORKBENCH_EXE%".
        echo Close Tims S+ WorkBench and its Help window, then run publish.cmd again.
        echo If necessary, check Task Manager for a remaining SPlusWorkbench.exe process.
        echo Or publish to another folder: publish.cmd publish-test
        exit /b 1
    )
)

dotnet publish "SPlusWorkbench\SPlusWorkbench.csproj" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=None -p:DebugSymbols=false -o "%OUT%"
if errorlevel 1 (
    echo.
    echo Publish failed. If access to the output EXE was denied, close the running
    echo editor and Help host or choose another output folder.
    exit /b 1
)
echo.
echo Standalone EXE: %WORKBENCH_EXE%
