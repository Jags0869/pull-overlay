<img src="assets/logo.png" width="80" alt="Pull pixel fish">

# Pull

A resizable, always-on-top Windows overlay for [Krillion](https://krillion.io). Pull reads a selected screen area with Windows OCR and asks OpenAI for up to 30 suggestions. Answers appear as they arrive and stay in their original slots. Click one to copy it.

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

The overlay remembers its size, position, capture rectangle and Auto scan setting. The capture rectangle uses fixed screen coordinates. Select it again if you move the game. If F8 is taken by another app, use **Scan**.

**Auto scan resumes on launch** when the saved area and key are available. It can send text from other windows occupying that rectangle. Turn it off or press **Stop** before switching to private content. Each new question can incur API charges.

## Shared answers

Every copy downloads the public [community database](https://github.com/Jags0869/pull-overlay/blob/community/answers.json) at startup and every ten minutes. **Settings → Sync community** refreshes it on demand. No login is needed to read it. Pull searches the downloaded data locally, so GitHub does not receive your current game question during lookup.

Teal backgrounds mark personal results and purple backgrounds mark community results. Hover to see the vote count. Local records take precedence. Community answers come before AI guesses, and answers with multiple agreeing contributors get priority. A single report can be wrong. These are player reports, not official game data.

### Contribute a result

1. Save a tier you saw in the game. Check the question, spelling and tier in **History**. Never submit guesses or personal information.
2. Select up to ten saved rows using Ctrl or Shift and choose **Share selected**. Review every line. Confirm to copy just those rows to the clipboard and open a new GitHub issue.
3. Sign in to GitHub and paste into the description. Keep the title **[Pull] Answer report** and the code block intact. Submit the issue and leave it open. Your report and GitHub username will be public.
4. GitHub Actions updates the shared list. Allow a few minutes for processing and caching. You can edit your issue to correct a result or close it to withdraw your votes. Closing an issue does not erase its public history, older snapshots or cached copies.

Each GitHub account gets one vote per normalized question and answer. The highest-numbered open report from that account wins. A tier must have more than half of the votes. Ties are omitted. Closed reports and reports labeled `invalid` or `spam` are excluded. The public snapshot includes only questions, answers, tiers and counts.

See [community/aggregate.mjs](community/aggregate.mjs) and the [workflow](.github/workflows/community.yml). Run `node community/aggregate.mjs --test` for the aggregation tests. Use the workflow dispatch button on main to rebuild the data if a run fails.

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

The maintainer increments both version attributes in `src/Launcher.cs`, runs `.\build.ps1`, then `.\sign-release.ps1` and `.\test-updates.ps1`. The signing script requires the original Windows user key. It is not in the repository. Publish the three files from `work` (Pull.exe, Pull.package, Pull.update) together as a stable release tagged vMAJOR.MINOR.PATCH. Keep the release URL and asset names unchanged. Run `.\test-updates.ps1 -Live` to verify the public download. The live check uses a separate test cache and does not launch the downloaded app.

Run `icon.ps1` to regenerate the logo and multi-size Windows icon from the pixel design.

## Included assets

- [VT323](https://github.com/google/fonts/tree/main/ofl/vt323) under the [SIL Open Font License](assets/OFL.txt).
- The first 200,000 entries from Hermit Dave's English 2018 FrequencyWords list under [CC BY-SA 4.0](assets/FrequencyWords.txt).
