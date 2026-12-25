# Contributing to OpenSimJack

## Before submitting changes

Submit only work you are authorized to license. By submitting an original contribution for inclusion, you offer it under **GPL-3.0-only** with the [SimHub linking exception](SIMHUB-EXCEPTION.md). You retain your copyright. Identify any third-party material, its origin and its license separately. Flag any uncertainty before requesting a merge.

Preserve existing notices and add your own attribution where appropriate. For a new C# file, use the project's three-line header with the correct author and year. Keep the date and a description of substantial changes in the submission and preserve applicable modification notices in distributed versions.

## Testing

1. Use synthetic reports for protocol changes.
2. Add a regression test for each fix. For USB writes, check device identity, firmware, CRC, cancellation, timeouts and readback. Never retry an unconfirmed write automatically.
3. For UI changes, exercise all six languages and the narrow layout. Check navigation with unsaved edits and reconnection after physical signal loss.
4. State which tests you ran and whether any physical device was involved. Distinguish simulated results from hardware observations.

## Reporting problems

Use [Discord](https://discord.gg/2UTfEWSp27) for support. Choose #help for questions, #bug-reporting for reproducible problems and #feature-requests for proposals.

Include the plugin and SimHub versions, controller revision, firmware, expected behavior and reproduction steps. Remove serial numbers, personal paths and profile names from attachments. Do not upload raw USB captures or backups to a public issue. Verify the contents of diagnostic archives before sharing.

For a fork, review the [branding policy](TRADEMARKS.md). For release packaging, review [third-party notices](THIRD-PARTY-NOTICES.md).
