@echo off
setlocal
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo Windows .NET Framework C# compiler was not found.
  exit /b 1
)
"%CSC%" /nologo /target:winexe /platform:anycpu /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Web.Extensions.dll /reference:"%~dp0NAudio.dll" /out:"%~dp0OrthodoxRadioCast.exe" "%~dp0OrthodoxRadioCast.Audio.cs" "%~dp0OrthodoxRadioCast.App.cs"
if errorlevel 1 exit /b 1
echo Orthodox Radio Cast built successfully.
endlocal
