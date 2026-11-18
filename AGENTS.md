# Game development instructions

- Unity 2022.3.62f3c1 (China release), the team version confirmed by the owner on 2026-11-17. Preserve this exact version and committed .meta GUIDs; do not upgrade to Unity 6.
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
- **Criteria screenshots stay local (owner decision 2026-11-18).** Screenshots used as evidence for a criterion — UI captures, layout comparisons, before/after shots — must not go into git. Write them to the sibling `outputs/` folder, judge them locally, then let the owner confirm the result by eye. Git records only the textual verdict: which criterion, pass or fail, which local file was inspected, and the date. Never add a judging screenshot to a commit, to a `docs/milestones/**/evidence/` folder, or to a release artifact; the repository keeps the conclusion, not the image.
