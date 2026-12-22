# Main menu button design

The four `navigationCard` buttons use cool silver shading, dark chamfered
edges and a lower shadow. Hover/selection changes the face to a shaded red
with a parallel inset red keyline and a faceted mountain watermark.
The design is vector geometry; no font assets, text sizing, icons, layout
or submenu card styling are replaced.

## Validate

In a silent disposable project containing the current menu scene and scripts,
copy `UnityMenuButtonDesignValidation.cs` to `Assets/Editor`, then run Unity with:

`-batchmode -noaudio -executeMethod UnityMenuButtonDesignValidation.Run`

Do not pass `-quit`; the test exits itself. It checks the mesh, pointer focus
on every row, single-row highlighting, keyboard/controller navigation,
disabled buttons, Play/Back actions and unchanged typography.

Outputs: `MenuButtonDesign.result`, `menu-buttons-play.png` and
`menu-buttons-garage-hover.png` in the disposable project's root.
