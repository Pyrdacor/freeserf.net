# Freeserf configuration

## User config

The user config file is used to store the users settings. This is basically the content of the options menu.

The file is located inside the users application data path in the sub-directory *'freeserf'* and is called *'user.cfg'*.

### Location

- **Windows**: C:\Users\USERNAME\AppData\Roaming\freeserf\user.cfg (%APPDATA%\freeserf\user.cfg)
- **Linux**: HOME/.local/share/freeserf/user.cfg
- **OSX**: HOME/Library/Application Support/freeserf/user.cfg

### Usage

The user config is overwritten every time the game is closed. The settings are the same as in the option menu.
Changing the language in the options also saves the config immediately.
You may change the user config manually with a text editor. But the changes will only be used on next game start.
So manual changes should be done while the game is not running.

Boolean values are expressed as 0 and 1. Integers are expressed in decimal format.

### Content

```
[game]
  options = 57
  graphic_data_usage = PreferDos
  sound_data_usage = PreferDos
  music_data_usage = PreferAmiga
  language = system
[audio]
  music = 1
  sound = 1
  volume = 1.0
[video]
  resolution_width = 1280
  resolution_height = 960
  fullscreen = 0
[input]
  wheel_sensitivity = 1.0
[logging]
  level = Error
  max_log_size = 10485760
  log_file = freeserf.log
  log_to_console = 0
```

Most of the values are self-explanatory. The options value is a bit flag value which means each bit enables (1) or disables (0) an option.
The game options are as follows:

```
MessagesImportant = Bit 0 -> 1 // This is always set as these messages will always be notified.
InvertScrolling = Bit 1 -> 2 // Map scrolling is inverted
FastBuilding = Bit 2 -> 4 // Fast building (second left clicks on flags or free spots starts building roads, flags or buildings)
MessagesAll = Bit 3 -> 8 // Alert on all notifications
MessagesMost = Bit 4 -> 16 // Alert on most notifications
MessagesFew = Bit 5 -> 32 // Alert on only a few notifications
PathwayScrolling = Bit 6 -> 64 // Scrolls the map while building roads
FastMapClick = Bit 7 -> 128 // Fast map click (double right click opens/closes the map)
HideCursorWhileScrolling = Bit 8 -> 256 // Hide cursor while scrolling the map
ResetCursorAfterScrolling = Bit 9 -> 512 // After map scrolling ends, place the cursor at the center of the screen
```

### Language

The first options page (available from game setup and during play on both
desktop and Android) has a language row. Minus selects the previous language
and plus selects the next, cycling through **System**, **English**, and
**German** in either direction. Changes apply immediately without restarting.

The `[game]` setting `language` accepts:

- `system` (default): use the system UI locale captured at application startup.
- `en`: use English regardless of the system locale.
- `de`: use German where translations exist.

Missing settings use `system`. Unsupported values are logged and also use
`system`. Untranslated entries fall back to English independently for each
message. The German catalog covers all current entries; original mission names
and product names remain unchanged. Quit and vote choices use individually localized labels with
calculated placement and padded click targets. Short labels keep the three
unsaved-quit choices on one row.
Number formatting continues to use the system formatting culture.

The saved preference is loaded before desktop command-line text and Android
loading/import UI are created. Selecting System restores the startup locale;
changes to the device's locale while the application is running are not
automatically monitored.

This affects application text only. Rare text in the original game graphics
still uses the language-specific `SPAx.PA` supplied by the user.

### Other settings

The data usage values can be one of the following: PreferDos, PreferAmiga, ForceDos, ForceAmiga.
If both data formats are found (DOS and Amiga) the preferred data is used for the Prefer\* versions.
If the Force\* versions are used the forced data has to exist. Otherwise the data is not loaded.
This may lead to no sound, no music or no graphics. In the latter case the game is not started at all.

Log levels can be one of the following: Info, Warn, Error.

- Error: Log only errors.
- Warn: Log only warnings and errors.
- Info: Log warnings, errors and informations.

The max log size is given in bytes and is only used if `log_to_console` is 0. If the log file exceeds the given
size, lines at the top of the log are removed. Note that removing log lines from the top may cause decreases in
performance as the whole log file content has to be copied on every new log entry. A bigger max log size may be
safer for long games. But note that with log level `Error`, only errors are logged and in most cases these would
lead to application close anyway. So it should be no issue by default.

You can change the log file to your liking. If you specify a fully-qualified rooted path for `log_file` it will
be created there. Otherwise the path is treated as a relative path to the path of the freeserf executable.

If you want to log to the console instead of a file you can set `log_to_console` to 1.

The `wheel_sensitivity` scales the mouse wheel. Each full unit of wheel movement zooms the map by one step
(or scrolls a list by one entry). A normal mouse wheel produces one unit per notch. Devices like the Magic Mouse
or trackpads produce many small values which are summed up. Values below 1.0 (e.g. 0.5 or 0.25) make the wheel
less sensitive, values above 1.0 more sensitive. The value must be greater than 0.

The resolution is the size the game is rendered with and also determines the aspect ratio. Resizing the window
or switching to fullscreen scales the game but keeps the aspect ratio. So for a widescreen monitor set a widescreen
resolution like 1920x1080 or 1728x1080. The resolution must be between 640x480 and 1920x1080. Bigger or smaller
values are scaled into this range and keep their aspect ratio. The limit exists because the visible map area must
not be larger than the smallest map. The window itself can be larger, the game is scaled to fill it. If the
resolution is bigger than the monitor, a smaller size with the same aspect ratio is used. On the first start the
aspect ratio of the monitor is used.


## Command line

The user may run Freeserf from the command line and pass additional options through command line arguments to the application.

```
Usage:  [-d NUM] [-f] [-g DATA-PATH] [-h] [-l FILE] [-r RES] [-c]

        -d NUM          Set debug output level
        -f              Run in fullscreen mode
        -g DATA-PATH    Use specified data directory
        -h              Show this help text
        -l FILE         Load saved game
        -r RES          Set display resolution (e.g. 800x600)
        -c              Log to console window

```

Note that the command line arguments take always precedence over user config settings.

The debug output levels are:
- 0: Verbose (only for debug version)
- 1: Debug (only for debug version)
- 2: Info
- 3: Warn
- 4: Error

### Examples

```
FreeserfNet -d 3 -c
FreeserfNet -r 1024x768 -f
```