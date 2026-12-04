# Arma 3 Dialogue Editor

[Russian](README.ru.md) · [German](README.de.md) · [Simplified Chinese](README.zh-CN.md)

A Windows text editor for writing dialogue and exporting it as Arma 3 SQF scripts.

## Run and build

Open `ArmaDialogueEditor.exe`. To build it from source, run `Build.cmd` with the compiler included in .NET Framework 4.x. The script writes the executable next to the source files by default. To build outside a restricted workspace, pass the desired full path to the executable as the first argument. The destination folder must already exist.

Select **Settings → Language** to switch between English, Russian, German, and Simplified Chinese. The editor remembers your choice. The first launch follows the Windows display language when a translation is available and uses English otherwise. System dialogs use the Windows display language.

## Write dialogue

~~~text
// A comment
Wolf: Can you hear me?;
Woodcutter: Loud and clear.; Command: We have contact.;
~~~

Separate the speaker name from the text with `:` and end each reply with `;`. You can put several replies on one line. The dialogue text can contain additional colons. Use `\;` to put a literal semicolon in a reply and `\\` to put a backslash in a reply. Start a comment with `//` on its own line or after a completed reply.

Line numbers appear on the left. Invalid lines are marked in red, and the message at the bottom identifies the line and column and explains what to fix. Press **F8** to move between errors. **File → Save** saves an editable `.txt` draft.

## Configure and export

Under **Settings → Theme**, choose **Light**, **Dark**, **Gray**, or **Dark Blue**. **Customize Theme** starts from the active palette and previews changes to the editor background and text, the interface background and text, and the error highlight. Save the result as **Custom**. The editor remembers both your active theme and your custom palette.

**Settings → Editor Font** opens the Windows font picker. **Settings → In-Game Subtitles** sets the sizes and colors of the speaker name and dialogue text separately, along with the time between the starts of consecutive replies. The editor writes both settings to `ArmaDialogueEditor.profile.xml` beside the executable and restores them after restart or rebuild. Keep the profile next to the executable if you move the editor. Subtitle settings are written to the exported scripts.

Choose **File → Export SQF** (`Ctrl+E`) and enter a name for the scene, such as `scene2.sqf`. The editor asks before creating `init.sqf` or updating subtitle settings in a recognized `fn_playDialog` block. If the settings already match, the prompt is skipped. When the block is updated, the previous file is saved as `Backups\init.sqf.backup`.

If the editor cannot identify its generated block, it keeps the existing `init.sqf` and exports the scene. If the mission needs `fn_playDialog`, export to a separate folder and copy the function into the mission's `init.sqf`.

Place the exported scripts in your mission folder. After `init.sqf` runs, launch the scene from a trigger or another script. Use the filename you entered during export. In multiplayer, launch it once on the server.

~~~sqf
if (isServer) then { [] execVM "scene2.sqf"; };
~~~

If the mission uses a `CfgRemoteExec` allowlist, allow `fn_playDialog`. The scene plays for players who are connected when it starts. [remoteExec documentation](https://community.bistudio.com/wiki/remoteExec)

The scripts display structured subtitles at the bottom of the screen using `cutText`. [cutText documentation](https://community.bistudio.com/wiki/cutText)

