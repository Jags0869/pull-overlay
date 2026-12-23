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

Pull stores result records in `%LOCALAPPDATA%\PullOverlay\results.dat` encrypted with Windows DPAPI. Records contain a question, answer, tier and whether the entry was saved manually. No screenshots or complete OCR transcripts are stored. OCR can mistake unrelated visible words for an answer. Use History to remove incorrect records, or close Pull and delete that file to clear all results. The history file stays on your PC. Optional auto-contribution sends eligible new results separately. The setting for the played-word reader is stored under the same registry key as the other preferences.

Manual update checks contact the public GitHub release URLs using the same signature verification as startup checks. They do not use your OpenAI key.

## Community data

Pull uses the [community service](https://pull-community-answers.dosanjhjagsharn872.chatgpt.site). It requires no GitHub login or OpenAI credentials. The service provider receives normal network metadata such as IP addresses.

- GET `/api/v1/answers` returns the latest majority results with a question fingerprint, public answer, tier index, agreeing votes and total votes. The last valid copy is cached in `%LOCALAPPDATA%\PullOverlay\community-v2.json`. Lookup runs locally. The server returns at most 15,000 rows.
- POST `/api/v1/vote` accepts JSON fields `question`, `answer`, `tier` and `voter`. Tiers 0 through 5 follow the order in the README. A tier of -1 withdraws that voter's record. The service validates inputs, limits requests per network and minute, and updates an existing vote for the same question, normalized answer and voter.

Auto-contribution is checked by default for players without a saved choice. Pull displays a one-time notice before sharing starts. Uncheck it to opt out, or disable it in Settings later. Previous opt-outs and disabled screen readers are respected. The reader looks for a repeated answer and tier or score. It requires a match to a suggestion and excludes manual entries. It can still misread a result. The app retries temporary failures during the session without uploading a backlog.

The question ID is SHA-256 of `pull-v1:` followed by the normalized prompt. Anyone with a candidate question can compute the same fingerprint. A random installation seed protected by Windows DPAPI produces a per-question voter code with HMAC-SHA256. The seed stays on your PC. The service stores a hash of the code and question ID, the public answer, normalized answer, tier and time. The public list excludes voter codes. Neither the screenshot nor the OpenAI key is sent to this service.

Turning off Auto-contribute stops new submissions. Deleting local history does not delete previously submitted votes. Cached copies may persist.

## Contribution statistics and optional leaderboard

GET `/api/v1/stats` returns counts for distinct questions and question–answer pairs across the entire votes table, plus up to 100 ranked nicknames and their counts. These include votes without majority agreement and are independent of the capped answers snapshot. Players tied on total answers share the same rank. The server derives rankings from stored votes, never from client-supplied point totals.

Starting with 1.6.0, accepted submissions leave a local receipt in `%LOCALAPPDATA%\PullOverlay\receipts.txt`. Each line contains a question fingerprint and a keyed digest of the normalized answer under that question. The file contains no raw answer text. Personal counts are local to this Windows installation. Removing the file loses your local count. A lost installation seed cannot be recovered from a nickname.

## Public profiles

Starting with version 1.6.1, Pull automatically registers a random nickname on first connection if no leaderboard choice exists. This works independently of Auto-contribute. Registration sends a nickname and a private token derived from the installation seed to POST `/api/v1/profile`. No Windows username or earlier vote receipts are sent. New profiles count votes submitted after registration. The leaderboard only lists profiles with contributions. Existing profiles keep their names and eligibility dates.

To change the name, use Settings → Public nickname → Save. Subsequent votes from a joined player include the profile token. The service stores a hash of it. This links the player's votes across questions. The public board shows nickname, rank and counts. Leave through Stats to delete the profile and links. Pull remembers that choice on this Windows profile. Leaving keeps the underlying votes, does not disable auto-contribution and cannot erase copies of previous public listings.
