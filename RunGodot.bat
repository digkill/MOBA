@echo off
REM Launches Godot with 64-bit .NET first on PATH.
REM If you open Godot.exe directly, Windows may pick 32-bit dotnet (x86) and Godot will not find the SDK.
setlocal
set "DOTNET_ROOT=C:\Program Files\dotnet"
set "PATH=C:\Program Files\dotnet;%PATH%"

REM Prefer environment variable; otherwise edit the path below once.
if defined GODOT4 (
  set "GODOT_EXE=%GODOT4%"
) else (
  set "GODOT_EXE=D:\Godot_v4.6.2-stable_mono_win64\Godot_v4.6.2-stable_mono_win64.exe"
)

if not exist "%GODOT_EXE%" (
  echo Set GODOT4 to your Godot 4.x mono executable, or edit GODOT_EXE inside RunGodot.bat
  pause
  exit /b 1
)

start "" "%GODOT_EXE%" --path "%~dp0."
