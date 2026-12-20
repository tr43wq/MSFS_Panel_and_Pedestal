@echo off
rem Builds MSFS_PAP.exe (x64 WinForms, .NET Framework 4) from MSFS_PAP.cs into ..\dist\MSFS_PAP as a single file:
rem the SimConnect libraries (lib\) and the icon (MSFS_PAP.ico) are embedded in it, and copies of the libraries left
rem there by older builds are removed.
rem Close MSFS_PAP first. "build.cmd <folder>" builds into another folder.
setlocal EnableDelayedExpansion
set "SRC=%~dp0"
set "OUT=%~1"
if "%OUT%"=="" set "OUT=%SRC%..\dist\MSFS_PAP"
if not exist "%OUT%" mkdir "%OUT%" || exit /b 1
set "RES="
for %%f in ("%SRC%lib\*.dll") do (
  set RES=!RES! "/resource:%%~ff,lib.%%~nxf"
  if exist "%OUT%\%%~nxf" del /q "%OUT%\%%~nxf" 2>nul
  if exist "%OUT%\%%~nxf" (echo cannot remove %%~nxf: is MSFS_PAP running? & exit /b 1)
)
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /optimize+ /platform:x64 /target:winexe ^
  "/out:%OUT%\MSFS_PAP.exe" "/reference:%SRC%lib\Microsoft.FlightSimulator.SimConnect.dll" !RES! ^
  "/win32icon:%SRC%MSFS_PAP.ico" "/resource:%SRC%MSFS_PAP.ico,MSFS_PAP.ico" ^
  /reference:System.Core.dll /reference:System.Windows.Forms.dll /reference:System.Drawing.dll "%SRC%MSFS_PAP.cs" ^
  || (echo compile failed & exit /b 1)
echo built %OUT%\MSFS_PAP.exe
