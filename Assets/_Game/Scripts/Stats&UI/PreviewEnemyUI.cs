using System.Collections.Generic;
using UnityEngine;
using TMPro;
using UnityEngine.UI;
using System.Text.RegularExpressions;


public class PreviewEnemyUI : MonoBehaviour
{
    [Header("Needs Assign")]
    //public TMP_Text nextRoundText;
    public Button nextRoundButton;
    public Image BGImage;
    public List<GameObject> checkWaves;
    public List<GameObject> enemyPreviews;
    [Header("Tuning")]
    public int horizontalOffset = 200;
    public int verticalOffset = 50;
    [Header("Parameters, ignore")]
    public List<PreviewElement> previewElements = new List<PreviewElement>();
    public List<Wave> waves;
    public int enemyCount = 0;
    public List<int> indexs = new List<int>();
    void Start()
    {
        GameEvents.Instance.OnPreviewEnemy += UpdateEnemyPreview;
        GameEvents.Instance.OnRoundSpawned += ClearPreview;

        foreach (GameObject obj in enemyPreviews)
        {
            Image image = obj.GetComponentInChildren<Image>();
            TMP_Text text = obj.GetComponentInChildren<TMP_Text>();
            PreviewElement go = new PreviewElement(image, text);
            previewElements.Add(go);
        }

        HidePreviewEnemyPanel();
    }
    private void OnDisable()
    {
        GameEvents.Instance.OnPreviewEnemy -= UpdateEnemyPreview;
        GameEvents.Instance.OnRoundSpawned -= ClearPreview;
    }
    public void UpdateEnemyPreview(List<Wave> waves)
    {
        ClearPreview();
        nextRoundButton.image.enabled = true;
        nextRoundButton.GetComponentInChildren<TMP_Text>().enabled = true;
        BGImage.enabled = true;
        BGImage.GetComponentInChildren<TMP_Text>().enabled = true;
        //nextRoundText.text = "Next Round: ";
        this.waves = waves;

        if (CuteDefense.Runtime.LevelContext.Current != null)
        {
            UpdateConfiguredPreview(waves);
            return;
        }

        foreach (Wave wave in waves)
        {
            GameObject wavePrefab = Resources.Load<GameObject>("pool/" + wave.enemyPrefabName);
            if (checkWaves.Contains(wavePrefab))
            {
                if (indexs.Contains(checkWaves.IndexOf(wavePrefab)))
                {
                    int exIndex = checkWaves.IndexOf(wavePrefab);
                    string pattern = " ";
                    string[] substrings = Regex.Split(previewElements[exIndex].enemyText.text, pattern);
                    string digitStr = substrings[substrings.Length - 1];
                    int addCount;
                    int.TryParse(digitStr, out addCount);

                    addCount += wave.count;
                    previewElements[exIndex].enemyText.text = "× " + addCount.ToString();

                    continue;
                }
                int index = checkWaves.IndexOf(wavePrefab);
                previewElements[index].enemyImage.enabled = true;
                previewElements[index].enemyText.text = "× " + wave.count.ToString();
                indexs.Add(index);

                enemyCount++;
            }
        }
        ArrangePosition();

    }
    void UpdateConfiguredPreview(List<Wave> configuredWaves)
    {
        var context = CuteDefense.Runtime.LevelContext.Current;
        bool strategy = context != null && (context.definition.id == "level4.strategy.level" || context.definition.id == "level4.original.level");
        if (strategy)
        {
            var title = BGImage.GetComponentInChildren<TMP_Text>(true);
            title.text = "即将来敌";
            title.enableAutoSizing = true;
        }
        var counts = new Dictionary<string, int>();
        var enemies = new List<CuteDefense.Runtime.ResolvedEnemy>();
        foreach (var wave in configuredWaves)
        {
            var enemy = wave.configuredEnemy;
            if (enemy == null) throw new System.InvalidOperationException("配置波次缺少敌人引用");
            if (!counts.ContainsKey(enemy.Id)) { counts.Add(enemy.Id, 0); enemies.Add(enemy); }
            counts[enemy.Id] += wave.count;
        }
        while (previewElements.Count < enemies.Count)
        {
            var go = Instantiate(enemyPreviews[0], enemyPreviews[0].transform.parent);
            enemyPreviews.Add(go);
            previewElements.Add(new PreviewElement(go.GetComponentInChildren<Image>(true), go.GetComponentInChildren<TMP_Text>(true)));
        }
        for (int i = 0; i < enemies.Count; i++)
        {
            var entry = previewElements[i]; var enemy = enemies[i];
            entry.enemyImage.sprite = enemy.Icon;
            entry.enemyImage.enabled = true; entry.enemyText.enabled = true;
            entry.enemyText.text = "× " + counts[enemy.Id];
            if (strategy) entry.enemyText.enableAutoSizing = true;
            indexs.Add(i);
        }
        enemyCount = enemies.Count;
        ArrangePosition();
    }

    public void ArrangePosition()
    {
        int positionCount = 0;
        for (int i = 0; i < indexs.Count; i++)
        {
            positionCount++;
            float k = -(float)(enemyCount - 1) / 2 + positionCount - 1;
            RectTransform trans = enemyPreviews[indexs[i]].GetComponent<RectTransform>();
            trans.anchoredPosition = Vector3.up * verticalOffset
                + (Vector3.right * (horizontalOffset * k));
        }

    }
    public void ClearPreview()
    {
        nextRoundButton.image.enabled = false;
        nextRoundButton.GetComponentInChildren<TMP_Text>().enabled = false;
        BGImage.enabled = false;
        BGImage.GetComponentInChildren<TMP_Text>().enabled = false;

        //nextRoundText.text = "";
        foreach (PreviewElement go in previewElements)
        {
            go.enemyImage.enabled = false;
            go.enemyText.text = null;
        }

        enemyCount = 0;
        indexs.Clear();
    }

    public void ShowPreviewEnemyPanel()
    {
        nextRoundButton.image.enabled = true;
        nextRoundButton.GetComponentInChildren<TMP_Text>().enabled = true;
        BGImage.enabled = true;
        BGImage.GetComponentInChildren<TMP_Text>().enabled = true;
    }

    public void HidePreviewEnemyPanel()
    {
        nextRoundButton.image.enabled = false;
        nextRoundButton.GetComponentInChildren<TMP_Text>().enabled = false;
        BGImage.enabled = false;
        BGImage.GetComponentInChildren<TMP_Text>().enabled = false;
    }
}

