# Tiltail

**A living mouse cursor for Windows.** It tilts as you move, stretches at speed, springs back when you stop and squeezes when you click.

![Tiltail in motion](docs/demo.webp)

*[Описание на русском ниже](#по-русски)*

## What it does

- **Tilt, stretch, spring and press.** Eight sliders, from barely there to jelly.
- **Soft trail** on fast moves, for every cursor.
- **Your own arrow.** Tiltail animates the cursor you already use in Windows. Two built-in arrows are there too: Dart and Classic.
- **One cursor for everything** (optional). The arrow stays an arrow over text, links and window edges.
- **Hints** (optional). Small marks at the tip show what the regular cursor would have told you.
- **Presets.** Save your own and switch in one click.
- **Pause in games.** In full-screen games you get your regular cursor back.

![Hints: resize, move, text, link, loading, not allowed](docs/hints.png)

## Install

1. Download `Tiltail.zip` from [Releases](../../releases) and unpack it to any folder you like.
2. Run `Tiltail.exe`. Closing the window hides it in the tray, next to the clock.

Windows will probably say **"Windows protected your PC"**, because the program is not signed. Click *More info → Run anyway*, or read the code and build it yourself, see below.

**Uninstall:** turn off *Start with Windows* if you turned it on, press *Quit*, delete the folder.

## Is it safe for my cursors?

Tiltail never changes your cursor files or your cursor settings. It swaps the picture of the cursor while it runs, and your regular cursor returns when it quits, even if it crashes. It does not go online. Settings live in `settings.txt` next to the program.

## Good to know

- Made and tested on Windows 11, 64-bit, with displays at 125% scale. Other setups should work but have not been tried.
- Some programs and sites draw their own cursors. Those stay as they are.
- The crosshair is left alone on purpose, it is for precision.
- Of animated cursors, only the first frame is used for now.
- Pause works for full-screen games, not for windowed ones.

## Build it yourself

Run `build.cmd`. Nothing to install: the compiler is already part of Windows. `test.cmd` runs the checks. Comments in the code are in Russian.

## Credits

Idea and testing: **shinsouwa**. Code: **Claude** (Anthropic's AI). License: [MIT](LICENSE).

---

## По-русски

**Живой курсор для Windows.** Наклоняется на ходу, тянется на скорости, пружинит при остановке и сжимается при клике.

- Берёт ту стрелку, которая уже стоит у вас в Windows. Есть и две свои: «Дротик» и «Классика».
- Мягкий след на быстрых движениях.
- По желанию: одна стрелка вместо всех курсоров и маленькие подсказки у кончика.
- Восемь ползунков, свои пресеты, пауза в играх на весь экран.
- Окно на русском и английском.

**Установка:** скачайте `Tiltail.zip` из [Releases](../../releases), распакуйте в любую папку и запустите `Tiltail.exe`. Windows, скорее всего, предупредит о неизвестном издателе, потому что программа не подписана. Нажмите «Подробнее» → «Выполнить в любом случае».

**Удаление:** выключите «Запуск с Windows», если включали, нажмите «Закрыть» и удалите папку.

Файлы и настройки курсоров программа не меняет, в интернет не выходит. После закрытия возвращается обычный курсор.

Идея и тестирование: **shinsouwa**. Код: **Claude**.
