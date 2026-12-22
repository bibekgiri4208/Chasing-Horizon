# UI font

The game UI uses the native **Exo 2 ExtraBold Italic** face (static weight 800,
italic outlines), with a bundled TextMesh Pro dynamic SDF atlas and OFL license.
Existing Barlow fonts remain available for unrelated world-art/archived assets.

Source: https://github.com/google/fonts/tree/main/ofl/exo2

## Regenerate

1. `uv run --no-project --with fonttools python Tests/UIFonts/prepare_exo_font.py`
   instantiates weight 800 from Google's italic variable face and bundles its
   OFL license. Unity receives a static TTF, not a variable-font default weight.
2. **Tools → Chasing Horizon → Apply Exo 2 ExtraBold Italic UI Font** creates the
   SDF asset if absent, updates UI labels in the four build scenes, and assigns
   the same default font to procedural/pause/loading text. Save scene work first.

Labels use native outlines with no synthetic bold/italic or horizontal squashing.
Auto-sizing only shrinks labels that need more room in the existing cards.
Scene builders and runtime label helpers use the same typeface/settings.
`MenuTextLayout` stretches each card's text box only within the safe inner face,
reserves the icon's actual width plus a gap, and gives italic glyphs their own
padding. Headers, car names and descriptions also respect the menu's narrower
upper shoulder. These settings are baked into the menu and reused for runtime
buttons; changing a caption cannot restore the old full-button text rectangle.
Ellipsis is only a last-resort fallback, not a substitute for fitting normal labels.

## Validate

Use a silent disposable project prepared with `Tests/Underglow/PrepareValidation.ps1`.
Copy this folder's C# runners and `MenuTextBoundsAssertions.cs` into its `Assets/Editor` folder.
Run with `-batchmode -noaudio -executeMethod` and one of:

- `UnityExoTypographyValidation.BuildAndValidate` — builds/applies the font only
  in that copy, checks authored UI references, and captures menu screens.
- `UnityExoRuntimeValidation.Run` — Play Mode checks for all eleven cars'
  customization/engine labels and applied/equipped feedback, game modes,
  pause/settings, and the legacy loading overlay. In addition to TMP's overflow
  flag, it checks rendered glyph-quad corners against text rectangles, icon-safe
  card interiors and the actual angular menu silhouettes.
  Both runners exit themselves; do not pass `-quit`.

Results: `ExoTypography.result`, `ExoRuntime.result`, `exo-ui-*.png`, and `layout-*.png`.
