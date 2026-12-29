@echo off
title Ahmedabad RTO 3D Driving Test Simulator (GJ-01)
echo Launching Ahmedabad RTO 3D Web Simulator (with AI Hand Cam server)...

set "NODE_BIN="
where node >nul 2>nul && set "NODE_BIN=node"
if not defined NODE_BIN if exist "C:\Program Files\Unity\Hub\Editor\6000.7.1f1\Editor\Data\PlaybackEngines\WebGLSupport\BuildTools\Emscripten\node\node.exe" set "NODE_BIN=C:\Program Files\Unity\Hub\Editor\6000.7.1f1\Editor\Data\PlaybackEngines\WebGLSupport\BuildTools\Emscripten\node\node.exe"

if defined NODE_BIN (
  start "RTO Simulator Server" /min "%NODE_BIN%" "%~dp0server.js"
  timeout /t 1 /nobreak >nul
  start "" "http://127.0.0.1:8765/"
  exit /b 0
)

where python >nul 2>nul && (
  start "RTO Simulator Server" /min python -m http.server 8765 --bind 127.0.0.1 --directory "%~dp0"
  timeout /t 1 /nobreak >nul
  start "" "http://127.0.0.1:8765/"
  exit /b 0
)

echo Node/Python not found - opening file directly (AI Hand Cam needs local server).
start "" "%~dp0index.html"
