@echo off
rem Bygger SparOmeter.exe med den C#-compiler der allerede findes i Windows (.NET Framework 4.x)
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist "%CSC%" (
  echo Kunne ikke finde csc.exe - er .NET Framework 4 installeret?
  pause
  exit /b 1
)
cd /d "%~dp0"
"%CSC%" /nologo /codepage:65001 /target:winexe /optimize+ /out:SparOmeter.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.IO.Compression.dll src\Meter.cs src\MainForm.cs src\XlsxWriter.cs
if errorlevel 1 (
  echo.
  echo Bygning mislykkedes.
  pause
  exit /b 1
)
echo.
echo Faerdig: SparOmeter.exe er bygget.
pause
