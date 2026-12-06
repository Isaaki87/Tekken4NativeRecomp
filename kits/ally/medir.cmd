@echo off
rem F7.7 physical test kit. Usage: medir.cmd -Iso "D:\juegos\Tekken 4.iso" -Label 25W
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0medir.ps1" %*
