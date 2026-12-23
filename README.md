<img src="assets/logo.png" width="80" alt="Pull pixel fish">

# Pull

A resizable, always-on-top Windows overlay for [Krillion](https://krillion.io). Pull reads a selected screen area with Windows OCR and asks OpenAI for up to 30 suggestions. Answers appear as they arrive and stay in their original slots. Click one to copy it.

![Pull showing a sample country question and three columns of answers](assets/demo.png)

**Rarity is an estimate.** Pull combines model scores with English word frequencies. It has no access to the game's answer keys or official rankings. This is an independent project.

## Estimated tiers

The colored number beside each answer is the predicted point value. Hover for its full name and tier. A slot stays fixed even when later suggestions have similar scores.

| Tier | Points |
| --- | ---: |
| Plankton | 10 |
| Too Clever | 15 |
| Schooler | 30 |
| Rare | 60 |
| Deep Cut | 85 |
| One in a Krillion | 100 |

[Krillion's FAQ](https://krillion.io/faq) explains why the standout can be less obscure than a Deep Cut. Pull uses the [reported point values](https://www.krillionanswers.io/tiers) with a local estimate described in [API.md](API.md).

## Start playing

1. On 64-bit Windows with the .NET Framework 4.8 and an installed Windows OCR language, [download Pull.exe](https://github.com/Jags0869/pull-overlay/releases/latest) or build it below.
2. Open **Settings**. Choose **Demo** to try the interface offline, or enter your own [OpenAI API key](https://platform.openai.com/api-keys) and click **Verify**. See [API setup and costs](API.md).
3. Open the game. Click **Select area** and drag around only the question. Keep the overlay outside that rectangle.
4. Press **F8** to read the screen once, or turn on **Auto scan** to check for changed questions. You can also type a question and click **Ask**.
5. Drag any window edge or corner to resize. The font follows the smaller of the width and height scale factors. Drag a corner diagonally to enlarge both together.

The overlay remembers its size, position, capture rectangle and Auto scan setting. The capture rectangle uses fixed screen coordinates. Select it again if you move the game. If F8 is taken by another app, use **Scan**.

**Auto scan resumes on launch** when the saved area and key are available. It can send text from other windows occupying that rectangle. Turn it off or press **Stop** before switching to private content. Each new question can incur API charges.

## Build from source

Use a Windows desktop session with PowerShell, the 64-bit .NET Framework compiler and Windows Runtime metadata. The build uses the included assets and requires no API key.

```powershell
git clone https://github.com/Jags0869/pull-overlay.git
cd pull-overlay
.\build.ps1
.\work\Pull.exe
```

The build runs offline checks for OCR, duplicate questions, ranking, stable answer slots and layout scaling. Generated files stay under `work/`. [Pull.cs](src/Pull.cs) contains the overlay and self-tests. [Launcher.cs](src/Launcher.cs) loads the embedded app or a locally installed update.

To update existing launchers on your Windows account, run `.\build.ps1 -UpdateLocal` from a trusted checkout and reopen Pull. The launcher prioritizes the local package in `%LOCALAPPDATA%\PullOverlay\current.pack`. It does not fetch releases from the internet. To return to the embedded build, close Pull and rename that package. The launcher falls back to the built-in version if it cannot read the package.

Run `icon.ps1` to regenerate the logo and multi-size Windows icon from the pixel design.

## Included assets

- [VT323](https://github.com/google/fonts/tree/main/ofl/vt323) under the [SIL Open Font License](assets/OFL.txt).
- The first 200,000 entries from Hermit Dave's English 2018 FrequencyWords list under [CC BY-SA 4.0](assets/FrequencyWords.txt).
