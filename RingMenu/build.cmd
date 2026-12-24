@echo off
rem Builds RingMenu.exe with the C# compiler that ships with Windows. Quit Ring Menu first.
cd /d "%~dp0"
set FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
"%FW%\csc.exe" /nologo /target:winexe /optimize+ /out:RingMenu.exe /win32icon:src\app.ico /win32manifest:src\app.manifest ^
 /resource:src\Editor.xaml,Editor.xaml /resource:src\app.ico,app.ico /lib:"%FW%","%FW%\WPF" ^
 /r:PresentationCore.dll /r:PresentationFramework.dll /r:WindowsBase.dll /r:System.Xaml.dll /r:UIAutomationTypes.dll ^
 /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Runtime.Serialization.dll /r:System.Xml.dll /r:System.Core.dll /r:Microsoft.CSharp.dll ^
 src\*.cs
if errorlevel 1 (echo Build failed.& exit /b 1)
echo Built RingMenu.exe
