# Delivery plan

| Stage | Status | Review criteria |
|---|---|---|
| M0 | Complete | Requirements and architecture planned. |
| M1 | Complete | Foundation checks below and owner approval. |
| M2 | Complete | Authentication and role authorization verified. |
| M3 | Complete | Database design and semester catalog support search, sorting and prerequisite definitions. |
| M4 | Complete | Server checks completions and accepts or rejects registration requests with feedback. |
| M5 | Complete | Students manage registrations and administrators review and decide requests. |
| M6 | Complete | All 16 requirements verified, security reviewed and local Version 1.0 prepared. |
| M7 | Complete | Same-origin JSON API, progressively enhanced catalog, dashboard summaries and verified technical comparisons. |
| M8 | Complete | Version 2.0 passed regression testing and owner review for local demonstration. |
| M9 | Planned | Rehearse the demo and technical walkthrough. |

## M1 review gate

See [verification evidence](TESTING.md). Both projects must restore and build, the local EF CLI must run and the HTTP test must pass. Verify isolated PostgreSQL health and a real application query, trusted local HTTPS, rendered preview and local assets. Review docs, Git exclusions, credential handling and isolation. Confirm no later functionality was introduced. Owner approved M1 on December 9, 2026.

## M2 review gate

Review R01 and R13 against the [M2 verification evidence](TESTING.md#m2-evidence---december-10-2026). The development database has the Identity migration and five fictional accounts. Owner approved M2 on December 10, 2026.

## M3 review gate

Review R03 through R06 against the [M3 verification evidence](TESTING.md#m3-evidence---december-10-2026). The additive migration and repeatable seed have been verified on the existing development database. Review the student catalog at desktop and narrow widths. Owner approved M3 on December 10, 2026.

## M4 review gate

Review R02 and R07 through R09 against the [M4 verification evidence](TESTING.md#m4-evidence---december-10-2026). Review single and mixed submissions, prerequisite feedback, persistence, and duplicate protection. Owner approved M4 on December 10, 2026.

## M5 review gate

Review R10, R11, R12, R14, R15 and R16 against the [M5 verification evidence](TESTING.md#m5-evidence---december-10-2026). Use the [disposable database rehearsal](DEMO.md#rehearse-in-a-disposable-database) to review enrollment, student management and administrator decisions. Owner approved M5 on December 10, 2026.

## M6 review gate

Review the [requirements matrix](REQUIREMENTS.md), [verification evidence](TESTING.md), [security review](SECURITY-REVIEW.md), [rehearsal](DEMO.md) and [release notes](RELEASE-NOTES.md). Owner approved M6 on December 14, 2026.

## M7 review gate

Owner authorized development on December 14, 2026. Review the [API contract](API.md), [technical comparisons](TECHNICAL-COMPARISONS.md), [M7 test evidence](TESTING.md#m7-evidence---december-14-2026) and [browser rehearsal](DEMO.md#version-20-rehearsal). Owner approved M7 on December 16, 2026.

## M8 review gate

The owner approved M8 and Version 2.0 on December 16, 2026, for local demonstration and independent technical review. All 91 tests passed in both Debug and Release. The owner also rehearsed the registration workflow in a disposable database and confirmed that the development data was unchanged.

See the [M8 regression results](TESTING.md#m8-evidence---december-16-2026), [independent owner verification](TESTING.md#independent-m8-owner-verification---december-16-2026) and [Version 2.0 release notes](RELEASE-NOTES.md). M9 remains planned.
