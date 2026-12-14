# SecondDim — правила для агентов

## Проект

Портативное приложение Windows Forms на .NET Framework 4.8. Управляет яркостью второго монитора через DDC/CI. Один файл, установка не нужна.

- `src\` — исходный код.
- `SecondDim.sln`, `SecondDim.csproj` — решение и проект Visual Studio.
- `build.cmd`, `build.ps1` — сборка портативного exe через `csc.exe`.
- `test.cmd`, `test.ps1`, `tests\` — автоматические проверки без монитора.
- `TESTING.md` — ручной чек-лист.
- `LICENSE` — лицензия MIT.
- `assets\app.ico` — значок. Создаётся `tools\make-icon.ps1`.
- `dist\SecondDim.exe` — готовый файл. В Git не хранится.

Строки интерфейса лежат в `src\Loc.cs`. При добавлении текста обновляйте словари RU и EN.

## Документация

`README.md` и `README.en.md` описывают текущую сборку. Если изменение меняет логику, интерфейс, условия затемнения или сборку, обновите оба файла в том же коммите. Переводы должны совпадать по смыслу.

## Сборка

Перед сборкой закройте приложение: трей → «Выход». Иначе mutex `Local\SecondDim` не даст запустить второй экземпляр, а `dist\SecondDim.exe` будет занят.

| Задача | Команда | Результат |
| --- | --- | --- |
| Портативный exe | `build.cmd` | `dist\SecondDim.exe` |
| Автоматические проверки | `test.cmd` | `OK: N checks` |
| Отладка | F5 в Visual Studio | `bin\Debug` |
| Release | MSBuild, конфигурация Release | `bin\Release` |

`build.cmd` компилирует все файлы `src\*.cs`. Visual Studio собирает только файлы, перечисленные в `SecondDim.csproj`. Новый файл добавляйте через Visual Studio или вручную в проект.

`test.cmd` компилирует `src\*.cs`, кроме `Program.cs`, вместе с `tests\*.cs` во временный exe. Монитор для проверок не нужен. Новый тест добавьте в `tests\*.cs`. CI запускает `test.cmd` и `build.cmd` через `.github\workflows\build.yml`.

`build.ps1` выбирает `Framework64`, затем `Framework`. Если `dist\SecondDim.exe` занят, сборка останавливается с сообщением. Значок создаётся только при отсутствии или изменении `tools\make-icon.ps1`.

## Проверка

1. Выполните `test.cmd`. Все проверки должны пройти.
2. Выполните `build.cmd`.
3. Запустите `dist\SecondDim.exe` и пройдите `TESTING.md`.
4. Проверьте журнал `%APPDATA%\SecondDim\app.log`.
5. Настройки лежат в `%APPDATA%\SecondDim\settings.json`. Отладочная и обычная сборки используют один файл.

DDC/CI иногда возвращает `-1` при чтении яркости. Запись работает.

## Что не коммитить

`dist\`, `bin\`, `obj\`, `.vs\`, `*.user`, `*.pdb`, `*.log`, `TestResults\`, `*.trx`, `coverage*`, настройки и журнал из `%APPDATA%`. Эти пути уже в `.gitignore`.

Репозиторий публичный. Не добавляйте в него посторонние папки и документы.

## Коммиты

- Одно изменение — один коммит.
- Сообщения на английском, коротко: `Fix brightness restore after pause`.
- Перед push проверьте `git status` и `git diff`.

## Публикация

1. Выполните `test.cmd` и `build.cmd`.
2. Проверьте `git status` и `git diff --check`.
3. Закоммитьте изменения.
4. Отправьте изменения командой `git push origin main`.
5. Подтвердите push:

```powershell
git fetch origin
$local = git rev-parse HEAD
$remote = git rev-parse origin/main
if ($local -ne $remote) { throw "Push not confirmed" }
git status --short
```

Хеши должны совпасть. `git status --short` не должен выводить файлы.

6. Проверьте список изменений для примечаний к релизу:

```powershell
$tag = git describe --tags --abbrev=0
git log --oneline "$tag..HEAD"
```

Отдельного файла CHANGELOG нет. Примечания к релизу составляйте вручную на русском и английском, как в прошлых релизах. Команда `gh release create ... --generate-notes` для коммитов без pull request может вернуть только ссылку Full Changelog. Проверьте текст примечаний до публикации.

## Релиз

1. Закройте приложение.
2. Измените версию в `src\AssemblyInfo.cs`.
3. Выполните `test.cmd` и `build.cmd`.
4. Закоммитьте версию (`Bump version to X.Y.Z`) и отправьте изменения. Проверьте push по разделу «Публикация».
5. Подготовьте примечания к релизу: список изменений для пользователя на русском и английском, SHA-256 файла `dist\SecondDim.exe` и предупреждение о неподписанном exe.
6. Создайте релиз с тегом, совпадающим с `AssemblyVersion`:

```powershell
gh release create vX.Y.Z dist\SecondDim.exe --title "SecondDim X.Y.Z" --notes-file release-notes.md --target main
```

Если `gh` недоступен, создайте тег и релиз через GitHub API с тем же тегом, названием и телом примечаний. Exe прикладывается к релизу, а не коммитится.

7. Проверьте опубликованный релиз: тег и `AssemblyVersion` совпадают, `SecondDim.exe` приложен, размер и SHA-256 совпадают с локальным файлом, текст примечаний не повреждён.

## Технические ограничения

- Приложение работает под обычными правами. Не требуйте администратора.
- Текущие значения: базовая яркость 35, затемнение 15, задержка 120 с, плавный переход 2000 мс. Меняйте их только по явному запросу.
- Не выдумывайте значения яркости, задержки, таймауты и коды ошибок.
