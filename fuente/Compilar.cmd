@echo off
setlocal
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" (
 echo Se requiere Windows x64 con .NET Framework 4.8 y su compilador de C#.
 exit /b 1
)
"%CSC%" /nologo /target:winexe /codepage:65001 /platform:x64 /optimize+ /win32icon:Elsebasbro.ico /r:System.dll /r:System.Core.dll /r:System.Security.dll /r:System.Xml.dll /r:System.Drawing.dll /r:System.Runtime.Serialization.dll /r:System.Windows.Forms.dll /out:Elsebasbro-Network-1.0-Windows-x64.exe Actions.cs Core.cs Network.cs Pages.cs Picker.cs Program.cs Transfer.cs View.cs Windows.cs
if errorlevel 1 exit /b 1
echo Ejecutable creado.
endlocal
