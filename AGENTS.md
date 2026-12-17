# AI developer rules
- Preserve main and original web repositories; work on reviewable feature branches.
- Unity version 6000.7.0f1, URP. Do not silently migrate packages or mutate existing saved template scenes.
- Validate clean import, compile, Play and actual device build before claiming success; label static checks only.
- Commit Assets/.meta, Packages and ProjectSettings; do not commit Library, Temp, Logs, UserSettings or builds. Keep binary assets in LFS with provenance and permission.
- Never paste credentials into source or logs. Keep preview package ID distinct from existing apps.
- Build001 is a vertical slice, not a finished game. Prefer complete tested features over map/roster size.
- Read README and keep changelog updated as later phases land.
