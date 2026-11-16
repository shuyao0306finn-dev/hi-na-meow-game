# Game development instructions

- Unity 2022.3.62f3c1. Preserve the project version and committed .meta GUIDs. (Owner instruction 2026-11-16: the project moved from 6000.3.28f1 to the owner's local 2022.3.62f3c1. The version line is superseded; the .meta GUID rule still holds.)
- `Packages/manifest.json` is trimmed to what 2022.3 can resolve. `com.unity.multiplayer.center`, `com.unity.modules.accessibility`, `com.unity.modules.adaptiveperformance`, and `com.unity.modules.vectorgraphics` were removed on 2026-11-16 because 2022.3.62f3c1 reports them as missing packages and the editor refuses to open the project. Do not re-add them without a resolving version.
- Current approved design: 拉拉完整策划 v1.3, 2026-11-16. The prototype covers the first potato pancake order only. Do not present planned features as implemented.
- Latest user playtest corrections override the original v1.3 here: a cooked cake exits the pan into the player's hand; loose cakes can be put on tables or the floor, but filling and folding require a white plate. All non-baking processing takes 2 seconds (latest user follow-up after v0.2 playtest). Baking stages remain 8 seconds each. Follow Docs/试玩反馈修订_v0.2.md and Docs/试玩反馈修订_v0.2.1.md.
- The old fixed co-creation partner and compensation event chain are cancelled. Do not restore them.
- Keep the game separate from the React/Netlify collaboration website and original handoff files.
- Record test parameters as provisional. Do not silently change confirmed controls or expand scope.
- Geometry is temporary and code-generated. When replacing art, preserve model rules, hand anchors, selection, and collision behavior; verify in game.
- Validate relevant changes in Unity runtime and standalone player. Report automated checks separately from human playtesting.
- Never commit Library, Temp, Logs, UserSettings, builds, credentials, or machine account data.
- Build output goes to the sibling outputs folder. Do not change the production website.
