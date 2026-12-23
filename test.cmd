@echo off
rem Builds and runs the checks. They do not touch your cursor or settings.
cd /d "%~dp0src"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist ..\test-output mkdir ..\test-output
"%CSC%" /nologo /unsafe /optimize /codepage:65001 /nowarn:0649,0675 /main:Tests /out:..\test-output\tests.exe /r:System.Drawing.dll /r:System.Windows.Forms.dll Core.cs Look.cs App.cs Window.cs Tests.cs && ..\test-output\tests.exe ..\test-output
