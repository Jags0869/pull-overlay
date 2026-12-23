# Pull vote service

The production worker routes /api/v1 requests to the handler in [answers.ts](answers.ts) with a Cloudflare D1 binding named DB. The migration in this directory creates its tables. Deploy the handler with your own DB binding to self-host it, then change the Service constant in [AutoShare.cs](../../src/AutoShare.cs). The app reads the same public snapshot for every player.

See [API.md](../../API.md#community-data) for the format and privacy details. The sibling aggregate.mjs and GitHub Actions workflow are retained for older 1.4 clients only.
