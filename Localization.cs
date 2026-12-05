using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;

namespace ArmaDialogueEditor
{
    // Общие ключи связывают меню, сообщения и ошибки разбора с их переводами.
    internal enum UiText
    {
        AppTitle, Untitled, File, New, Open, Save, SaveAs, Export, Exit, View, WordWrap,
        GoToError, Settings, Language, EditorFont, GameSubtitles, NoErrors, ErrorPosition,
        MissingColon, MissingActor, MissingReply, MissingSemicolon, SaveChanges,
        DraftFilter, AllFiles, DraftName, OpenDraft, SaveDraft, UseTxt, EmptyDialogue,
        SaveScene, SceneFilter, UseSqf, ReservedSceneName, CreateInit, UpdateInit, UnrecognizedInit, InitChangedDuringExport, ReplaceFiles, ExportTitle,
        ExportComplete, ExportRollbackFailed,
        AccessDenied, FileError, LanguageSaveFailed, ActorSize, ActorColor, ReplySize,
        ReplyColor, Pause, Ok, Cancel, Theme, LightTheme, DarkTheme, GrayTheme, DarkBlueTheme,
        CustomTheme, CustomizeTheme, SaveTheme, ThemeSaveFailed, ThemeEditorBackground,
        ThemeEditorText, ThemeInterfaceBackground, ThemeInterfaceText, ThemeError
    }

    internal sealed class UiLanguage
    {
        // Последний аргумент указывает столбец языка в каждой строке таблицы переводов ниже.
        internal static readonly UiLanguage[] Options =
        {
            new UiLanguage("en-US", "English", 0),
            new UiLanguage("ru-RU", "Русский", 1),
            new UiLanguage("de-DE", "Deutsch", 2),
            new UiLanguage("zh-CN", "简体中文", 3)
        };

