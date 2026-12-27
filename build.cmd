@echo off
rem Builds GammaNut.exe with the C# compiler that is part of Windows. Nothing to install.
setlocal
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" (
  echo The .NET Framework compiler was not found at %CSC%
  exit /b 1
)
"%CSC%" /nologo /target:winexe /platform:x64 /optimize+ /out:GammaNut.exe ^
  /win32icon:assets\GammaNut.ico /win32manifest:assets\app.manifest /resource:assets\GammaNut.ico,GammaNut.ico ^
  /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /recurse:src\*.cs
if errorlevel 1 exit /b 1
echo Built %CD%\GammaNut.exe
