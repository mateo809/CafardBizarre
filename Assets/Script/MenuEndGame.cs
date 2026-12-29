using Cafard;
using PurrNet;
using UnityEngine;

public class MenuEndGame : MonoBehaviour
{
    [PurrScene, SerializeField] private string nextScene;

    private void Start()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void RestartGame() => Session.GoTo(string.IsNullOrEmpty(nextScene) ? Session.MenuScene : nextScene);
}