        private static readonly Dictionary<UiText, string[]> Strings = new Dictionary<UiText, string[]>
        {
            { UiText.AppTitle, new[] { "Arma 3 Dialogue Editor", "Диалоги Arma 3", "Arma-3-Dialogeditor", "Arma 3 对话编辑器" } },
            { UiText.Untitled, new[] { "Untitled", "Без имени", "Unbenannt", "未命名" } },
            { UiText.File, new[] { "File", "Файл", "Datei", "文件" } },
            { UiText.New, new[] { "New", "Новый", "Neu", "新建" } },
            { UiText.Open, new[] { "Open…", "Открыть…", "Öffnen…", "打开…" } },
            { UiText.Save, new[] { "Save", "Сохранить", "Speichern", "保存" } },
            { UiText.SaveAs, new[] { "Save As…", "Сохранить как…", "Speichern unter…", "另存为…" } },
            { UiText.Export, new[] { "Export SQF…", "Экспортировать SQF…", "SQF exportieren…", "导出 SQF…" } },
            { UiText.Exit, new[] { "Exit", "Выход", "Beenden", "退出" } },
            { UiText.View, new[] { "View", "Вид", "Ansicht", "视图" } },
            { UiText.WordWrap, new[] { "Word Wrap", "Перенос по словам", "Automatischer Zeilenumbruch", "自动换行" } },
            { UiText.GoToError, new[] { "Go to Error", "Перейти к ошибке", "Zum Fehler springen", "跳转到错误" } },
            { UiText.Settings, new[] { "Settings", "Настройки", "Einstellungen", "设置" } },
            { UiText.Language, new[] { "Language", "Язык", "Sprache", "语言" } },
            { UiText.EditorFont, new[] { "Editor Font…", "Шрифт редактора…", "Editor-Schriftart…", "编辑器字体…" } },
            { UiText.GameSubtitles, new[] { "In-Game Subtitles", "Субтитры в игре", "Untertitel im Spiel", "游戏内字幕" } },
            { UiText.NoErrors, new[] { "No errors", "Ошибок нет", "Keine Fehler", "无错误" } },
            { UiText.ErrorPosition, new[] { "Line {0}, column {1}. {2}", "Строка {0}, столбец {1}. {2}", "Zeile {0}, Spalte {1}. {2}", "第 {0} 行，第 {1} 列。{2}" } },
            { UiText.MissingColon, new[] { "Add a colon (:) between the speaker and the text.", "Поставьте двоеточие (:) между именем актёра и текстом.", "Setzen Sie einen Doppelpunkt (:) zwischen Name und Text.", "请在角色名和台词之间加上半角冒号 (:)。" } },
            { UiText.MissingActor, new[] { "Enter the speaker’s name.", "Укажите имя актёра.", "Geben Sie den Namen der sprechenden Figur ein.", "请输入角色名。" } },
            { UiText.MissingReply, new[] { "Enter the dialogue text after the colon.", "Введите текст реплики после двоеточия.", "Geben Sie den Dialogtext nach dem Doppelpunkt ein.", "请在冒号后输入台词。" } },
            { UiText.MissingSemicolon, new[] { "End the dialogue line with a semicolon (;).", "Завершите реплику точкой с запятой (;).", "Schließen Sie die Dialogzeile mit einem Semikolon (;) ab.", "请在台词末尾加上半角分号 (;)。" } },
            { UiText.SaveChanges, new[] { "Save changes to the draft?", "Сохранить изменения в черновике?", "Änderungen am Entwurf speichern?", "要保存对草稿的更改吗？" } },
            { UiText.DraftFilter, new[] { "Text draft", "Текстовый черновик", "Textentwurf", "文本草稿" } },
            { UiText.AllFiles, new[] { "All files", "Все файлы", "Alle Dateien", "所有文件" } },
            { UiText.DraftName, new[] { "Dialogue.txt", "Диалог.txt", "Dialog.txt", "对话.txt" } },
            { UiText.OpenDraft, new[] { "Open Draft", "Открыть черновик", "Entwurf öffnen", "打开草稿" } },
            { UiText.SaveDraft, new[] { "Save Draft", "Сохранить черновик", "Entwurf speichern", "保存草稿" } },
            { UiText.UseTxt, new[] { "Choose a .txt file for the draft.", "Для черновика выберите файл с расширением .txt.", "Wählen Sie für den Entwurf eine .txt-Datei.", "请将草稿保存为 .txt 文件。" } },
            { UiText.EmptyDialogue, new[] { "Add at least one dialogue line.", "Добавьте хотя бы одну реплику.", "Fügen Sie mindestens eine Dialogzeile hinzu.", "请至少添加一句台词。" } },
            { UiText.SaveScene, new[] { "Save SQF Scene", "Сохранить сцену SQF", "SQF-Szene speichern", "保存 SQF 场景" } },
            { UiText.SceneFilter, new[] { "SQF scene", "Сцена SQF", "SQF-Szene", "SQF 场景" } },
            { UiText.UseSqf, new[] { "Enter a scene name with the .sqf extension.", "Укажите имя сцены с расширением .sqf.", "Geben Sie einen Szenennamen mit der Endung .sqf ein.", "请输入带有 .sqf 扩展名的场景名称。" } },
            { UiText.ReservedSceneName, new[] { "Choose a different scene name. Arma 3 reserves init.sqf for mission initialization.", "Выберите другое имя сцены. Arma 3 использует init.sqf для инициализации миссии.", "Wählen Sie einen anderen Szenennamen. Arma 3 verwendet init.sqf zur Initialisierung der Mission.", "请选择其他场景名称。Arma 3 使用 init.sqf 初始化任务。" } },
            { UiText.CreateInit, new[] { "Also export init.sqf to the same folder?", "Создать init.sqf в той же папке?", "Auch init.sqf im selben Ordner exportieren?", "是否同时将 init.sqf 导出到同一文件夹？" } },
            { UiText.UpdateInit, new[] { "Update the subtitle settings in fn_playDialog in init.sqf? The current file will be saved as Backups\\init.sqf.backup.", "Обновить настройки субтитров в блоке fn_playDialog в init.sqf? Текущая версия будет сохранена в Backups\\init.sqf.backup.", "Die Untertiteleinstellungen in fn_playDialog in init.sqf aktualisieren? Die aktuelle Datei wird als Backups\\init.sqf.backup gesichert.", "要更新 init.sqf 中 fn_playDialog 的字幕设置吗？当前文件将备份到 Backups\\init.sqf.backup。" } },
            { UiText.UnrecognizedInit, new[] { "The existing init.sqf was kept because the editor could not identify its generated fn_playDialog block.", "Редактор не распознал свой блок fn_playDialog и оставил существующий init.sqf без изменений.", "Die vorhandene init.sqf blieb unverändert, weil der Editor seinen fn_playDialog-Block nicht erkennen konnte.", "编辑器无法识别自己生成的 fn_playDialog 代码块，已保留现有的 init.sqf。" } },
            { UiText.InitChangedDuringExport, new[] { "init.sqf changed during export. Export again to check the current file.", "Файл init.sqf изменился во время экспорта. Запустите экспорт снова, чтобы проверить текущую версию.", "init.sqf wurde während des Exports geändert. Starten Sie den Export erneut, um die aktuelle Datei zu prüfen.", "init.sqf 在导出期间发生了更改。请重新导出以检查当前文件。" } },
            { UiText.ReplaceFiles, new[] { "Replace the existing files?", "Заменить существующие файлы?", "Vorhandene Dateien ersetzen?", "要替换现有文件吗？" } },
            { UiText.ExportTitle, new[] { "SQF Export", "Экспорт SQF", "SQF-Export", "SQF 导出" } },
            { UiText.ExportComplete, new[] { "Exported to {0}.", "Результат сохранён в папке {0}.", "Dateien nach {0} exportiert.", "已导出到 {0}。" } },
            { UiText.ExportRollbackFailed, new[] { "Could not restore the previous {0}. Working files are in {1}.", "Не удалось восстановить предыдущий файл {0}. Рабочие файлы находятся в папке {1}.", "Die vorherige Datei {0} konnte nicht wiederhergestellt werden. Die Arbeitsdateien liegen in {1}.", "无法恢复原来的 {0}。工作文件保存在 {1}。" } },
            { UiText.AccessDenied, new[] { "Access denied. Check the permissions for the file or folder.", "Доступ запрещён. Проверьте права доступа к файлу или папке.", "Zugriff verweigert. Prüfen Sie die Berechtigungen für die Datei oder den Ordner.", "访问被拒绝。请检查文件或文件夹的权限。" } },
            { UiText.FileError, new[] { "The file operation failed.", "Не удалось выполнить операцию с файлом.", "Der Dateivorgang ist fehlgeschlagen.", "文件操作失败。" } },
            { UiText.LanguageSaveFailed, new[] { "Could not save your language preference.", "Не удалось сохранить выбранный язык.", "Die Spracheinstellung konnte nicht gespeichert werden.", "无法保存语言设置。" } },
            { UiText.ActorSize, new[] { "Speaker name size", "Размер имени актёра", "Schriftgröße des Namens", "角色名字号" } },
            { UiText.ActorColor, new[] { "Speaker name color", "Цвет имени актёра", "Schriftfarbe des Namens", "角色名颜色" } },
            { UiText.ReplySize, new[] { "Dialogue text size", "Размер текста", "Schriftgröße des Dialogtexts", "台词字号" } },
            { UiText.ReplyColor, new[] { "Dialogue text color", "Цвет текста", "Schriftfarbe des Dialogtexts", "台词颜色" } },
            { UiText.Pause, new[] { "Time between lines (sec)", "Пауза между репликами, сек.", "Zeit zwischen den Zeilen (Sek.)", "台词间隔（秒）" } },
            { UiText.Ok, new[] { "OK", "ОК", "OK", "确定" } },
            { UiText.Cancel, new[] { "Cancel", "Отмена", "Abbrechen", "取消" } },
            { UiText.Theme, new[] { "Theme", "Тема", "Farbschema", "主题" } },
            { UiText.LightTheme, new[] { "Light", "Светлая", "Hell", "浅色" } },
            { UiText.DarkTheme, new[] { "Dark", "Тёмная", "Dunkel", "深色" } },
            { UiText.GrayTheme, new[] { "Gray", "Серая", "Grau", "灰色" } },
            { UiText.DarkBlueTheme, new[] { "Dark Blue", "Тёмно-голубая", "Dunkelblau", "深蓝色" } },
            { UiText.CustomTheme, new[] { "Custom", "Своя", "Benutzerdefiniert", "自定义" } },
            { UiText.CustomizeTheme, new[] { "Customize Theme…", "Настроить цвета…", "Farben anpassen…", "自定义配色…" } },
            { UiText.SaveTheme, new[] { "Save Theme", "Сохранить тему", "Farbschema speichern", "保存主题" } },
            { UiText.ThemeSaveFailed, new[] { "Could not save your theme preference.", "Не удалось сохранить тему.", "Das Farbschema konnte nicht gespeichert werden.", "无法保存主题设置。" } },
            { UiText.ThemeEditorBackground, new[] { "Editor background", "Фон редактора", "Editor-Hintergrund", "编辑器背景" } },
            { UiText.ThemeEditorText, new[] { "Editor text", "Текст редактора", "Editortext", "编辑器文字" } },
            { UiText.ThemeInterfaceBackground, new[] { "Interface background", "Фон интерфейса", "Hintergrund der Oberfläche", "界面背景" } },
            { UiText.ThemeInterfaceText, new[] { "Interface text", "Текст интерфейса", "Text der Oberfläche", "界面文字" } },
            { UiText.ThemeError, new[] { "Error highlight", "Подсветка ошибок", "Fehlermarkierung", "错误高亮" } }
        };

