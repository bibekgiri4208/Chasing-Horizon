# Game mode menu smoke test

Use a **disposable copy** of the Unity project so the test cannot change the
working editor's scenes or the game's saved settings.

1. Copy `UnityGameModeMenuValidation.cs` into the copy's `Assets/Editor` folder.
2. Run Unity with `-batchmode -projectPath "<copy>" -executeMethod UnityGameModeMenuValidation.Run`.
   Do not add `-quit`; the test exits when finished. `-nographics` is supported.
3. Check `GameModeMenuValidation.result` and the editor exit code.

Covers Play opening the selection panel, all three scene destinations, label widths,
persistent button actions, focus animation, directional/Tab navigation, focus
recovery, wrapping, Back/cancel, returning to the menu, and playable-car startup
on Training Track, Alpine Endless and Touge Downhill. With graphics enabled, it also writes
`GameModeMenu.png`.

To re-author only this panel, use **Tools > Chasing Horizon > Refresh Game Mode
Menu**. The full main-menu builder also includes it.
