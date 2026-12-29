
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

public class BackendCaller : MonoBehaviour
{
    [SerializeField] private AuthData authData;
    [SerializeField] private string baseUrl = "http://localhost:3000";
    public IEnumerator GetMe()
    {
        using var req = UnityWebRequest.Get(baseUrl + "/user/me");
        if (authData.IsAuthenticated)
            req.SetRequestHeader("Authorization", "Bearer " + authData.Token);
        req.timeout = 8;
        yield return req.SendWebRequest();
        if (req.result != UnityWebRequest.Result.Success)
            Debug.LogWarning("[Backend] GetMe : " + req.error);
    }

    public IEnumerator UpdateHighscore(int timer, int money)
    {
        string json = $"{{\"highscore_timer\": {timer}, \"highscore_money\": {money}}}";
        using var req = new UnityWebRequest(baseUrl + "/user/update", "POST");
        byte[] bodyRaw = System.Text.Encoding.UTF8.GetBytes(json);
        req.uploadHandler = new UploadHandlerRaw(bodyRaw);
        req.downloadHandler = new DownloadHandlerBuffer();
        req.SetRequestHeader("Content-Type", "application/json");
        if (authData.IsAuthenticated)
            req.SetRequestHeader("Authorization", "Bearer " + authData.Token);
        req.timeout = 8;
        yield return req.SendWebRequest();
        if (req.result != UnityWebRequest.Result.Success)
            Debug.LogWarning("[Backend] UpdateHighscore : " + req.error);
    }

    public IEnumerator EquipCosmetic(int cosmeticId, string cosmeticName)
    {
        string json = $"{{\"skinId\": {cosmeticId}}}";
        using var req = new UnityWebRequest(baseUrl + "/cosmetics/equip-skin", "POST");
        byte[] bodyRaw = System.Text.Encoding.UTF8.GetBytes(json);
        req.uploadHandler = new UploadHandlerRaw(bodyRaw);
        req.downloadHandler = new DownloadHandlerBuffer();
        req.SetRequestHeader("Content-Type", "application/json");
        if (authData.IsAuthenticated)
            req.SetRequestHeader("Authorization", "Bearer " + authData.Token);
        req.timeout = 8;
        yield return req.SendWebRequest();
        if (req.result != UnityWebRequest.Result.Success)
            Debug.LogWarning("[Backend] EquipCosmetic : " + req.error);
    }

    public IEnumerator GetEquippedCosmetic(System.Action<int> onSuccess = null)
    {
        using var req = UnityWebRequest.Get(baseUrl + "/cosmetics/equipped");
        if (authData.IsAuthenticated)
            req.SetRequestHeader("Authorization", "Bearer " + authData.Token);
        req.timeout = 8;
        yield return req.SendWebRequest();
        if (req.result == UnityWebRequest.Result.Success)
        {
            var response = JsonUtility.FromJson<EquippedCosmeticResponse>(req.downloadHandler.text);
            onSuccess?.Invoke(response.equiped_cosmetic);
        }
        else
            Debug.LogWarning("[Backend] GetEquippedCosmetic : " + req.error);
    }

    public IEnumerator UnlockCosmetic(int cosmeticId, System.Action onSuccess = null)
    {
        string json = $"{{\"cosmeticId\": {cosmeticId}}}";
        using var req = new UnityWebRequest(baseUrl + "/cosmetics/unlock", "POST");
        byte[] bodyRaw = System.Text.Encoding.UTF8.GetBytes(json);
        req.uploadHandler = new UploadHandlerRaw(bodyRaw);
        req.downloadHandler = new DownloadHandlerBuffer();
        req.SetRequestHeader("Content-Type", "application/json");
        if (authData.IsAuthenticated)
            req.SetRequestHeader("Authorization", "Bearer " + authData.Token);
        req.timeout = 8;
        yield return req.SendWebRequest();
        if (req.result == UnityWebRequest.Result.Success)
        {
            onSuccess?.Invoke();
        }
        else
            Debug.LogWarning("[Backend] UnlockCosmetic : " + req.error);
    }

    public IEnumerator GetUnlockedCosmetics(System.Action<List<CosmeticData>> onSuccess = null)
    {
        using var req = UnityWebRequest.Get(baseUrl + "/cosmetics/unlocked");
        if (authData.IsAuthenticated)
            req.SetRequestHeader("Authorization", "Bearer " + authData.Token);
        req.timeout = 8;
        yield return req.SendWebRequest();
        if (req.result == UnityWebRequest.Result.Success)
        {
            string json = $"{{\"items\":{req.downloadHandler.text}}}";
            var response = JsonUtility.FromJson<CosmeticListResponse>(json);
            onSuccess?.Invoke(response.items);
        }
        else
            Debug.LogWarning("[Backend] GetUnlockedCosmetics : " + req.error);
    }

