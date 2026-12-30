@echo off
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
"%CSC%" /nologo /codepage:65001 /target:winexe /out:JPG_ke_PDF.exe /win32icon:assets\app.ico /resource:assets\logo.png,logo.png /r:System.Windows.Forms.dll /r:System.Drawing.dll src\JPG_ke_PDF.cs
pause
