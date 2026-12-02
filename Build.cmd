@echo off
setlocal
set "compiler=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
set "output=%~dp0ArmaDialogueEditor.exe"
if not "%~1"=="" set "output=%~f1"
pushd "%~dp0" || exit /b 1
"%compiler%" /nologo /target:winexe /codepage:65001 "/out:%output%" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Xml.Linq.dll Editor.cs DialogueScript.cs DialogueTextBox.cs Localization.cs Themes.cs AppearanceSettings.cs
set "build_result=%errorlevel%"
popd
exit /b %build_result%
