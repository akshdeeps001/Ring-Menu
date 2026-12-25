@echo off
rem Builds RingMenu.exe with the C# compiler that ships with Windows. Quit Ring Menu first, or name another file to build: build.cmd test\RingMenu.exe
cd /d "%~dp0"
set FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
set WM=%WINDIR%\System32\WinMetadata
set OUT=%~1
if "%OUT%"=="" set OUT=RingMenu.exe
"%FW%\csc.exe" /nologo /target:winexe /optimize+ /out:"%OUT%" /win32icon:src\app.ico /win32manifest:src\app.manifest ^
 /resource:src\Editor.xaml,Editor.xaml /resource:src\Notice.xaml,Notice.xaml /resource:src\app.ico,app.ico /lib:"%FW%","%FW%\WPF" ^
 /r:PresentationCore.dll /r:PresentationFramework.dll /r:WindowsBase.dll /r:System.Xaml.dll /r:UIAutomationTypes.dll ^
 /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Runtime.Serialization.dll /r:System.Xml.dll /r:System.Core.dll /r:Microsoft.CSharp.dll ^
 /r:System.IO.Compression.dll /r:System.Runtime.dll /r:System.Runtime.InteropServices.WindowsRuntime.dll ^
 /r:"%WM%\Windows.Foundation.winmd" /r:"%WM%\Windows.Media.winmd" /r:"%WM%\Windows.Storage.winmd" ^
 src\*.cs
if errorlevel 1 (echo Build failed.& exit /b 1)
echo Built %OUT%
