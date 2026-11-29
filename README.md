# UngrownCastle

## Round1 Settings

Open `Assets/Scenes/Round1_ForestScene.unity` in Unity 6000.0.75f1 and press Play.
The existing `Setting_btn` has a persistent **On Click → Round1Settings.Open** binding.
The editable UI is under **Round1 Settings / Settings Overlay / Safe Area / Settings Panel**.

- The panel dims and blocks the background, pauses gameplay, and closes with X or Escape.
  Closing restores the previous time scale and keyboard selection.
- Sound controls the settings click audio; music controls the scene's added `bgm.ogg` source.
  The current gameplay scripts do not yet emit combat audio.
- Effect ON/OFF controls registered explosion and assassin lightning renderers without
  disabling damage, colliders, or effect lifetime. New decorative effects can call
  `Round1Settings.RegisterEffect(instance)` after spawning.
- VI/EN translates this settings panel. This is not whole-game localization.
- Auto Save, Level Up and Sell Lock are visibly disabled placeholders because their
  corresponding gameplay settings have not been implemented. No player-save logic is changed.
- No version bar, delete-data action, or placeholder privacy-policy link is included.
  Preferences use only `UngrownCastle.Settings.*` PlayerPrefs keys.

Rebuild the serialized UI with **Tools → Ungrown Castle → Rebuild Round1 Settings**.
This replaces the generated Settings hierarchy in Round1, so preserve custom edits first.

For a batch integration check, launch Unity with `-batchmode -projectPath <project>`
and `-executeMethod Round1SettingsVerification.Run` (without `-quit`). The check exits
Unity when complete, restores previous settings preferences, and writes its report and
preview image to `Logs/settings-verification.txt` and `Logs/settings-preview.png`.

