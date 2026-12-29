@echo off
setlocal
chcp 65001 >nul
pushd "%~dp0"
set "CC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CC%" set "CC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
set "SRC=Coach.cs Planner.cs Strategy.cs"
"%CC%" /nologo /codepage:65001 /target:winexe /optimize+ /out:弹仓助手.exe %SRC% || exit /b 1
if /i "%~1"=="test" (
  "%CC%" /nologo /codepage:65001 /main:CoachTests /out:tests\regression.exe %SRC% tests\CoachTests.cs || exit /b 1
  tests\regression.exe || exit /b 1
  "%CC%" /nologo /codepage:65001 /main:Check /out:tests\counter.exe %SRC% tests\CounterTests.cs || exit /b 1
  tests\counter.exe || exit /b 1
)
popd
