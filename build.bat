@echo off
setlocal
cd /d "%~dp0"

set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" (
    set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
)
if not exist "%CSC%" (
    echo Fehler: .NET Framework csc.exe wurde nicht gefunden.
    exit /b 1
)

set "WPF=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\WPF"
if not exist "%WPF%\PresentationFramework.dll" (
    set "WPF=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\WPF"
)

echo Kompiliere JPG-Zaehler.exe ...
"%CSC%" /nologo /target:winexe /platform:anycpu /optimize+ /codepage:65001 /utf8output ^
    /out:"JPG-Zaehler.exe" ^
    /win32manifest:"src\app.manifest" ^
    /win32icon:"src\app.ico" ^
    /resource:"src\MainWindow.xaml",MainWindow.xaml ^
    /reference:"System.dll" ^
    /reference:"System.Core.dll" ^
    /reference:"System.Windows.Forms.dll" ^
    /reference:"System.Xaml.dll" ^
    /reference:"%WPF%\WindowsBase.dll" ^
    /reference:"%WPF%\PresentationCore.dll" ^
    /reference:"%WPF%\PresentationFramework.dll" ^
    "src\Models.cs" "src\NativeMethods.cs" "src\Scanner.cs" "src\Settings.cs" "src\Program.cs"

if errorlevel 1 (
    echo.
    echo Kompilierung fehlgeschlagen.
    exit /b 1
)

echo Fertig: JPG-Zaehler.exe erfolgreich erstellt.
exit /b 0
