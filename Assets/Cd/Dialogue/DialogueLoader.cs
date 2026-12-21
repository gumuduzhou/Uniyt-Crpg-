using UnityEngine;
using System.IO;

public static class DialogueLoader
{
   public static DialogueData Load(string fileName)
   {
         string path = Path.Combine(Application.streamingAssetsPath, fileName);
         string json = File.ReadAllText(path);
         return JsonUtility.FromJson<DialogueData>(json);
    }
}
