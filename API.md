# OpenAI API guide

## Connect your account

1. [Create a project key](https://platform.openai.com/api-keys) and check [API billing](https://platform.openai.com/settings/organization/billing/overview). Review [current model pricing](https://developers.openai.com/api/docs/models/gpt-4.1-mini) before enabling Auto scan.
2. Paste the key alone in **Settings**. Pull saves it automatically for the current Windows user. **Verify** checks model access. A successful check does not guarantee available quota for generation.
3. Try **Ask** with a short question. View usage in the [API dashboard](https://platform.openai.com/usage).

You can also supply `OPENAI_API_KEY` in the process environment before startup. The saved key takes precedence. **Forget key** removes the saved value and disables environment fallback on this account. It does not revoke the key on OpenAI or modify the environment variable.

## Requests

Pull connects directly to `https://api.openai.com` using a bearer token. There is no separate Pull server. Each user supplies their own key.

| Action | Method and path | Details |
| --- | --- | --- |
| Verify | [GET /v1/models/gpt-4.1-mini](https://developers.openai.com/api/reference/resources/models/methods/retrieve) | Reads model metadata. No question is sent. |
| Ask, Scan, Auto scan | [POST /v1/chat/completions](https://developers.openai.com/api/reference/resources/chat/subresources/completions/methods/create) | Sends a fixed ranking instruction and the typed or recognized question. |

For generation, Pull uses `gpt-4.1-mini`, streaming, temperature 0.25 and a 900-token output limit. It asks for one answer per line in the form `score|type|answer`, for example `92|E|Tuvalu`. W denotes a word and E an entity. The model estimates rarity from 0 to 100. The client parses streamed text, removes duplicates, adjusts scores using local word frequencies and assigns each entry to the nearest available slot. Fewer than 30 answers can appear.

Windows OCR runs locally. The app sends recognized text to OpenAI, never the screenshot. Auto scan checks for two matching readings and filters minor text changes. Use F8 to force a fresh request if a similar question is skipped. Stop cancels the local request but usage may already have accrued.

## Privacy and troubleshooting

The key is stored under `HKCU\Software\PullOverlay` using Windows DPAPI for the current user. Other software running as that user could decrypt it. Position, size, scan area and Auto scan preference are ordinary registry settings. Keep keys, registry exports and unredacted screenshots out of issues and commits. [Rotate exposed keys](https://help.openai.com/en/articles/5112595-best-practices-for-api-key-safety).

| Symptom | What to check |
| --- | --- |
| 401 | Check that the full active key was pasted without a prefix. |
| 403 or 404 | Check project permissions and model availability. A restricted key may lack model-read permission for Verify. |
| 429 | Check quota, billing and rate limits before retrying. |
| No detected text | Check your Windows OCR language, the crop and whether another window covers the question. |
| Connection timeout | Check connectivity to the OpenAI API, proxy settings and service status. |

## Tier estimation

After the local frequency adjustment, scores below 25 predict Plankton, 25 to below 52 predict Schooler, 52 to below 78 predict Rare and 78 or higher predict Deep Cut. These boundaries are Pull heuristics. The model can append an optional fourth field, C for a popular clever guess or G for a distinctive standout. C predicts Too Clever. G predicts One in a Krillion only for the first qualifying candidate with an adjusted score of at least 65. Neither special tier is required. No game server data is queried.

## Local history and screen filtering

The optional played-word reader uses Windows OCR on the game monitor. It processes frames in memory and does not upload them. Only the typed or selected question goes to OpenAI for suggestions. A crop containing unrelated text can still send that text as a question. Disable scanning before switching to private content.

Pull stores result records in `%LOCALAPPDATA%\PullOverlay\results.dat` encrypted with Windows DPAPI. Records contain a question, answer, tier and whether the entry was saved manually. No screenshots or complete OCR transcripts are stored. OCR can mistake unrelated visible words for an answer. Use History to remove incorrect records, or close Pull and delete that file to clear all results. Private history stays on your PC unless you choose specific records to share. The setting for the played-word reader is stored under the same registry key as the other preferences.

Manual update checks contact the public GitHub release URLs using the same signature verification as startup checks. They do not use your OpenAI key.

## Community data

Pull periodically downloads the same public JSON file for every user from `raw.githubusercontent.com/Jags0869/pull-overlay/community/answers.json`. The last good copy is cached in `%LOCALAPPDATA%\PullOverlay\community.json`. It is public, separate from your encrypted history and available offline. The download does not contain your question in the URL or use any API keys. GitHub receives normal network request metadata.

Sharing is optional. **History → Share selected** copies chosen results to the clipboard and opens GitHub with a fixed issue title. You must paste and submit the public report yourself. Clipboard history or synchronization may retain copied data. Never include secrets, screen captures or private text. The GitHub workflow counts votes by account and publishes aggregate records. It does not add contributor identities to the JSON file. See the [contribution guide](README.md#contribute-a-result).
