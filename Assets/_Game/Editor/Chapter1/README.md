> 2026-10-22：当前只制作Level4派生1-1样板。显式构建入口为 `CuteDefense.EditorChapter1.Chapter1SampleBuilder.BuildSampleOne`，视觉/运行复核入口为 `Chapter1SampleVisualChecks.CaptureAndPlay`（batchmode，不加-quit）。仅修改既有1-1与独立Sample数据；其他四关待用户确认。下述 `BuildAll` 是旧白盒生成器，尚未迁移到原Level4布局，不能用于生成当前样板。

# MVP-CONTENT-01 handoff

Callable entries (no MenuItem):

- `CuteDefense.EditorChapter1.Chapter1ContentBuilder.BuildAll`
- `CuteDefense.EditorChapter1.Chapter1ContentBuilder.ValidateAll`
- `CuteDefense.EditorChapter1.Chapter1ContentBuilder.BuildStartMenu` (menu only)
- `CuteDefense.EditorChapter1.Chapter1ContentBuilder.PatchGeneratedUI` (existing chapter UI only; use after XR integration)

Run from `/Users/bytedance/Documents/Vibe Coding Project/Cute Defense/MengMengFangXian` with the main Agent's Unity process. The worker did **not** launch Unity or compile.

`BuildAll` requires edit mode and every open scene saved. It replaces only its generated `Assets/_Game/Data/Chapter1` assets in place (stable GUIDs), recreates `Assets/_Game/Scenes/PlayableLevels/Chapter1_1.unity` through `Chapter1_5.unity` from Level_4, edits START's chapter menu, and sets enabled Build Settings to START + the five new scenes. Previous unrelated Build Settings entries are retained disabled. Existing Level_4 and existing data are read only. Re-running overwrites generated chapter scene edits: do not rerun after manual chapter/XR scene changes without reviewing them.

START boundary: removes only the root named `Chapter1 Menu`, disables legacy StartUI components and legacy DemoWorldUI roots, then builds a standalone world-space chapter menu. It does not edit XR provider settings, rigs, packages or SDK. Main Agent should finish SDK/rig integration after generation. `BuildStartMenu` intentionally only operates on START and does not reset chapter scenes.

Authoritative input: main2191 / combat40 / enemy14 / levels74. Worker additionally fetched enemy detail sections 3 and 4 read only, both revision14, on 2026-10-22 (`/tmp/content-enemy-stats.json`, `/tmp/content-boss-stats.json`).

Data: six explicitly configured enemy definitions (100/35/35/80/100/700 HP, speed1/1.2/1.2/1.6/1/.55, radius.3/.18/.18/.22/.3/.65), ordinary capacity1 and boss6, leaks1/boss8, kills2/1/1/2/2/0; no armor or elite stats. Reuses normal/swarm/runner visuals with distinct tint and actual normalized body bounds; boss reuses enlarged normal body as a **whitebox**, not final wind-crown art. Rabbit imports the existing delivered RabbitTower.fbx and BaseColor from the external Game Assets history into the owned Chapter1 folder. The builder stops if this input is absent. Other towers clone the existing Level4 tower tree, retain follower source references, normalize visible model placement, and replace hit proxies and beam/fire anchors.

Per-level initial state: Lv1, 120 gold, 8 HP, costs100/150, non-final clear25, final clear0. Candidate timeline is exactly3/4/5/5/6 rounds, 23 rounds, 335 enemies. The player can start a wave as soon as the runtime phase owner reports it ready. Data/UI do not duplicate that state machine.

Layout: all positions LU; board scale.064. Spawn(-5,0,0), inlet pivot(-3,0,0), bridge2LU, A end(-1,0,0), B end(-3,0,2) at yaw-90. Fixed A/B each16LU (birth-to-exit20LU including entry+bridge). Only bridge points are pivot-relative; all fixed roads share physical lane0. M1 id1; M5 id5. Latest 1-3 table is followed: M5 is on B, with2LU holding lane from(-3,0,3) to(-3,0,5), capacity4, fixed bypass; no M5 in1-5. M5 serialized cooldown8 matches the state machine. 1-1 cannot operate M1 and has no B exit.

Static source checks executed by worker: balanced delimiters and metadata; authored23 waves/335 enemies; arithmetic16LU fixed routes; all intended tower slots cover their own route with no opposite-route coverage. New geometric sampling gives octopus A~7.02LU, A crocodile~6.71LU, B rabbit~5.19LU, beam total~2.56LU including its.3LU corner fringe. These differ from the historical abstract model. No timing/hits, economy outcome, successful strategy, full-project compile, runtime, Android or PICO4 result is claimed.

`ValidateAll` inspects actual saved generated scenes/data, checks build order/counts/prices/rewards/bindings/real local geometry/bridge pose/holding lane/old art references/UI/manipulation and samples actual scene tower coverage on both branches. It throws on failure and leaves START open. It does not enter play mode.

Main Agent verification still required: compile → BuildAll → ValidateAll → runtime tests and actual hit/economy recalculation, two reasonable strategies per level where possible, Android build, controller and hand acceptance independently. UI shows next groups/elements, teaching, stage/refund rules, tower special effects, upgrade/refund costs, M1/M5 occupancy/deadline/cooldown/refusals/blocked exit, pause/restart/next/win/loss/chapter end. Penguin upgrade text explicitly states next-pulse application.

Geometry rework requested by main Agent: M1 bypass now follows P→(-3,-.8)→(-1,-.8)→(-1,-1), then directly joins A continuation (road5). It no longer returns to A-end; the redundant unconditional A outlet road was removed. M5 now holds on B from(-3,3) to(-3,5), length2LU. The largest ordinary body used in1-3 has radius.22, so four bodies plus three.05 gaps require1.91LU. First-wave wind swarm speed1.2 travels the lane in1.667s, before the unchanged absolute2s deadline, leaving nominal.333s of visible waiting. ValidateAll checks actual generated lane length/body data, direct M1 bypass merge and first-wave travel<2s. Worker checked this arithmetic and the authored source topology; Unity compilation/generation/runtime waiting remain main Agent checks.

World tower selection: Chapter1UI subscribes/unsubscribes VRPointerInput.WorldClicked, resolves HitProxy.target or parent TowerSlotBinding, and highlights the existing row with “已选中”, range and special ability. Upgrade/refund selects the same tower. ValidateAll fires actual Physics.Raycast at each saved tower proxy and calls the same public handler, then asserts selection and label. Worker did not execute this Unity Physics check; controller/hand event delivery remains runtime/device validation.

UI readability patch: PatchGeneratedUI opens/saves only Chapter1_1..5, adjusts the existing Canvas to local(15,2,0), Euler(15,35,0), preserves scale.0125 and button/text sizes, adds/updates one HUD route legend (A青/B蓝), and marks 1-1 M1 as fixedA/unavailable in authored and runtime text. The full RectTransform corners must stay to the right of board X7.5 (check uses minimumX>7.6). The same layout is used by future CreateGameUI calls. This patch does not call BuildAll/CreateData/BuildLevel/BuildStartMenu, touch START, rebuild geometry or change XR components. Idempotent existing Route legend is updated in place. Main Agent must run PatchGeneratedUI and repeat perspective/device input/readability checks. Worker inspected the supplied perspective and board preview, did not launch Unity.
