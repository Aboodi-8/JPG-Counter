@echo off
setlocal
chcp 65001 >nul
cd /d "%~dp0"

if not exist "JPG-Zaehler.exe" (
    call "%~dp0build.bat"
    if errorlevel 1 (
        echo.
        echo Ein Fehler beim Erstellen ist aufgetreten.
        pause
        exit /b 1
    )
)

start "" "%~dp0JPG-Zaehler.exe"
exit /b 0
