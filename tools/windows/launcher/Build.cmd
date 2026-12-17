@echo off
setlocal
cd /d "%~dp0" || exit /b 1
set "FX=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%FX%\csc.exe" goto failed
for %%R in (PresentationCore PresentationFramework WindowsBase System.Xaml System.IO.Compression System.IO.Compression.FileSystem System.Web.Extensions System.Net.Http) do (
    call :resolve %%R
    if errorlevel 1 goto failed
)
"%FX%\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /debug- /out:NMRduinoLauncher.exe /win32icon:icon.ico /resource:Window.xaml /resource:logo.png /resource:icon.ico /reference:"%PresentationCore%" /reference:"%PresentationFramework%" /reference:"%WindowsBase%" /reference:"%System.Xaml%" /reference:"%System.IO.Compression%" /reference:"%System.IO.Compression.FileSystem%" /reference:"%System.Web.Extensions%" /reference:"%System.Net.Http%" Launcher.cs
if errorlevel 1 goto failed
start "" /wait "NMRduinoLauncher.exe" --test
if errorlevel 1 goto failed
echo Launcher built and self-test passed. Open Setup.iss in Inno Setup and select Build - Compile.
if /i not "%~1"=="batch" pause
exit /b 0
:failed
echo Build or self-test failed. Check the compiler output and Test.txt if present.
if /i not "%~1"=="batch" pause
exit /b 1

:resolve
for %%F in ("%FX%\%1.dll" "%FX%\WPF\%1.dll" "%FX%\Facades\%1.dll") do if exist "%%~F" (
    set "%1=%%~F"
    exit /b 0
)
for %%G in (GAC_MSIL GAC_64) do (
    for /d %%D in ("%SystemRoot%\Microsoft.NET\assembly\%%G\%1\v4*") do if exist "%%~D\%1.dll" (
        set "%1=%%~D\%1.dll"
        exit /b 0
    )
)
echo Cannot find .NET Framework library %1.dll
exit /b 1
