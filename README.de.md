# Arma-3-Dialogeditor

[Englisch](README.md) · [Russisch](README.ru.md) · [Vereinfachtes Chinesisch](README.zh-CN.md)

Ein Texteditor für Windows, mit dem sich Dialoge schreiben und als SQF-Skripte für Arma 3 exportieren lassen.

## Start und Build

Öffnen Sie `ArmaDialogueEditor.exe`. Zum Kompilieren aus dem Quellcode führen Sie `Build.cmd` aus. Das Skript verwendet den Compiler aus .NET Framework 4.x und legt die EXE standardmäßig neben den Quelldateien ab. Um die EXE außerhalb eines Arbeitsordners mit eingeschränkten Berechtigungen zu erstellen, übergeben Sie den vollständigen Zielpfad zur EXE als erstes Argument. Der Zielordner muss bereits vorhanden sein.

Unter **Einstellungen → Sprache** stehen Englisch, Russisch, Deutsch und vereinfachtes Chinesisch zur Auswahl. Der Editor speichert Ihre Auswahl. Beim ersten Start verwendet er die Windows-Anzeigesprache, sofern eine Übersetzung verfügbar ist. Andernfalls startet er auf Englisch. Systemdialoge verwenden die Windows-Anzeigesprache.

## Dialog schreiben

~~~text
// Ein Kommentar
Wolf: Könnt ihr mich hören?;
Holzfäller: Laut und deutlich.; Zentrale: Wir haben Kontakt.;
~~~

Trennen Sie den Namen der sprechenden Figur mit `:` vom Text und schließen Sie jeden Beitrag mit `;` ab. Eine Zeile kann mehrere Beiträge enthalten. Im Dialogtext sind weitere Doppelpunkte möglich. Verwenden Sie `\;` für ein Semikolon im Text und `\\` für einen umgekehrten Schrägstrich. Mit `//` beginnt ein Kommentar in einer eigenen Zeile oder nach einem abgeschlossenen Beitrag.

Links stehen die Zeilennummern. Fehlerhafte Zeilen sind rot markiert. Unten zeigt der Editor die Zeile, die Spalte und einen Hinweis zur Korrektur an. Mit **F8** wechseln Sie zwischen den Fehlern. **Datei → Speichern** speichert einen bearbeitbaren Entwurf als `.txt`.

## Einstellungen und Export

Unter **Einstellungen → Farbschema** stehen **Hell**, **Dunkel**, **Grau** und **Dunkelblau** zur Auswahl. **Farben anpassen** übernimmt die aktive Farbpalette als Ausgangspunkt und zeigt Änderungen an Hintergrund und Text des Editors, an der Oberfläche und an der Fehlermarkierung sofort an. Speichern Sie das Ergebnis als **Benutzerdefiniert**. Der Editor merkt sich das aktive Farbschema und die eigene Farbpalette.

**Einstellungen → Editor-Schriftart** öffnet die Windows-Schriftauswahl. Unter **Einstellungen → Untertitel im Spiel** können Sie Schriftgröße und Farbe für den Namen und den Dialogtext getrennt einstellen. Dort legen Sie auch die Zeit zwischen dem Beginn zweier aufeinanderfolgender Beiträge fest. Der Editor speichert diese Einstellungen in `ArmaDialogueEditor.profile.xml` neben der EXE und stellt sie nach einem Neustart oder einer erneuten Kompilierung wieder her. Verschieben Sie beim Umzug des Editors auch die Profildatei. Die Untertiteleinstellungen werden in die exportierten Skripte geschrieben.

Wählen Sie **Datei → SQF exportieren** (`Strg+E`) und geben Sie einen Namen für die Szene ein, etwa `scene2.sqf`. Der Editor fragt nach, bevor er `init.sqf` erstellt oder die Untertiteleinstellungen in einem erkannten `fn_playDialog`-Block aktualisiert. Stimmen die Einstellungen überein, entfällt die Abfrage. Bei einer Aktualisierung wird die bisherige Datei als `Backups\init.sqf.backup` gesichert.

Kann der Editor seinen Block nicht erkennen, exportiert er die Szene und behält die vorhandene `init.sqf` bei. Benötigt die Mission `fn_playDialog`, exportieren Sie in einen separaten Ordner und fügen Sie die Funktion in die `init.sqf` der Mission ein.

Kopieren Sie die exportierten Skripte in den Missionsordner. Sobald `init.sqf` ausgeführt wurde, starten Sie die Szene über einen Auslöser oder ein anderes Skript. Verwenden Sie den beim Export eingegebenen Dateinamen. Im Mehrspielermodus starten Sie die Szene einmal auf dem Server.

~~~sqf
if (isServer) then { [] execVM "scene2.sqf"; };
~~~

Wenn die Mission in `CfgRemoteExec` eine Liste erlaubter Funktionen verwendet, muss `fn_playDialog` darin zugelassen sein. Die Szene wird für die Spieler abgespielt, die beim Start verbunden sind. [Dokumentation zu remoteExec](https://community.bistudio.com/wiki/remoteExec)

Die Skripte zeigen über `cutText` formatierte Untertitel am unteren Bildschirmrand an. [Dokumentation zu cutText](https://community.bistudio.com/wiki/cutText)
