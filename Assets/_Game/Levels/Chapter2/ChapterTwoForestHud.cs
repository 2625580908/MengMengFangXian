using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CuteDefense.Chapter2
{
    public sealed class ChapterTwoForestHud : MonoBehaviour
    {
        public GameObject bar, preview, settings, victory, defeat;
        public Button pause, resume;
        public TMP_Text lives, money, rounds, waveLabel, count;
        public Sprite[] enemyIcons;
        static readonly string[] enemyKeys={"EnemyMinion","EnemyGI","EnemyArmor","EnemyBoss"};
        TMP_Text[] enemyCounts;
        int lastRound = -1, lastMoney = -1, lastLives = -1, lastTotal = -1;

        public void Refresh(StatusManager game)
        {
            int round = LevelStatus.Round, total = LevelStatus.TotalRound;
            bool ended = game.Phase == LevelPhase.Won || game.Phase == LevelPhase.Lost;
            bool playing = Time.timeScale > 0;
            bar.SetActive(!ended && !settings.activeSelf);
            preview.SetActive(game.Phase == LevelPhase.Preparing && playing && !settings.activeSelf);
            pause.gameObject.SetActive(playing);
            resume.gameObject.SetActive(!playing);
            victory.SetActive(game.Phase == LevelPhase.Won);
            defeat.SetActive(game.Phase == LevelPhase.Lost);
            if (lastRound != round || lastTotal != total)
            {
                rounds.text = $"{round}/{total}";
                WaveActionCaption.Set(waveLabel, round);
                var enemies = new int[enemyKeys.Length];
                foreach (var spawner in game.roundSpawners)
                    if (spawner && spawner.roundList?.rounds != null && round < spawner.roundList.rounds.Count)
                        foreach (var wave in spawner.roundList.rounds[round].waves)
                        {
                            int index=System.Array.IndexOf(enemyKeys,wave.enemyPrefabName);
                            if(index>=0)enemies[index]+=wave.count;
                        }
                ShowEnemies(enemies);
                lastRound = round; lastTotal = total;
            }
            if (lastLives != LevelStatus.Lives) lives.text = (lastLives = LevelStatus.Lives).ToString();
            if (lastMoney != LevelStatus.Money) money.text = (lastMoney = LevelStatus.Money).ToString();
        }

        void ShowEnemies(int[] enemies)
        {
            if(enemyCounts==null)
            {
                var template=(RectTransform)count.transform.parent;
                enemyCounts=new TMP_Text[enemyKeys.Length];
                for(int i=0;i<enemyKeys.Length;i++)
                {
                    var row=i==0?template:Instantiate(template,template.parent,false);
                    row.GetComponentInChildren<Image>(true).sprite=enemyIcons[i];
                    enemyCounts[i]=row.GetComponentInChildren<TMP_Text>(true);
                }
            }
            int visible=System.Array.FindAll(enemies,n=>n>0).Length,slot=0;
            for(int i=0;i<enemies.Length;i++)
            {
                var row=(RectTransform)enemyCounts[i].transform.parent;
                row.gameObject.SetActive(enemies[i]>0);
                if(enemies[i]==0)continue;
                row.anchoredPosition=new Vector2((slot++-(visible-1)*.5f)*182,20);
                enemyCounts[i].text=$"× {enemies[i]}";
            }
        }

        public void Pause() => Time.timeScale = 0;
        public void OpenSettings() { Pause(); settings.SetActive(true); }
        public void Resume() { settings.SetActive(false); Time.timeScale = 1; }
        public void Restart() { Time.timeScale = 1; SceneManager.LoadScene(gameObject.scene.name); }
        public void MainMenu() { Time.timeScale = 1; SceneManager.LoadScene("START"); }
        void Awake()
        {
            WaveActionCaption.Configure(waveLabel.GetComponentInParent<Button>(), waveLabel);
            CuteDefense.Chapter1.ChapterSelectMenu.AddVictoryChoice(victory,
                victory.transform.Find("Next").GetComponent<Button>(),victory.transform.Find("BackToMain (2)").GetComponent<Button>());
            CuteDefense.Chapter1.ChapterSelectMenu.AddVictoryChoice(defeat,
                defeat.transform.Find("Restart (1)").GetComponent<Button>(),defeat.transform.Find("BackToMain (1)").GetComponent<Button>());
        }
    }
}
