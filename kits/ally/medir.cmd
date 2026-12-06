@echo off
rem F7.9 physical test kit (F7.7B onwards). Usage: medir.cmd -Iso "D:\juegos\Tekken 4.iso" -Label turbo [-Rondas 3] [-Ventana]
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0medir.ps1" %*
