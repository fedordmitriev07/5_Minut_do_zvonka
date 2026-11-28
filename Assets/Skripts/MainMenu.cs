using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenu : MonoBehaviour
{
    [Tooltip("Имя сцены с игрой. Должна быть добавлена в Build Profiles → Scene List")]
    [SerializeField] private string gameSceneName = "Game";

    // Кнопка "Играть"
    public void PlayGame()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene("Game");
    }

    // Кнопка "Достижения" — заглушка, пока не работает
    public void OpenAchievements()
    {
        Debug.Log("Достижения пока в разработке.");
        // Позже здесь: achievementsPanel.SetActive(true);
    }

    // Кнопка "Выход"
    public void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.ExitPlaymode(); // остановка Play Mode в редакторе
#else
        Application.Quit(); // закрытие собранной игры
#endif
    }
}