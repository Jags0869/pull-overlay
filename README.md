<img src="assets/logo.png" width="80" alt="Pull pixel fish">

# Pull | Krillion cheat word guesser

**Pull is a cheat word guesser for [Krillion](https://krillion.io).** It gives you answers during live play. The Windows overlay reads the question on your screen, looks up past results and asks OpenAI for up to 30 guesses. It estimates which words will score highest and can hide answers you or another player already used. Click a word to copy it.

![Pull showing a sample country question and three columns of answers](assets/demo.png)

**Rarity is an estimate.** Pull combines model scores with English word frequencies. It has no access to the game's answer keys. Saved results use the recorded tier instead. This is an independent project.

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

Pull strips the category number and “Any answer passes the puffer” before comparing questions, looking up past results or asking OpenAI. If the scan contains only those labels, it skips the request.

The overlay remembers its size, position, capture rectangle and Auto scan setting. The capture rectangle uses fixed screen coordinates. Select it again if you move the game. If F8 is taken by another app, use **Scan**.

**Auto scan resumes on launch** when the saved area and key are available. It can send text from other windows occupying that rectangle. Turn it off or press **Stop** before switching to private content. Each new question can incur API charges.

## Stats and leaderboard

Click **Stats** at the bottom of the overlay or visit the [live leaderboard](https://pull-community-answers.dosanjhjagsharn872.chatgpt.site).

- **Community** counts all distinct questions and question–answer pairs, including disputed tiers. Multiple people voting on the same pair only add one answer.
- **Your votes** counts unique questions and answers accepted from this Windows installation since version 1.6.0. It survives restarts and clearing local answer history. It cannot recover votes sent before receipt tracking began.
- **Leaderboard** ranks the top 100 public contributors by unique answers. Ties share a rank. Pull automatically registers a random nickname on your first online launch unless you previously left. Existing names are preserved. The public board shows your nickname, rank and counts once you contribute and qualify for the top 100. New profiles start with future contributions only.
- **Rename** under **Settings → Public nickname → Save**. Use 3–18 letters (A–Z), numbers or underscores. A rename preserves your rank. No account is needed.
- **Stats → Leave** removes your public profile without deleting votes and prevents automatic rejoining. Use **Rejoin** in Settings to start again. Your local counts can be higher than your ranked counts.
- **Refresh** updates the live counts and ranking. The website refreshes once a minute. These are contribution counts, not verified game scores.

## Shared answers

Pull downloads the [community results](https://pull-community-answers.dosanjhjagsharn872.chatgpt.site/api/v1/answers) when it opens and every ten minutes. Use **Settings → Sync community** for a fresh copy. Teal marks your own records and purple marks community reports. Hover to see votes. Pull prefers your saved results, then community answers, then AI guesses.

### Automatic contributions

**Auto-contribute is checked by default** on the first sharing screen. Uncheck it before continuing to opt out. Pull remembers your choice and respects earlier opt-outs, including a disabled played-word reader. Leaving it checked enables the played-word reader. Change either setting in Settings. Select the question area and use F8 or Auto scan. No GitHub account, form or per-round submission is needed.

Pull votes only when it sees a matching suggested answer with a tier or qualifying score twice for the same scanned question. It does not upload old history, typed prompts, unplayed guesses or screenshots. A vote contains the public answer, tier, a fingerprint of the question and an installation-specific code that changes with the question. A known question can be matched to its fingerprint. Read [the data guide](API.md#community-data) before enabling it.

Each installation counts once for an answer on a given question. A later observation can update its vote. Tiers need a strict majority. A single vote can appear and a tie hides the result. Screen recognition can be wrong and independent installations are not verified players.

Turn off Auto-contribute to stop new contributions. Previously shared votes may remain. The [community service](community/service) replaces the old GitHub issue submission process.

## Answer history and played words

Open **Settings** to see the running version or **Check for updates**. If it finds a newer signed overlay, reopen Pull to use it.

**History** shows saved question, answer, tier and source. Enter a question and an answer, pick the actual tier and click **Save result**. You can also right-click a suggestion to save a tier or hide it for the round. Manual corrections take precedence over later OCR. Select an entry in History to edit its tier or forget it.

When a question repeats, saved answers appear first with a tinted background. Matching ignores capitalization and most punctuation. Pull fills remaining spaces with estimates. It never saves model predictions as game results. Your personal history starts empty. Shared results are stored separately.

Enable **Settings → Hide played answers** and close Settings. Pull reads the full monitor containing the selected area about once a second while a question is active. It masks its own window and the question area. For a typed question without a saved crop it uses the overlay monitor. **Stop** stops both readers. Keep the results visible and avoid covering them with Pull.

- Recognized plays from any player hide matching suggestions without moving other answers. **History → Show hidden words** undoes false matches. A new question or F8 resets round filtering.
- Visible answer and tier combinations can be saved automatically. Plain played words can be hidden without assigning a tier. Some formats require two matching frames. OCR can miss short-lived results or read unrelated on-screen text as plays. Check the Screen entries in History and correct them as needed.
- Full-monitor OCR is local. The overlay never sends full-screen images or board OCR to the model. See [data handling](API.md).

## Build from source

Use a Windows desktop session with PowerShell, the 64-bit .NET Framework compiler and Windows Runtime metadata. The build uses the included assets and requires no API key.

```powershell
git clone https://github.com/Jags0869/pull-overlay.git
cd pull-overlay
.\build.ps1
.\work\Pull.exe
```

The build runs offline checks for OCR, duplicate questions, ranking, stable answer slots and layout scaling. Generated files stay under `work/`. [Pull.cs](src/Pull.cs) contains the overlay and self-tests. [Launcher.cs](src/Launcher.cs) loads the embedded app or a locally installed update.

## Automatic updates

**Already using 1.0 or 1.1?** Download [Pull.exe](https://github.com/Jags0869/pull-overlay/releases/latest/download/Pull.exe) once and replace the old launcher. Those builds have no online update check. Your existing settings are retained.

On each normal launch, Pull checks the latest stable GitHub release. A newer overlay is downloaded, verified and loaded on that same launch. The launcher remains in place. You can start the bundled build without networking or cached updates using `Pull.exe --offline` (this skips the updater only, not API requests by the overlay).

- The launcher requests only public GitHub assets. No API key, question text or screen data goes to GitHub. GitHub receives normal network request information.
- The updater verifies a signed version and SHA-256 digest using the bundled public key. It ignores older releases. The Windows executable itself is not Authenticode-signed.
- If GitHub is unavailable or verification fails, Pull uses the last valid cached version or the built-in overlay. The check times out after four seconds and a new package download has a separate 30-second limit.
- The cache and last check result are in `%LOCALAPPDATA%\PullOverlay\verified.pack` and `update-status.txt`. Old unsigned local packages are ignored. Launcher changes, including a new verification key, require replacing Pull.exe.

### Publishing updates

The maintainer updates AppVersion in src/History.cs and both version attributes in `src/Launcher.cs`, runs `.\build.ps1`, then `.\sign-release.ps1` and `.\test-updates.ps1`. The signing script requires the original Windows user key. It is not in the repository. Publish the three files from `work` (Pull.exe, Pull.package, Pull.update) together as a stable release tagged vMAJOR.MINOR.PATCH. Keep the release URL and asset names unchanged. Run `.\test-updates.ps1 -Live` to verify the public download. The live check uses a separate test cache and does not launch the downloaded app.

Run `icon.ps1` to regenerate the logo and multi-size Windows icon from the pixel design.

## Included assets

- [VT323](https://github.com/google/fonts/tree/main/ofl/vt323) under the [SIL Open Font License](assets/OFL.txt).
- The first 200,000 entries from Hermit Dave's English 2018 FrequencyWords list under [CC BY-SA 4.0](assets/FrequencyWords.txt).