    public IEnumerator UnlockRandomCosmetic(System.Action<CosmeticData> onSuccess = null)
    {
        using var req = new UnityWebRequest(baseUrl + "/cosmetics/unlock-random", "POST");
        req.uploadHandler = new UploadHandlerRaw(new byte[0]);
        req.downloadHandler = new DownloadHandlerBuffer();
        req.SetRequestHeader("Content-Type", "application/json");
        if (authData.IsAuthenticated)
            req.SetRequestHeader("Authorization", "Bearer " + authData.Token);
        req.timeout = 8;
        yield return req.SendWebRequest();
        if (req.result == UnityWebRequest.Result.Success)
        {
            var response = JsonUtility.FromJson<UnlockRandomResponse>(req.downloadHandler.text);
            onSuccess?.Invoke(response.unlockedCosmetic);
        }
        else
            Debug.LogWarning("[Backend] UnlockRandomCosmetic : " + req.error);
    }

    public IEnumerator GetParties(System.Action<List<PartyData>> onSuccess = null)
    {
        using var req = UnityWebRequest.Get(baseUrl + "/party/get-parties");
        if (authData.IsAuthenticated)
            req.SetRequestHeader("Authorization", "Bearer " + authData.Token);
        req.timeout = 8;
        yield return req.SendWebRequest();
        if (req.result == UnityWebRequest.Result.Success)
        {
            string json = $"{{\"items\":{req.downloadHandler.text}}}";
            var response = JsonUtility.FromJson<PartyListResponse>(json);
            onSuccess?.Invoke(response.items);
        }
        else
            Debug.LogWarning("[Backend] GetParties : " + req.error);
    }

    public IEnumerator SaveParty(int idParty, int actualMoney, int actualDay,
                                 string extraData = "{}",
                                 System.Action<PartyData> onSuccess = null)
    {
        string json = $"{{" +
                      $"\"id_party\": {idParty}," +
                      $"\"actual_money\": {actualMoney}," +
                      $"\"actual_day\": {actualDay}," +
                      $"\"data\": {extraData}" +
                      $"}}";

        using var req = new UnityWebRequest(baseUrl + "/party/save", "POST");
        byte[] bodyRaw = System.Text.Encoding.UTF8.GetBytes(json);
        req.uploadHandler = new UploadHandlerRaw(bodyRaw);
        req.downloadHandler = new DownloadHandlerBuffer();
        req.SetRequestHeader("Content-Type", "application/json");
        if (authData.IsAuthenticated)
            req.SetRequestHeader("Authorization", "Bearer " + authData.Token);
        req.timeout = 8;
        yield return req.SendWebRequest();
        if (req.result == UnityWebRequest.Result.Success)
        {
            var saved = JsonUtility.FromJson<PartyData>(req.downloadHandler.text);
            onSuccess?.Invoke(saved);
        }
        else
            Debug.LogWarning("[Backend] SaveParty : " + req.error);
    }

    public IEnumerator DeleteParty(int partyId, System.Action onSuccess = null)
    {
        using var req = new UnityWebRequest(baseUrl + "/party/delete/" + partyId, "DELETE");
        req.downloadHandler = new DownloadHandlerBuffer();
        if (authData.IsAuthenticated)
            req.SetRequestHeader("Authorization", "Bearer " + authData.Token);
        req.timeout = 8;
        yield return req.SendWebRequest();
        if (req.result == UnityWebRequest.Result.Success)
        {
            onSuccess?.Invoke();
        }
        else
            Debug.LogWarning("[Backend] DeleteParty : " + req.error);
    }
}

[System.Serializable]
public class UnlockRandomResponse
{
    public CosmeticData unlockedCosmetic;
}

[System.Serializable]
public class EquippedCosmeticResponse
{
    public int equiped_cosmetic;
}

[System.Serializable]
public class CosmeticData
{
    public int id;
    public string name;
}

[System.Serializable]
public class CosmeticListResponse
{
    public List<CosmeticData> items;
}

[System.Serializable]
public class PartyData
{
    public int id;           
    public int id_party;     
    public int user_id;
    public int actual_money;
    public int actual_day;
    public string data;         
    public string created_at;
}

[System.Serializable]
public class PartyListResponse
{
    public List<PartyData> items;
}