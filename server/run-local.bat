@echo off
cd /d "%~dp0"
rem Local development settings. Real keys go to local.env (see local.env.example).
set APP_ENV=dev
set PORT=8080
set EMBEDDED_DB=true
set EMBEDDED_DB_DIR=.localdb
set DEV_LOGIN=true
set PAYMENTS_MODE=test
set SIGNUP_BONUS=5000
if exist local.env for /f "usebackq eol=# tokens=1,* delims==" %%a in ("local.env") do set "%%a=%%b"
echo Starting LRIV BLOT server. First run downloads PostgreSQL (about 1-2 minutes)...
bin\lriv-server.exe
echo.
echo Server stopped. If you see an error above, send a screenshot.
