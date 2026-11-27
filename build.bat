if exist "artifacts\1.6.0\" rmdir /s /q "artifacts\1.6.0"
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/release.ps1 -Build

pause