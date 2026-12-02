@echo off
setlocal
set "compiler=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
pushd "%~dp0" || exit /b 1
"%compiler%" /nologo /target:winexe /codepage:65001 /out:ArmaDialogueEditor.exe /reference:System.Windows.Forms.dll /reference:System.Drawing.dll Editor.cs DialogueScript.cs DialogueTextBox.cs
set "build_result=%errorlevel%"
popd
exit /b %build_result%
