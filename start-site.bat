@echo off
title LRIV BLOT - launcher
cd /d "%~dp0"
echo.
echo === LRIV BLOT: local start ===
where node >nul 2>nul
if errorlevel 1 goto nonode

rem --- 1. Game server (Go) with built-in PostgreSQL, test login and test payments ---
start "LRIV BLOT - server (localhost:8080)" cmd /k call "%~dp0server\run-local.bat"

rem --- 2. Website (Vite) ---
cd /d "%~dp0web"
echo.
echo Checking website packages (first run takes about 1 minute)...
call npm install --no-audit --no-fund
if errorlevel 1 goto failed
:run
echo.
echo Site:   http://localhost:5173
echo Server: http://localhost:8080 (separate window)
echo Close both windows to stop.
echo.
call npm run dev -- --open
pause
exit /b 0
:nonode
echo.
echo ERROR: Node.js is not installed. Install LTS from https://nodejs.org and run again.
start "" https://nodejs.org
pause
exit /b 1
:failed
echo.
echo ERROR: npm install failed. Send a screenshot of this window.
pause
exit /b 1
