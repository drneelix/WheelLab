@echo off
rem "x64 Native Tools Command Prompt for VS 2022" ablakbol futtasd
cd /d "%~dp0driver"
msbuild wmffvhid.vcxproj /p:Configuration=Release /p:Platform=x64
pause
