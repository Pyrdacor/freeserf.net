## Version 2.2.13

### Fixes
- The Amiga music no longer plays much slower after the first few minutes. The original player treats speed commands of 0x20 and above as ticks per row, but they were played as BPM. Now the whole track plays in the right tempo (#205).
- The resolution is limited to 1920x1080, so the visible map area fits the smallest maps and no map objects are missing at the bottom of the screen.

### Improvements
- Widescreen support: the resolution keeps its aspect ratio when it is limited, so e.g. 2560x1440 becomes 1920x1080 instead of the 4:3 size 1920x1440. To play in widescreen, set a widescreen resolution in the user config (see the configuration documentation).
- On the first start the window uses the aspect ratio of the monitor.
- The window can be resized to any size, the game is scaled to fill it.
