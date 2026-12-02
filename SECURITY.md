# Security

## Reporting a problem

Report a security problem **privately**, never in a public issue: on GitHub, the repository's **Security** tab ->
**Report a vulnerability** (GitHub's private vulnerability reporting, switched on for this repository).
Say what an attacker could do, how, and on which
version; a proof of concept helps. You'll get an answer there, and the fix is released before the details are made
public.

What counts: anything that lets someone who isn't the player run code, read or change files, or take over a game
through Works itself: the start files and the launcher, the patching library, update checks, the Steam / GOG helper, mod
loading, the mods screen and profiles.

## What to know

- **Mods are code.** A Works mod is a .NET DLL that runs with the game's full rights, like a BepInEx plugin or an
  SMAPI mod: Works doesn't sandbox it and can't. Install mods only from people you trust. A malicious mod is a problem
  to report to where it was published (and to us if Works made it worse, e.g. by loading something it shouldn't).
- **Update checks** (Works' own and each mod's `updateKeys`; `UpdateChecks=0` in `UnderRailWorks\config\UnderRailWorks.ini` turns them off)
  only read release information from GitHub or Nexus, naming nothing about the player; nothing is downloaded or run.
- **Co-op networking is unreleased.** The Co-op mod (`mods/Coop`) connects games directly or through a store lobby and
  is still in development: it trusts the other players in the session and is not ready for games with strangers. It is
  not part of any release yet; reports about it are welcome all the same.
- Supported versions: the latest release. Fixes aren't backported to older ones.
