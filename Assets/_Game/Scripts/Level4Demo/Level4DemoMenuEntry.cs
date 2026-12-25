using System.Collections;
using CuteDefense.Chapter1;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Adds a named demo entry while retaining the chapter menu and its saved progress.
public sealed class Level4DemoMenuEntry : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register()
    {
        SceneManager.sceneLoaded -= SceneLoaded;
        SceneManager.sceneLoaded += SceneLoaded;
    }
    static void SceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != "START") return;
        foreach (var root in scene.GetRootGameObjects())
        {
            var menu = root.GetComponentInChildren<Chapter1UI>(true);
            if (menu != null && menu.mainMenu && menu.GetComponent<Level4DemoMenuEntry>() == null)
                menu.gameObject.AddComponent<Level4DemoMenuEntry>();
        }
    }
    IEnumerator Start()
    {
        yield return null;
        var menu = GetComponent<Chapter1UI>();
        if (menu.levels == null || menu.levels.Length == 0) yield break;
        var template = menu.levels[0];
        var authored = template.transform.parent.Find("Level4 contest demo")?.GetComponent<Button>();
        if (authored != null)
        {
            authored.onClick.AddListener(LoadDemo);
            yield break;
        }
        var button = Instantiate(template, template.transform.parent);
        button.name = "Level4 contest demo";
        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(LoadDemo);
        button.interactable = true;
        button.GetComponentInChildren<Text>().text = "参赛演示 · 森林水庭";
        var colors = button.colors;
        colors.normalColor = new Color(.45f, .87f, .76f);
        colors.highlightedColor = new Color(.67f, 1, .9f);
        button.colors = colors;
        foreach (var existing in menu.levels)
            ((RectTransform)existing.transform).anchoredPosition += Vector2.down * 82;
        var hint = template.transform.parent.Find("Input hint") as RectTransform;
        if (hint != null) hint.anchoredPosition = new Vector2(0, -330);
    }

    static void LoadDemo()
    {
        Time.timeScale = 1;
        SceneManager.LoadScene("Level_4");
    }
}
