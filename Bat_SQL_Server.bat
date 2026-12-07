@echo off
net session >nul 2>&1
if %errorlevel% neq 0 (
    powershell -NoProfile -Command "Start-Process -FilePath '%~f0' -Verb RunAs"
    exit /b
)
echo Starting SQL Server (SQLEXPRESS) and configuring auto-restart...
sc config "MSSQL$SQLEXPRESS" start= auto
sc failure "MSSQL$SQLEXPRESS" reset= 86400 actions= restart/5000/restart/5000/restart/5000
net start "MSSQL$SQLEXPRESS"
sc config "SQLBrowser" start= auto
net start "SQLBrowser"
netsh advfirewall firewall add rule name="SQL Browser UDP 1434" dir=in action=allow protocol=UDP localport=1434 profile=any >nul 2>&1
echo.
echo DONE! SQL Server (SQLEXPRESS) is running on NHATHOANG,1433.
pause
