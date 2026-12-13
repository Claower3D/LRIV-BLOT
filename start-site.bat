@echo off
title LRIV BLOT - site (localhost:5173)
cd /d "%~dp0web"
echo.
echo === LRIV BLOT: starting website ===
where node >nul 2>nul
if errorlevel 1 goto nonode
echo Node.js version:
call node -v
if exist node_modules goto run
echo.
echo Installing packages (first run, about 1 minute)...
call npm install --no-audit --no-fund
if errorlevel 1 goto failed
:run
echo.
echo Site: http://localhost:5173   (close this window to stop)
echo.
call npm run dev -- --open
echo.
echo Server stopped.
pause
exit /b 0
:nonode
echo.
echo ERROR: Node.js is not installed.
echo Install the LTS version from https://nodejs.org and run this file again.
start "" https://nodejs.org
pause
exit /b 1
:failed
echo.
echo ERROR: npm install failed. Send a screenshot of this window.
pause
exit /b 1
