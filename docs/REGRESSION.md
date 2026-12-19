# v1.0.0 Grand Opening candidate — regression checklist

Before installing, copy the entire AetherWardrobe config directory with FFXIV closed. Keep v0.9.7.2 as the current live index until the candidate passes. Test the exact candidate extracted from latest.zip, not a different build.

- [ ] GitHub Actions: packaging fixture tests pass, .NET storage checks pass (not skipped), build succeeds and candidate artifact exists.
- [ ] Test candidate as a dev plugin, with repository-installed copy disabled; version 1.0.0 and both chat commands work.
- [ ] Existing glamours, photos, favourites, inventory snapshots, dye favourites and shopping progress retained.
- [ ] Favourite toggle, import link, photo import, search, previous/next and restore appearance.
- [ ] Try On, both dye channels, preview selected slot/whole outfit, undo/reset.
- [ ] Companion automatic and manual import; use a deliberately invalid test export in an isolated import directory, then a valid export. Later valid export still imports. Correct invalid export and manually rescan.
- [ ] Existing gear acquisition links/native buttons, Shopping Bag add/remove, price refresh, Materia comparison, owned items/dyes, dye-only selection, acquisition checklist.
- [ ] Restart, verify persisted changes and wardrobe.json.last-good.bak created after two successful saves. Check data safely (do not intentionally corrupt the real wardrobe).
- [ ] Publish approved exact release artifact as v1.0.0, confirm public download and SHA256, then update index to candidate JSON.
- [ ] Switch back from development loading to repository installation. From v0.9.7.2, Dalamud Update offers 1.0.0. Verify saved data and features again after update and game restart.

Rollback: restore the previous live index from GitHub history and use the earlier tested release if required. Dalamud may not automatically downgrade; disable the new plugin and follow local backup/reinstall steps. Do not publish the launch announcement before tests pass.
