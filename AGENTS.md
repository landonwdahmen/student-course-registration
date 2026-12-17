# Student Course Registration

- Work in the current milestone only. Read docs/MILESTONES.md and docs/REQUIREMENTS.md before editing. M0 through M8 are owner-approved. Version 1.0 was accepted on December 14, 2026. Version 2.0 was accepted on December 16, 2026. M9 covers demo rehearsal and the technical walkthrough. Never advance or mark a milestone accepted without explicit approval.
- Keep one .NET 10 MVC app and one xUnit project. Prefer readable C#, Razor, EF Core and direct dependency injection. No generic repositories, messaging, separate frontend or speculative abstractions. Keep demo assets local.
- Implement only functionality authorized for the current milestone. Preserve the accepted Version 2.0 scope. Future enhancements require owner authorization. Update each requirement's status only when supported by implementation and verification evidence.
- Use only this repository's Compose project student-registration and service postgres. Check port 5435 and resource names before first startup. Protect all unrelated containers, networks and volumes. Never prune Docker or delete persistent data. Do not upgrade or uninstall host tools.
- Keep credentials in ignored local configuration. Never print secrets or include personal information or correspondence. Do not commit, create remotes, push or publish without explicit instruction.
- Follow README.md for setup. Run restore, build, tests and relevant local checks in docs/TESTING.md. Investigate failures, inspect Git status and update evidence and decisions before requesting review. Explain significant changes and remaining limitations.
- Use the disposable database in docs/DEMO.md for state-changing live verification. Compare the original development records and registration versions before and after rehearsal.
