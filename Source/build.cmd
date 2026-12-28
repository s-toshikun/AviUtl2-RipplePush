@echo off
setlocal
cd /d "%~dp0"
set "fx=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
"%fx%\csc.exe" /nologo /optimize+ /target:library /platform:x64 /codepage:65001 /out:RipplePushCore.dll Ripple.cs || exit /b 1
"%fx%\ilasm.exe" /nologo /quiet /dll /x64 /pe64 /output=RipplePush.aux2 Bridge.il || exit /b 1
"%fx%\csc.exe" /nologo /platform:x64 /codepage:65001 Test.cs Ripple.cs || exit /b 1
Test.exe

