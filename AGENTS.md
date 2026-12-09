# Student Course Registration

- Work in the current milestone only. Read docs/MILESTONES.md and docs/REQUIREMENTS.md before editing. M1 was accepted on December 9, 2026. Never advance or mark a milestone accepted without explicit approval.
- Keep one .NET 10 MVC app and one xUnit project. Prefer readable C#, Razor, EF Core and direct dependency injection. No generic repositories, messaging, separate frontend or speculative abstractions. Keep demo assets local.
- Implement only functionality authorized for the current milestone. Defer Version 2 features until the core release is accepted. Future design notes are proposals. Update each requirement's status only when supported by implementation and verification evidence.
- Use only this repository's Compose project student-registration and service postgres. Check port 5435 and resource names before first startup. Protect all unrelated containers, networks and volumes, including SupportOps AI, Boiler Room Workflow Designer and Brookings Activity Center Management System. Never prune Docker or delete persistent data. Do not upgrade or uninstall host tools.
- Keep credentials in ignored local configuration. Never print secrets or include personal information or correspondence. Do not commit, create remotes, push or publish without explicit instruction.
- Follow README.md for setup. Run restore, build, tests and relevant local checks in docs/TESTING.md. Investigate failures, inspect Git status and update evidence and decisions before requesting review. Explain significant changes and remaining limitations.
