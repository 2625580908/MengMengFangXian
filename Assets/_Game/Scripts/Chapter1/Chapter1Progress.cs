using UnityEngine;
using UnityEngine.SceneManagement;

namespace CuteDefense.Chapter1
{
    public static class Chapter1Progress
    {
        public const int LevelCount = 5;
        public const int ReleasedLevelCount = 4; // 1-5 remains available to internal tools and existing saves.
        const string ProgressKey = "CuteDefense.Chapter1.Completed";
        public static int Completed => Mathf.Clamp(PlayerPrefs.GetInt(ProgressKey, 0), 0, LevelCount);
        public static string SceneName(int level) => "Chapter1_" + level;
        public static bool IsChapterScene => SceneManager.GetActiveScene().name.StartsWith("Chapter1_");
        public static void Complete(int level)
        {
            if (level < 1 || level > LevelCount) return;
            PlayerPrefs.SetInt(ProgressKey, Mathf.Max(Completed, level));
            PlayerPrefs.Save();
        }
        public static void Load(int level)
        {
            if (level < 1 || level > LevelCount) return;
            Time.timeScale = 1;
            SceneManager.LoadScene(SceneName(level));
        }
        public static void Menu()
        {
            Time.timeScale = 1;
            SceneManager.LoadScene("START");
        }
        public static void Restart()
        {
            Time.timeScale = 1;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
    }
}
