@echo off
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
"%CSC%" /nologo /codepage:65001 /target:winexe /platform:x64 /out:WheelLab.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll WheelLab.cs
if errorlevel 1 (pause & exit /b 1)
start "" WheelLab.exe
