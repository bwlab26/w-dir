@echo off
chcp 65001 >nul
rem 이 파일이 있는 폴더의 파일 이름을 보여 준다. 바꾸거나 지우는 것은 없다.
echo 이 폴더에 있는 파일
dir /b "%~dp0"