        internal readonly CultureInfo Culture;
        internal readonly string Name;
        private readonly int column;

        private UiLanguage(string culture, string name, int column)
        {
            Culture = CultureInfo.GetCultureInfo(culture);
            Name = name;
            this.column = column;
        }

        internal string Text(UiText key)
        {
            return Strings[key][column];
        }

        // Подставляет аргументы в переведённое сообщение с учётом выбранной культуры.
        internal string Format(UiText key, params object[] args)
        {
            return string.Format(Culture, Text(key), args);
        }

        // Сначала читаем сохранённый код языка. Запасной выбор — язык интерфейса системы, затем английский.
        internal static UiLanguage Load()
        {
            try
            {
                string path = Program.PreferencePath("language.txt");
                if (File.Exists(path))
                {
                    string code = File.ReadAllText(path).Trim();
                    foreach (UiLanguage option in Options)
                        if (string.Equals(option.Culture.Name, code, StringComparison.OrdinalIgnoreCase))
                            return option;
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }

            string language = Thread.CurrentThread.CurrentUICulture.TwoLetterISOLanguageName;
            foreach (UiLanguage option in Options)
                if (option.Culture.TwoLetterISOLanguageName == language)
                    return option;
            return Options[0];
        }

        internal void Save()
        {
            string path = Program.PreferencePath("language.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, Culture.Name);
        }
    }
}
