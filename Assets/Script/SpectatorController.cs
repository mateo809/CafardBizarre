using System.Collections;
using System.Collections.Generic;
using Cafard;
using PurrNet;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Caméra des cafards hors jeu. Elle suit les copains jusqu'à la nuit suivante,
/// où tout le monde revient. La fin de partie est décidée par GlobalEconomyManager.
/// </summary>
public class SpectatorController : NetworkBehaviour
{
    [Header("UI")]
    public Button nextButton;
    public Button prevButton;
    public TMP_Text targetText;

    [Header("Camera")]
    public Camera spectatorCam;
    public float cameraHeight = 1.5f;
    public float cameraDistance = 3f;

    [Header("Game Over")]
    [PurrScene, SerializeField] private string _looseScene;

    [Header("Backend")]
    [SerializeField] private BackendCaller _backendCaller;

    private readonly List<PlayerHealth> _alive = new List<PlayerHealth>();
    private PlayerHealth _watched;
    private PlayerHealth _localPlayer;
    private bool _spectating;

    private void Start()
    {
        if (nextButton != null) nextButton.onClick.AddListener(NextPlayer);
        if (prevButton != null) prevButton.onClick.AddListener(PrevPlayer);
        ShowUI(false);
    }

    public void ActivateSpectator(PlayerHealth player)
    {
        if (player == null || !player.isOwner || _spectating) return;
        _localPlayer = player;
        _spectating = true;
        StartCoroutine(Begin());
    }

    private IEnumerator Begin()
    {
        yield return new WaitForSeconds(0.8f);
        if (!_spectating) yield break;
        Refresh();
        ShowUI(_alive.Count > 0);
        if (_alive.Count == 0) yield break;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void StopSpectating()
    {
        if (!_spectating) return;
        _spectating = false;
        ShowUI(false);
        Hud.RestoreCursor();
    }

    private void ShowUI(bool visible)
    {
        if (spectatorCam != null) spectatorCam.gameObject.SetActive(visible);
        if (nextButton != null) nextButton.gameObject.SetActive(visible);
        if (prevButton != null) prevButton.gameObject.SetActive(visible);
        if (targetText != null) targetText.gameObject.SetActive(visible);
    }

    private void Refresh()
    {
        _alive.Clear();
        foreach (PlayerHealth player in PlayerHealth.AllPlayers)
            if (player != null && player != _localPlayer && player.Roach != null && player.Roach.Alive)
                _alive.Add(player);
        if (!_alive.Contains(_watched)) _watched = _alive.Count > 0 ? _alive[0] : null;
    }

    private void LateUpdate()
    {
        if (!_spectating || spectatorCam == null || !spectatorCam.gameObject.activeSelf) return;
        Refresh();
        if (_watched == null) return;

        Transform target = _watched.transform;
        Vector3 forward = Vector3.ProjectOnPlane(target.forward, Vector3.up).normalized;
        if (forward == Vector3.zero) forward = Vector3.forward;
        Vector3 goal = target.position - forward * cameraDistance + Vector3.up * cameraHeight;
        Transform cam = spectatorCam.transform;
        cam.position = Vector3.Lerp(cam.position, goal, 1f - Mathf.Exp(-6f * Time.deltaTime));
        cam.LookAt(target.position + Vector3.up * 0.4f);
        if (targetText != null) targetText.text = _watched.Roach.PlayerName;
    }

    public void NextPlayer() => Step(1);
    public void PrevPlayer() => Step(-1);

    private void Step(int direction)
    {
        Refresh();
        if (_alive.Count == 0) return;
        int index = Mathf.Max(0, _alive.IndexOf(_watched));
        _watched = _alive[(index + direction + _alive.Count) % _alive.Count];
    }
}
