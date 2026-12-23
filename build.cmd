@echo off
rem Builds Tiltail.exe. Needs only Windows: the compiler comes with .NET Framework 4.
cd /d "%~dp0src"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
"%CSC%" /nologo /unsafe /optimize /codepage:65001 /nowarn:0649,0675 /target:winexe /main:Program /win32icon:Tiltail.ico /out:..\Tiltail.exe /r:System.Drawing.dll /r:System.Windows.Forms.dll Core.cs Look.cs App.cs Window.cs
