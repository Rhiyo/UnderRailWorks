---
name: works-review
description: Run an independent, read-only review of the whole of UnderRailWorks before a release (or when the owner asks for a fresh look) - reviewers per area (install method, API design, interop with BepInEx/Harmony mods, docs and developer experience, runtime code, testing, mods and mod managers, agent and contributor files) given the code, not a summary, writing evidenced findings with severities, then one verified report for the owner. Use when asked for a review, an audit, "a fresh pair of eyes", or the pre-release review; for the API-only design review, the works-api-change skill's last section is enough.
---

# The pre-release review

Run before each Works release (and whenever the owner asks). The first one, before 0.0.1, found what shaped that
release (the install layout, versioning, the hooks' contract, the loader's rules, the agent files). The reviewers must
not be anchored on the author's view: give them the code and this brief, never a list of "what changed" or your
conclusions.

## Set up

1. **Freeze the code**: a detached worktree of the commit to review, outside the repo
   (`git worktree add --detach <scratch>/review-src <commit>`), so edits on main don't move the line numbers. All
   `path:line` references are to it; note the commit in the report.
2. **A findings folder** outside the repo (any folder of yours, e.g. `<notes folder>/review-<date>/`), one file per
   area plus `REPORT.md`.
3. **Nothing may run the game** during the review if another job is testing (the reviewers are read-only anyway).
4. One reviewer agent per area (below), all given the **brief** (next section) plus their area and file name. Use a
   model that didn't write the code when there is one. Run them in parallel; they only read.

## The brief for every reviewer

Copy this, filling in the brackets:

> UnderRailWorks ("Works") is a mod framework, mod loader and mod manager for the game UnderRail (Styg; .NET 4 / XNA,
> obfuscated, Steam + GOG; runs under Proton on Linux). Works runs the game 64-bit on FNA under .NET 10, patches it
> with Cecil when it builds the patched game and with Harmony at run time, and offers a public API
> (`namespace UnderRailWorks`, src/Runtime) to mods. Goals the owner states:
> - a framework OTHER mod makers will use (not just the owner's own mods), plus mod loading and mod managing;
> - listed on Thunderstore and working with its mod managers (r2modman, Gale);
> - supporting mods made for BepInEx and/or using Harmony directly, where possible;
> - mods that don't know about each other (Works-API mods, raw-Harmony mods, current and future) working together;
> - releasing now must not cause problems later (API stability, save compatibility, install method, naming);
> - Works stays general: nothing in it is shaped by one mod (API-RULES.md, "General, not shaped by one mod").
>   Flag members, defaults, wording, test commands or always-on behaviour that only the Co-op mod could want, and
>   any mod reaching into Works' non-public members.
>
> You are an independent, critical reviewer. Find real problems, risks, gaps and questionable decisions in YOUR
> area ([area]), and say what is solid. Do not assume the docs' claims are true: check them against the code.
>
> **The code**: [frozen copy path] (commit [hash]). Start with README.md, AGENTS.md, DECISIONS.md, API-RULES.md,
> then your area's code. [If you keep background notes outside the repo: "Background notes may exist in [notes
> folder]; form your own view from the code first." Otherwise leave this sentence out.]
>
> **Rules**: READ ONLY. Change nothing anywhere except your findings file. No git commands that change state, no
> builds, never start the game or a test script. Keep CPU use low (reading and grep). You may use the web to compare
> with other frameworks (SMAPI, tModLoader, BepInEx, Harmony, Thunderstore / r2modman / Gale, MelonLoader, Fabric);
> never put the owner's name, email or private paths in a web request.
>
> **Write** your findings to [findings folder]/[file].md. The readers are the owner and another model that will act on
> it, neither of whom has your context. For each finding:
> - a short title and a severity: **Blocker** (don't release with this) / **High** / **Medium** / **Low** / **Idea**;
> - what is wrong or risky, concretely, with evidence: `path:line` in the frozen copy and a short quote or
>   description of the code; for comparisons, the other framework's feature and a link to its docs;
> - how you know: **read in code**, **inferred** (from what), or **not verified** (what would verify it). Never state
>   a guess as a fact;
> - a concrete failure scenario where one applies (who does what, what goes wrong);
> - what you'd recommend (short). You are not implementing anything.
>
> Also a "What is solid" section (what you checked that holds up) and "Not looked at". Ten well-evidenced findings
> beat forty vague ones; no style nits. Your final message: the 5-10 most important findings in a few lines each,
> and your file's path.

## The areas (one reviewer each)

| File | Area |
|---|---|
| A-install.md | the Mod Installation Method: start files, launcher, patched-game cache, profiles, uninstall, game updates (src/Start, src/Launcher, src/Installer); every shipped file against docs/internal/portability.md (what built it, which runtime and CPU it needs, Windows and Linux) |
| B-api-design.md | the public API as a whole: duplicates, names, events and argument objects, stability and versioning (docs/API.md, API-RULES.md, src/Runtime) |
| C-interop.md | mods that don't use Works: raw Harmony, BepInEx ports, preloader patchers, mods built for the stock game; several mods together |
| D-docs-devex.md | the published docs and the SDK: can a modder go from zero to a released mod (docs/, sdk/, examples/) |
| E-runtime-code.md | correctness of src/Runtime: threading, error isolation, hook dispatch, saves, the loader |
| F-testing.md | what the tests prove and what they miss (tests/, tools/smoketest, tools/testmods, check-release, savecheck, the release gate) |
| G-mods-manager.md | the Mods screen, mod.json, dependencies, profiles, update checks, Thunderstore packaging, the shipped mods |
| H-agent-files.md | the files that guide an agent or a new contributor (AGENTS.md, skills, CONTRIBUTING, DECISIONS, NOTES.md) |

Add an area when the project grows one (Co-op's networking and security before Co-op is released).

## After the reviewers

1. **Verify** the serious findings yourself against the code (reviewers sometimes infer). Mark each item in the
   report Checked / Reviewer / Inferred.
2. **REPORT.md**: a verdict, the blockers and highs with evidence, an order of work, and the open decisions for the
   owner, each with a recommendation. Keep the detailed area files as they are.
3. **Present it to the owner**, then one decision at a time. Don't change the API or the install method before
   they agree; record each decision in DECISIONS.md.
4. The implementation follows the normal rules (AGENTS.md); every fix gets a test so it stays fixed, and each finding
   that turns out wrong is reported with the evidence instead of "fixed".
5. Remove the frozen worktree when done (`git worktree remove`).
