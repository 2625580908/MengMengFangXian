using UnityEngine;
using UnityEngine.SceneManagement;

// Invoked by the forest water court card in START.
public sealed class Level4DemoMenuEntry : MonoBehaviour
{
    public void LoadDemo()
    {
        Time.timeScale = 1;
        SceneManager.LoadScene("Level_4");
    }
}
