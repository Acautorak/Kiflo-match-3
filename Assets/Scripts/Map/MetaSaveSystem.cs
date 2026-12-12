using System.IO;
using UnityEngine;

/// <summary>
/// Same idea as SaveSystem, but generic and for data that lives OUTSIDE the board save:
/// the persistent wallet (survives runs) and the run map. Kept separate so BoardSaveData
/// doesn't need to change.
/// </summary>
public static class MetaSaveSystem
{
    private static string PathFor(string fileName) => Path.Combine(Application.persistentDataPath, fileName);

    public static void Save<T>(string fileName, T data) where T : class
    {
        try { File.WriteAllText(PathFor(fileName), JsonUtility.ToJson(data)); }
        catch (System.Exception e) { Debug.LogError($"[MetaSaveSystem] Save '{fileName}' failed: {e.Message}"); }
    }

    public static T Load<T>(string fileName) where T : class
    {
        var path = PathFor(fileName);
        if (!File.Exists(path)) return null;
        try { return JsonUtility.FromJson<T>(File.ReadAllText(path)); }
        catch (System.Exception e)
        {
            Debug.LogError($"[MetaSaveSystem] Load '{fileName}' failed: {e.Message}");
            return null;
        }
    }

    public static void Delete(string fileName)
    {
        var path = PathFor(fileName);
        if (File.Exists(path)) File.Delete(path);
    }
}
