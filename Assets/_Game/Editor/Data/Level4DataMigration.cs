// Historical/developer-only tool: intentionally has no MenuItem registration.
// See Docs/Engineering/Editor-Tools.md before invoking it.
using System;
using System.IO;
using System.Linq;
using CuteDefense.Data;
using CuteDefense.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CuteDefense.EditorData
{
    public static class Level4DataMigration
    {
        public const string Root="Assets/_Game/Data";
        public const string LevelPath=Root+"/Levels/Sandbox/Level4/Level4_森林水庭测试关.asset";
        static T Create<T>(string path,string id,string name) where T:NamedDataAsset
        {
            if(AssetDatabase.LoadMainAssetAtPath(path)!=null) throw new InvalidOperationException("目标已存在："+path);
            Folder(Path.GetDirectoryName(path).Replace(Path.DirectorySeparatorChar,'/'));
            var asset=ScriptableObject.CreateInstance<T>(); asset.id=id; asset.displayName=name;
            asset.description="从 Level_4 当前有效配置迁移；中文名称可改，稳定 ID 用于关联。";
            AssetDatabase.CreateAsset(asset,path); return asset;
        }
        static void Folder(string path)
        {
            if(AssetDatabase.IsValidFolder(path)) return;
            var parent=Path.GetDirectoryName(path).Replace(Path.DirectorySeparatorChar,'/'); Folder(parent); AssetDatabase.CreateFolder(parent,Path.GetFileName(path));
        }
        static UpgradeNode Node(int i,int cost) => new UpgradeNode { id="level_"+(i+1),displayName=(i+1)+"级",parentId=i==0?"":"level_"+i,cost=cost };

        public static void Run()
        {
            var scene=EditorSceneManager.GetActiveScene();
            if(EditorApplication.isPlaying||scene.isDirty||scene.path!="Assets/_Game/Scenes/PlayableLevels/Level_4.unity") throw new InvalidOperationException("请在已保存的 Level_4 编辑态执行");
            var table=UnityEngine.Object.FindAnyObjectByType<TabletopLevel>();
            if(table.GetComponent<LevelContext>()!=null||AssetDatabase.LoadMainAssetAtPath(LevelPath)!=null) throw new InvalidOperationException("已经迁移，禁止重复运行");
            var old=AssetDatabase.LoadAssetAtPath<Level4BalanceProfile>("Assets/_Game/Resources/Level4Balance.asset");
            if(old==null) throw new InvalidOperationException("迁移基线缺失");
            var ui=UnityEngine.Object.FindAnyObjectByType<PreviewEnemyUI>();
            var enemies=new EnemyDefinition[5];
            string[] keys={"normal","swarm","runner","armor","boss"};
            string[] names={"普通兵","小兵","快兵","装甲兵","精英"};
            var stats=new[]{old.normal,old.swarm,old.runner,old.armor,old.boss};
            for(int i=0;i<5;i++)
            {
                string prefabName=Level4BalanceProfile.PrefabName((Level4BalanceProfile.EnemyKind)i);
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Resources/Pool/"+prefabName+".prefab");
                int iconIndex=ui.checkWaves.IndexOf(prefab);
                if(iconIndex<0) throw new InvalidOperationException("缺少敌人预览图标："+prefabName);
                var view=Create<UnitVisualProfile>(Root+"/Presentation/Units/Enemy_"+keys[i]+"_"+names[i]+"外观.asset","visual.enemy."+keys[i],names[i]+"模型与图标");
                view.prefab=prefab; view.icon=ui.enemyPreviews[iconIndex].GetComponentInChildren<UnityEngine.UI.Image>(true).sprite;
                var enemy=Create<EnemyDefinition>(Root+"/Enemies/Enemy_"+keys[i]+"_"+names[i]+".asset","enemy."+keys[i],names[i]);
                var s=stats[i]; enemy.stats=new EnemyStats { health=s.health,speed=s.speed,armorRatio=s.armorPercent/100,killGold=s.killGold,
                    leakDamage=s.leakDamage,sizeMultiplier=s.sizeMultiplier,hoverHeight=s.hoverHeight }; enemy.visual=view; enemies[i]=enemy;
                EditorUtility.SetDirty(view); EditorUtility.SetDirty(enemy);
            }
            if(JsonUtility.ToJson(old.exitCrocodile)!=JsonUtility.ToJson(old.middleCrocodile)) throw new InvalidOperationException("两座鳄鱼参数不同，不能合并");
            var croc=Create<DirectTowerDefinition>(Root+"/Towers/Crocodile_鳄鱼.asset","tower.crocodile","鳄鱼直射塔");
            croc.range=old.exitCrocodile.range; croc.verticalRange=old.exitCrocodile.verticalRange;
            croc.levels=old.exitCrocodile.levels.Select((s,i)=>new DirectStage { node=Node(i,i==0?0:i==1?old.exitCrocodile.level2Cost:old.exitCrocodile.level3Cost),damage=s.damage,cooldown=s.cooldown }).ToArray();
            var oct=Create<SplashTowerDefinition>(Root+"/Towers/Octopus_章鱼.asset","tower.octopus","章鱼范围伤害塔");
            oct.range=old.octopus.range; oct.verticalRange=old.octopus.verticalRange;
            oct.levels=old.octopus.levels.Select((s,i)=>new SplashStage { node=Node(i,i==0?0:i==1?old.octopus.level2Cost:old.octopus.level3Cost),damage=s.damage,cooldown=s.cooldown,radius=s.radius,maxTargets=s.maxTargets }).ToArray();
            var chicken=Create<RollingTowerDefinition>(Root+"/Towers/Chicken_小鸡.asset","tower.chicken","小鸡滚石塔");
            chicken.levels=old.chicken.levels.Select((s,i)=>new RollingStage { node=Node(i,i==0?0:i==1?old.chicken.level2Cost:old.chicken.level3Cost),damage=s.damage,cooldown=s.cooldown,rollingSpeed=s.rollingSpeed,maxTargets=s.maxTargets }).ToArray();
            var penguin=Create<BeamTowerDefinition>(Root+"/Towers/Penguins_双企鹅.asset","tower.penguins","双企鹅光束塔");
            penguin.detectionRadius=old.penguins.detectionRadius; penguin.checkingInterval=old.penguins.checkingInterval;
            penguin.burnTriggerSeconds=old.penguins.burnTriggerSeconds; penguin.attackSeconds=old.penguins.attackSeconds; penguin.dizzySeconds=old.penguins.dizzySeconds;
            penguin.levels=old.penguins.levels.Select((s,i)=>new BeamStage { node=Node(i,i==0?0:i==1?old.penguins.level2Cost:old.penguins.level3Cost),directDamage=s.directDamage,burnDamage=s.burnDamage,burnDuration=s.burnDuration }).ToArray();
            foreach(var tower in new TowerDefinition[]{croc,oct,chicken,penguin}) EditorUtility.SetDirty(tower);
            var slide=Create<MechanismDefinition>(Root+"/Mechanisms/Slide_平移机关.asset","mechanism.slide","平移机关");
            var rotor=Create<MechanismDefinition>(Root+"/Mechanisms/Rotor_旋转机关.asset","mechanism.rotor","旋转机关");
            slide.kind=MechanismKind.Slide; rotor.kind=MechanismKind.Rotor;
            foreach(var definition in new[]{slide,rotor}) { var s=old.mechanisms.Single(x=>x.id==(definition==slide?0:2)); definition.animationSeconds=s.animationSeconds; definition.cooldownSeconds=s.cooldownSeconds; EditorUtility.SetDirty(definition); }
            if(old.mechanisms[0].animationSeconds!=old.mechanisms[1].animationSeconds||old.mechanisms[0].cooldownSeconds!=old.mechanisms[1].cooldownSeconds) throw new InvalidOperationException("平移时长不同，不能合并");
            var rules=Create<CombatRules>(Root+"/Rules/Tabletop_当前沙盘战斗规则.asset","rules.tabletop","当前沙盘战斗规则"); rules.refundRatio=1;
            var waves=Create<WaveSchedule>(Root+"/Levels/Sandbox/Level4/Level4_Waves_六轮出兵.asset","waves.sandbox.level4","Level_4 六轮出兵");
            waves.rounds=old.rounds.Select((r,i)=>new WaveRound { id="wave."+(i+1).ToString("00"),displayName="第"+(i+1)+"轮",purpose=r.purpose,clearGold=r.clearGold,
                groups=r.groups.Select((g,j)=>new SpawnGroup { displayName="第"+(j+1)+"组 · "+names[(int)g.enemy],enemy=new EnemySelection { definition=enemies[(int)g.enemy] },
                    spawnPointId="spawn.entry",count=g.count,startAtSeconds=g.startAtSeconds,gapSeconds=g.gapSeconds }).ToArray() }).ToArray();
            var deployment=Create<LevelDeployment>(Root+"/Levels/Sandbox/Level4/Level4_Deployment_塔位与机关.asset","deployment.sandbox.level4","Level_4 塔位与机关");
            string[] towerNames={"TurretShoot (1)","TurretShoot (2)","TurretShootAOE","TurretThrowStone (1)","TurretLazer Variant CircuitBoard"};
            string[] slots={"slot.exit","slot.middle","slot.octopus","slot.chicken","slot.penguins"};
            string[] titles={"出口鳄鱼","中层鳄鱼","章鱼","小鸡","双企鹅"};
            TowerDefinition[] defs={croc,croc,oct,chicken,penguin};
            deployment.towers=slots.Select((slot,i)=>new TowerAssignment { slotId=slot,displayName=titles[i],tower=new TowerSelection { definition=defs[i] },
                initialNodeId="level_"+table.GetComponentsInChildren<TurretLevel>(true).Single(t=>t.name==towerNames[i]).currentLevel }).ToArray();
            string[] mechIds={"mech.lower_slide","mech.middle_slide","mech.upper_rotor"};
            string[] mechNames={"下层平移机关","中层平移机关","上层旋转机关"};
            deployment.mechanisms=mechIds.Select((id,i)=>new MechanismAssignment { instanceId=id,displayName=mechNames[i],definition=i==2?rotor:slide }).ToArray();
            var presentation=Create<LevelPresentation>(Root+"/Levels/Sandbox/Level4/Level4_Presentation_效果组合.asset","presentation.sandbox.level4","Level_4 效果组合");
            string[] fxNames={"鳄鱼子弹","鳄鱼命中","章鱼弹丸","章鱼水花","小鸡滚石","企鹅灼烧"};
            presentation.effects=old.effects.Select((e,i)=> { var fx=Create<EffectVisualProfile>(Root+"/Presentation/Effects/"+e.prefabName+"_"+fxNames[i]+".asset","effect."+e.prefabName,fxNames[i]);
                fx.prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Resources/Pool/"+e.prefabName+".prefab"); fx.sizeMultiplier=e.sizeMultiplier; EditorUtility.SetDirty(fx); return fx; }).ToArray();
            var level=Create<LevelDefinition>(LevelPath,"sandbox.level4","森林水庭 · Level_4 测试关");
            level.startMoney=old.startMoney; level.startLives=old.startLives; level.enemySpeedScale=old.enemySpeedScale;
            level.rules=rules; level.waves=waves; level.deployment=deployment; level.presentation=presentation;
            foreach(var a in new NamedDataAsset[]{rules,waves,deployment,presentation,level}) EditorUtility.SetDirty(a);
            GameDataValidation.Validate(level);
            // Validate authoring before binding the scene. No geometry or gameplay component values are changed.
            var context=Undo.AddComponent<LevelContext>(table.gameObject); context.definition=level;
            for(int i=0;i<slots.Length;i++)
            {
                var tower=table.GetComponentsInChildren<TurretLevel>(true).Single(t=>t.name==towerNames[i]);
                var b=Undo.AddComponent<TowerSlotBinding>(tower.gameObject); b.slotId=slots[i]; b.displayName=titles[i]; EditorUtility.SetDirty(b);
            }
            foreach(var mech in table.GetComponentsInChildren<TabletopMechanism>(true))
            {
                var b=Undo.AddComponent<MechanismBinding>(mech.gameObject); b.instanceId=mechIds[mech.id]; b.displayName=mechNames[mech.id]; EditorUtility.SetDirty(b);
            }
            var spawn=Undo.AddComponent<SpawnPointBinding>(UnityEngine.Object.FindAnyObjectByType<RoundSpawner>().startPoint.gameObject);
            spawn.spawnPointId="spawn.entry"; spawn.displayName="入口出生点"; spawn.roadIndex=0;
            EditorUtility.SetDirty(spawn); EditorUtility.SetDirty(context);
            GameDataValidation.Validate(level,context);
            AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Debug.Log("Level_4 分类数据迁移完成，5 种敌人、4 种塔定义、2 种机关、6 轮波次；未改变几何和原组件数值。");
        }
    }
}
