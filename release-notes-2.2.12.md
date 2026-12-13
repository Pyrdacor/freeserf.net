## Version 2.2.12

### Fixes
- Work sounds like hammering, axe blows or sawing no longer sound like a woodpecker at normal game speed. They were restarted in every tick while an animation frame was shown. Now each sound is played only once per animation frame.
- Fixed a crash when a serf tried to leave an inventory which was already destroyed.
- Miners no longer get stuck in the elevator after their mine burned down.
- The player comparison chart updates its background when changing the category.
- Multiplayer: the knight occupation settings and the distribution sliders are transferred correctly, attacks keep the selected number of knights, the terrain is synchronized and the chart history is preserved when restoring a game.
- Logging no longer slows down long sessions.

### Improvements
- A double click counts as special click everywhere, also in popups.
- Shift + left click is a special click as well, e.g. for a Magic Mouse or trackpad.
- The game speed can also be increased with `=` (same key as `+` on US and Mac keyboards, but without shift).
- Small mouse wheel movements (Magic Mouse, trackpads) are summed up, so the map no longer zooms with every tiny movement. The new setting `wheel_sensitivity` in the user config scales the mouse wheel (see the configuration documentation).

Thanks to janusz-kol for many of these fixes!
