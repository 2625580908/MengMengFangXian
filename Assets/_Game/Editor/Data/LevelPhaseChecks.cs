using System;
using System.Collections.Generic;
using System.Reflection;
using CuteDefense.Data;
using CuteDefense.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CuteDefense.EditorData
{
    // Run in an empty Edit Mode session with -executeMethod CuteDefense.EditorData.LevelPhaseChecks.Run.
    // Uses the production transition and economy methods; no scenes or data assets are saved.
    public static class LevelPhaseChecks
    {
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
        static void Set(object target, string field, object value) => target.GetType().GetField(field, Private).SetValue(target, value);
        static void Property(Type type, object target, string name, object value) => type.GetProperty(name).SetValue(target, value);
        static void Phase(StatusManager status, LevelPhase phase) => Property(typeof(StatusManager), status, "Phase", phase);
        static void Clear(StatusManager status) => typeof(StatusManager).GetMethod("CheckRoundClear", Private).Invoke(status, null);

        public static void Run()
        {
            if (EditorApplication.isPlaying || StatusManager.Current != null || LevelContext.Current != null || LevelStatus.EnemyBaseList.Count != 0)
                throw new InvalidOperationException("Run LevelPhaseChecks in empty Edit Mode, not a live level.");
            var assets = new List<UnityEngine.Object>();
            var scene = EditorSceneManager.NewPreviewScene();
            float scale = Time.timeScale;
            try
            {
                var root = new GameObject("LevelPhaseChecks");
                root.SetActive(false);
                SceneManager.MoveGameObjectToScene(root, scene);
                var status = root.AddComponent<StatusManager>();
                Property(typeof(StatusManager), null, "Current", status);
                Set(status, "initialized", true);
                Set(status, "preparationEndsAt", Time.time + 10f);
                LevelStatus.ResetForLevel();
                LevelStatus.TotalRound = 2;

                var rules = ScriptableObject.CreateInstance<CombatRules>(); assets.Add(rules);
                var presentation = ScriptableObject.CreateInstance<LevelPresentation>(); assets.Add(presentation);
                var definition = ScriptableObject.CreateInstance<LevelDefinition>(); assets.Add(definition);
                definition.rules = rules; definition.presentation = presentation;
                var context = root.AddComponent<LevelContext>();
                Property(typeof(LevelContext), context, "Config", new ResolvedLevelConfig(definition));
                Property(typeof(LevelContext), null, "Current", context);
                var rewards = (List<int>)typeof(LevelContext).GetField("rewards", Private).GetValue(context);
                rewards.Add(25); rewards.Add(999); // Even an authored final reward must never be paid.
                var pool = root.AddComponent<PoolManager>();
                for (int i = 0; i < 2; i++)
                {
                    var spawner = root.AddComponent<RoundSpawner>();
                    spawner.SetStatusManager(status);
                    spawner.startPoint = root.transform; spawner.poolManager = pool;
                    spawner.roundList = new RoundSpawner.RoundList { rounds = new List<RoundSpawner.Round> {
                        new RoundSpawner.Round { waves = new List<Wave>() }, new RoundSpawner.Round { waves = new List<Wave>() } } };
                    spawner.waveAllOut = true;
                    status.roundSpawners.Add(spawner);
                }
                Check(status.Phase == LevelPhase.Preparing && status.PreparationRemaining > 9.9f, "Initial ten-second preparation missing");
                status.TrySpawnARound();
                Check(LevelStatus.Round == 0 && !status.CanStartRound, "Preparation allowed early start");
                Set(status, "preparationEndsAt", Time.time - 1f);
                Check(status.CanStartRound, "Elapsed preparation should allow a manual start");
                Clear(status);
                Check(status.Phase == LevelPhase.Preparing && LevelStatus.Round == 0, "Preparation must not auto-start");

                var towerObject = new GameObject("Refund tower"); towerObject.SetActive(false);
                towerObject.transform.SetParent(root.transform);
                towerObject.AddComponent<TurretShoot>();
                var slot = towerObject.AddComponent<TowerSlotBinding>();
                var tower = ScriptableObject.CreateInstance<DirectTowerDefinition>(); assets.Add(tower);
                tower.levels = new[] {
                    new DirectStage { node = new UpgradeNode { id = "one" } },
                    new DirectStage { node = new UpgradeNode { id = "two", cost = 37 } },
                    new DirectStage { node = new UpgradeNode { id = "three", cost = 61 } } };
                var selection = new TowerSelection { definition = tower };
                slot.Initialize(new ResolvedTower(selection), "three");
                Check(slot.Level == 1 && slot.Refund == 0, "Level initialization retained levels or principal");
                LevelStatus.Money = 0; Check(!slot.TryUpgrade(), "Unaffordable upgrade accepted");
                LevelStatus.Money = 500;
                Check(slot.TryUpgrade() && slot.TryUpgrade() && !slot.TryUpgrade(), "Upgrade chain or max-level boundary failed");
                // Change current prices after purchase; refunds must come from the amounts actually paid.
                tower.levels[1].node.cost = 700; tower.levels[2].node.cost = 900;
                slot.Config = new ResolvedTower(selection);
                Check(slot.Refund == 61 && slot.TryDowngrade() && slot.Refund == 37 && slot.TryDowngrade(), "Actual-price refund stack failed");
                Check(LevelStatus.Money == 500 && !slot.TryDowngrade(), "Full refund or minimum-level boundary failed");
                tower.levels[1].node.cost = 37; tower.levels[2].node.cost = 61;
                slot.Config = new ResolvedTower(selection);

                var enemyObject = new GameObject("Unresolved enemy"); enemyObject.SetActive(false);
                enemyObject.transform.SetParent(root.transform);
                var enemy = enemyObject.AddComponent<EnemyBase>();
                enemyObject.AddComponent<PooledObjectAttachment>().SetPool(new SubPool(root.transform, enemyObject));
                LevelStatus.EnemyBaseList.Add(enemy);
                Check(!status.CanStartRound && !LevelStatus.CanRefund, "Enemy in preparation permitted start or refund");
                Phase(status, LevelPhase.Combat); LevelStatus.Round = 1;
                foreach (var spawner in status.roundSpawners) spawner.roundNum = 1;
                Time.timeScale = 0f;
                Check(!LevelStatus.CanRefund && LevelStatus.CanUpgrade && slot.TryUpgrade() && !slot.TryDowngrade(), "Paused combat permissions failed");
                int combatMoney = LevelStatus.Money;
                status.TrySpawnARound(); Clear(status);
                Check(status.Phase == LevelPhase.Combat && LevelStatus.Round == 1 && LevelStatus.Money == combatMoney, "All-out with live enemy cleared or started another round");
                Time.timeScale = 1f;
                LevelStatus.EnemyBaseList.Clear();
                status.roundSpawners[1].waveAllOut = false; Clear(status);
                Check(status.Phase == LevelPhase.Combat, "A second spawner still spawning was ignored");
                status.roundSpawners[1].waveAllOut = true; Clear(status); Clear(status);
                Check(status.Phase == LevelPhase.Preparing && LevelStatus.Money == combatMoney + 25, "Global clear reward not exactly once");
                Check(status.PreparationRemaining > 9.9f && !status.CanStartRound && slot.TryDowngrade(), "Inter-round preparation or refund missing");
                Check(LevelStatus.Money == 525 && slot.Level == 1, "Combat purchase failed full refund after clear");
                Check(slot.TryUpgrade(), "Reinvestment failed");
                slot.Initialize(new ResolvedTower(selection), "three");
                Check(slot.Level == 1 && slot.Refund == 0 && !slot.TryDowngrade(), "Reinitialize retained old investment");

                Phase(status, LevelPhase.Combat); LevelStatus.Round = 2;
                int finalMoney = LevelStatus.Money;
                LevelStatus.EnemyBaseList.Add(enemy); Clear(status);
                Check(status.Phase == LevelPhase.Combat, "Final wave won before full clear");
                LevelStatus.Lives = 1; enemy.value = 71; enemy.deathCount = 1;
                enemy.EndPath(); Clear(status);
                Check(LevelStatus.Lives == 0 && LevelStatus.Money == finalMoney && !LevelStatus.EnemyBaseList.Contains(enemy), "Leak awarded kill gold or failed to deduct lives");
                Check(status.Phase == LevelPhase.Lost && !LevelStatus.CanUpgrade && !LevelStatus.CanRefund && !status.CanStartRound, "Loss allowed victory or new operations");
                status.TrySpawnARound();
                Check(LevelStatus.Round == 2 && !slot.TryUpgrade() && LevelStatus.Money == finalMoney, "Loss accepted new spending or start");
                LevelStatus.Die = false; LevelStatus.Lives = 1; Phase(status, LevelPhase.Combat);
                Clear(status); Clear(status);
                Check(status.Phase == LevelPhase.Won && LevelStatus.Money == finalMoney, "Surviving final clear did not win exactly once with zero clear reward");
                Check(!LevelStatus.CanUpgrade && !LevelStatus.CanRefund && !status.CanStartRound, "Victory accepted new operations");
                Debug.Log("PASS LevelPhaseChecks: preparation, two-spawner full clear, paused combat, exact-price refunds, single reward, final survival and terminal permissions.");
            }
            finally
            {
                Property(typeof(StatusManager), null, "Current", null);
                Property(typeof(LevelContext), null, "Current", null);
                LevelStatus.ResetForLevel(); Time.timeScale = scale;
                EditorSceneManager.ClosePreviewScene(scene);
                foreach (var asset in assets) UnityEngine.Object.DestroyImmediate(asset);
            }
        }
    }
}
