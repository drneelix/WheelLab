@echo off
rem x64 Native Tools Command Prompt-bol futtasd
cd /d "%~dp0"
cl /nologo /EHsc /W3 ditest.cpp dinput8.lib dxguid.lib user32.lib
if errorlevel 1 (pause & exit /b 1)
ditest.exe
pause
