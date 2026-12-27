@echo off
setlocal EnableDelayedExpansion
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
set RES=/resource:assets\wheellab.ico,wheellab.ico /resource:assets\wheellab-off.ico,wheellab-off.ico
for %%f in (lang\*.lang) do set RES=!RES! /resource:lang\%%~nxf,lang.%%~nxf
"%CSC%" /nologo /codepage:65001 /target:winexe /platform:x64 /out:WheelLab.exe /win32icon:assets\wheellab.ico /win32manifest:assets\app.manifest %RES% /r:System.Windows.Forms.dll /r:System.Drawing.dll src\*.cs
if errorlevel 1 (pause & exit /b 1)
start "" WheelLab.exe
